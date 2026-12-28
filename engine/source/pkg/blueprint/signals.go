package blueprint

import (
	"fmt"
	"hash/fnv"
	"math"
	"math/rand"
	"sort"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

type damageOrigin struct {
	actor, source int
	ability       string
}
type damageContacts struct {
	frame int
	seen  map[damageOrigin]struct{}
}

// An AoE attack creates one record per target. Deduplicate only positive
// contacts on this frame. Another actor or another launch remains separate.
func (d *damageContacts) first(frame int, h *info.AttackEvent, amount float64) bool {
	if h == nil || !(amount > 0) {
		return false
	}
	if d.seen == nil {
		d.seen = make(map[damageOrigin]struct{})
	}
	if frame != d.frame {
		clear(d.seen)
		d.frame = frame
	}
	k := damageOrigin{h.Info.ActorIndex, h.SourceFrame, h.Info.Abil}
	if _, ok := d.seen[k]; ok {
		return false
	}
	d.seen[k] = struct{}{}
	return true
}

// Immutable definitions live in the document. Objects, subscriptions, sampled
// values, grants, mailboxes and quotas never outlive a single simulation.
type signalBus struct {
	structuresLive                   []*constructRef
	structureSerial                  int
	inNightPulse                     bool
	contributors                     []*liveModifier
	teamValues                       map[string]*mountValue
	nextMod, nextModCast             int
	aid                              *aidTracker
	shields                          map[string]shield.Type
	shieldKeys                       map[shield.Type]string
	attackID, contactID, attackDepth int
	observers                        []frameObserver
	world                            objectWorld
	c                                *core.Core
	next, frame, spent               int
	processing                       bool
	current                          *message
	queue                            []*message
	byEvent                          map[string][]*subscription
	mounts                           map[mountKey]*endpoint
	hooks                            map[string]bool
	statuses                         map[string]*statusWatch
}
type endpoint struct {
	stamps        map[string]map[float64]hitStamp
	savedPanel    *savedPanel
	pinnedMods    map[string][]*bindingSet
	ticket        *aidTicket
	loop          *repeatIndex
	gate          *livingObject
	bus           *signalBus
	id            string
	owner         *character.CharWrapper
	gear          *instance
	ability       *abilityOverride
	subscriptions map[string]*subscription
	msg           *message
	item          object
	effectTarget  object
	index         int
	values        map[string]float64
	draws         map[string]*rand.Rand
	sets          map[string][]object
	closed        bool
}
type subscription struct {
	p                         *endpoint
	l                         *Listener
	seq, until, cast, version int
	active                    bool
	run                       func()
}
type delivery struct {
	s       *subscription
	version int
}
type message struct {
	labRequest                     int
	incoming                       *info.IncomingHit
	loss                           *lossContext
	adjustingHit                   bool
	traceID                        int
	site                           origin
	id, parent, depth, frame, cast int
	name, node, key                string
	pub                            *endpoint
	owner, source, target          object
	args                           map[string]float64
	attack                         *info.AttackEvent
	pos                            info.Point
	impact                         info.Point
	hasImpact                      bool
	list                           []delivery
}

// An area belongs to the originating attack, not the observer. Keep only
// its sampled center so delayed and forwarded events cannot follow a moving
// target or mutate the attack shape.
func (m *message) captureImpact(atk *info.AttackEvent) {
	m.hasImpact = false
	if atk == nil || atk.Pattern.Shape == nil {
		return
	}
	if _, single := atk.Pattern.Shape.(*info.SingleTarget); single {
		if m.target.t == nil {
			return
		}
		m.impact = m.target.t.Pos()
	} else {
		m.impact = atk.Pattern.Shape.Pos()
	}
	m.hasImpact = true
}

func bus(c *core.Core) *signalBus {
	if c == nil {
		return nil
	}
	if b, ok := c.Blueprint.(*signalBus); ok {
		return b
	}
	b := &signalBus{c: c, byEvent: map[string][]*subscription{}, mounts: map[mountKey]*endpoint{}, hooks: map[string]bool{}}
	c.Blueprint = b
	return b
}
func (b *signalBus) nextID() int { b.next++; return b.next }
func (b *signalBus) fail(msg string, args ...any) {
	if b.c.GraphErr == nil {
		b.c.GraphErr = fmt.Errorf("蓝图 F%d · %s", b.c.F, fmt.Sprintf(msg, args...))
	}
}
func (b *signalBus) charge(m *message, where string) bool {
	if b.c.GraphErr != nil {
		return false
	}
	if b.frame != b.c.F {
		b.frame = b.c.F
		b.spent = 0
	}
	b.spent++
	if b.spent > 8192 || m.depth > 32 || len(b.queue) > 2048 {
		b.fail("事件投递超限 %s #%d ← #%d，发布节点 %s，监听 %s", m.name, m.id, m.parent, m.node, where)
		return false
	}
	return true
}
func (b *signalBus) endpoint(id string, h *character.CharWrapper) *endpoint {
	p := &endpoint{bus: b, id: id, owner: h, subscriptions: map[string]*subscription{}, values: map[string]float64{}, draws: map[string]*rand.Rand{}, sets: map[string][]object{}}
	if id != "" && h != nil {
		b.mounts[mountKey{h.Base.Key.String(), id}] = p
	}
	return p
}

// Validation and dispatch must use the same address for a top-level
// weapon, set or passive, even when the editor supplied no modifier alias.
func (s *Spec) endpointID() string {
	if s.Mount != "" {
		return s.Mount
	}
	return "gear." + s.ID
}

func (in *instance) bindEndpoint() {
	if in.c == nil || in.owner == nil {
		return
	}
	p := bus(in.c).endpoint(in.spec.endpointID(), in.owner)
	p.gear = in
	if in.spec.WatchViews {
		in.c.WatchViews()
	}
	in.port = p
	p.observe(in.spec.Reads, false)
	for _, r := range in.spec.Rules {
		if r.Listen == nil {
			continue
		}
		p.listen(r.Listen, func() {
			if in.conditions(r.When, p.msg.attack) {
				in.triggered(r, p.msg.attack)
			}
		})
	}
}
func (o *abilityOverride) bindEndpoint() {
	if o.c == nil || o.owner == nil {
		return
	}
	p := bus(o.c).endpoint("skill."+o.ability, o.owner)
	o.port = p
	p.ability = o
	if o.spec != nil {
		if o.spec.WatchViews {
			o.c.WatchViews()
		}
		p.observe(o.spec.Reads, o.actor != nil)
	}
	if o.spec != nil && (len(o.spec.Stacks) > 0 || len(o.spec.Exports) > 0 || len(o.spec.Hooks) > 0) {
		in := o.effectStore()
		for i, h := range o.spec.Hooks {
			in.subscribe(i, h)
		}
	}
	for _, r := range o.spec.Rules {
		if r.Listen == nil {
			continue
		}
		p.listen(r.Listen, func() {
			old := o.hook
			o.hook = &actorEvent{target: p.msg.target.t, damage: p.msg.args["amount"], attack: p.msg.attack}
			if o.conds(r.While) {
				o.fromRule(r, o.src)
			}
			o.hook = old
		})
	}
}
func (p *endpoint) listen(l *Listener, run func()) {
	b := p.bus
	s := &subscription{p: p, l: l, run: run, seq: b.nextID(), active: !l.Temporary}
	k := l.Signal.ID
	p.subscriptions[l.Node] = s
	b.byEvent[k] = append(b.byEvent[k], s)
	sort.SliceStable(b.byEvent[k], func(i, j int) bool { return b.byEvent[k][i].l.Priority > b.byEvent[k][j].l.Priority })
	if strings.HasPrefix(k, "core.") && !b.hooks[k] {
		b.hooks[k] = true
		b.native(k)
	}
}
func (p *endpoint) close() {
	p.closed = true
	for _, s := range p.subscriptions {
		s.active = false
		s.version++
	}
	delete(p.bus.mounts, mountKey{p.owner.Base.Key.String(), p.id})
	clear(p.sets)
}
func (s *subscription) valid() bool {
	return s.active && !s.p.closed && (s.until == 0 || s.p.bus.c.F < s.until) && (s.cast == 0 || s.p.ability != nil && s.p.ability.src+1 == s.cast && s.p.ability.vars["casting"] != 0)
}
func (p *endpoint) endCast() {
	if p == nil {
		return
	}
	for _, s := range p.subscriptions {
		if s.cast > 0 {
			s.active = false
			s.version++
		}
	}
}
func (p *endpoint) control(o *Operation) bool {
	s := p.subscriptions[o.Ref]
	if s == nil || !s.l.Temporary {
		return false
	}
	active := s.valid()
	if o.Op == "stop" {
		if !active {
			return false
		}
		s.active = false
		s.version++
		return true
	}
	// A failed renewal must leave the current token and expiry intact.
	if o.Mode == "cast" && (p.ability == nil || p.ability.vars["casting"] == 0) {
		return false
	}
	s.until = 0
	s.cast = 0
	if o.Mode == "cast" {
		s.cast = p.ability.src + 1
	}
	if o.Frames > 0 {
		s.until = p.bus.c.F + o.Frames
	}
	s.active = true
	s.version++
	return true
}
func (p *endpoint) reject(s *subscription, m *message, scope string, to []object) string {
	if !s.valid() {
		if s.p.closed {
			return "挂载已卸下"
		}
		if !s.active {
			return "监听未启用或已停止"
		}
		if s.until != 0 && s.p.bus.c.F >= s.until {
			return "监听已过期"
		}
		return "监听所属施放已结束"
	}
	h := s.p.owner
	if scope == "group" && p != s.p {
		return "不属于发布节点组"
	}
	if scope == "owner" && m.publisher().h != h {
		return "归属角色不同"
	}
	if to != nil && !member(to, object{h: h}) {
		return "未进入接收集合"
	}
	if s.l.Key != "" && s.l.Key != m.key {
		return "事件标识不匹配"
	}
	if s.l.Tag != "" && (m.attack == nil || !acceptsTag(s.l.Tag, m.attack.Info)) {
		return "攻击标签不符合"
	}
	active := s.p.bus.c.Player.Active()
	switch s.l.Who {
	case "self":
		if m.source.h != h {
			return "行为来源并非自身"
		}
	case "other":
		if m.source.h == nil || m.source.h == h {
			return "行为来源并非其他队员"
		}
	case "active":
		if active != h.Index() {
			return "监听者在后台"
		}
	case "background":
		if active == h.Index() {
			return "监听者在前台"
		}
	case "sourceActive":
		if m.source.h == nil || active != m.source.h.Index() {
			return "行为来源未在场"
		}
	case "sourceBack":
		if m.source.h == nil || active == m.source.h.Index() {
			return "行为来源未在后台"
		}
	case "recipient":
		if m.target.h != h {
			return "监听者并非目标"
		}
	}
	return ""
}
func (b *signalBus) post(m *message, scope string, to []object) {
	if b.c.GraphErr != nil {
		return
	}
	m.id = b.nextID()
	m.frame = b.c.F
	if b.c.Flags.LogDebug {
		if m.attack != nil && m.attack.Lab != nil {
			m.labRequest = m.attack.Lab.Request
		} else if b.current != nil {
			m.labRequest = b.current.labRequest
		} else if m.source.h != nil && b.c.LabRequest != 0 && b.c.Player.Active() == m.source.h.Index() {
			m.labRequest = b.c.LabRequest
		}
	}
	if t := b.c.Combat.Player(); t != nil {
		m.pos = t.Pos()
	}
	if prev := b.current; prev != nil {
		m.parent = prev.id
		m.depth = prev.depth + 1
	}
	if b.c.Trace != nil {
		b.tracePublish(m, scope)
	}
	for _, s := range b.byEvent[m.name] {
		if why := m.pub.reject(s, m, scope, to); why == "" {
			m.list = append(m.list, delivery{s, s.version})
		} else if t := b.c.Trace; t != nil {
			t.Put(s.receipt(m, why))
		}
	}
	if len(m.list) == 0 {
		return
	}
	if !b.charge(m, m.list[0].s.l.Node) {
		return
	}
	b.queue = append(b.queue, m)
	if b.processing {
		return
	}
	b.processing = true
	defer func() { b.processing = false; b.current = nil; b.queue = nil }()
	for i := 0; i < len(b.queue); i++ {
		item := b.queue[i]
		b.current = item
		for _, d := range item.list {
			s := d.s
			if !s.valid() || d.version != s.version {
				if t := b.c.Trace; t != nil {
					t.Put(s.receipt(item, "投递前监听已停止、过期或被替换"))
				}
				continue
			}
			if !b.charge(item, s.l.Node) {
				return
			}
			p := s.p
			var end func()
			if t := b.c.Trace; t != nil {
				end = t.Push(s.receipt(item, ""))
			}
			if b.c.Flags.LogDebug && b.c.Log != nil {
				b.c.Log.NewEvent("蓝图事件 · "+item.name, glog.LogDebugEvent, p.owner.Index()).Write("id", item.id).Write("parent", item.parent).Write("publish", item.node).Write("listener", s.l.Node).Write("from", item.source.id()).Write("to", item.target.id())
			}
			old, prev, index := p.msg, p.item, p.index
			p.msg = item
			p.item = object{}
			p.index = 0
			s.run()
			if end != nil {
				end()
			}
			p.msg = old
			p.item = prev
			p.index = index
		}
		item.list = nil
	}
}
func (p *endpoint) eval(e Expr) float64 {
	if p.ability != nil {
		return p.ability.eval(e)
	}
	return p.gear.eval(e)
}
func (p *endpoint) publish(o *Operation) bool {
	m := message{site: o.Addr, name: o.Signal.ID, node: o.Node, pub: p, owner: object{h: p.owner}, source: object{h: p.owner}, args: map[string]float64{}}
	if p.msg != nil {
		m.target = p.msg.target
		m.source = p.msg.source
		m.owner = p.msg.owner
		m.attack = p.msg.attack
		m.impact, m.hasImpact = p.msg.impact, p.msg.hasImpact
		m.cast = p.msg.cast
	}
	if p.ability != nil {
		if p.ability.impact != nil && m.cast == 0 {
			m.cast = p.ability.impact.cast
		}
		if hook := p.ability.hook; hook != nil && hook.target != nil {
			m.target = object{t: hook.target}
			m.attack = hook.attack
			if hook.attack != nil && hook.attack.Pattern.Shape != nil {
				m.captureImpact(hook.attack)
			}
		}
	}
	for _, f := range o.Signal.Fields {
		e, ok := o.Values[f.ID]
		if !ok {
			continue
		}
		v := p.eval(e)
		if math.IsNaN(v) || math.IsInf(v, 0) || f.Unit == "boolean" && v != 0 && v != 1 || (f.Unit == "integer" || f.Unit == "object") && v != math.Trunc(v) || f.Unit == "object" && p.bus.object(v).empty() {
			p.bus.fail("节点 %s 的事件 %s 字段 %s 不符合 %s", o.Node, m.name, f.ID, f.Unit)
			return false
		}
		m.args[f.ID] = v
	}
	var to []object
	if o.Targets != nil {
		to = p.selectObjects(o.Targets)
		if len(to) == 0 {
			if t := p.bus.c.Trace; t != nil {
				t.Put(observation{Kind: "skip", Key: m.name, Address: o.Addr, Node: o.Node, Actor: p.owner.Index(), Mount: p.id, Note: "接收集合为空"})
			}
			return false
		}
	}
	send := func(row message, list []object) {
		p.bus.post(&row, o.Signal.Scope, list)
		p.values["event."+o.Node] = float64(row.id)
	}
	if o.Mode == "each" && to != nil {
		for _, q := range to {
			row := m
			row.target = q
			send(row, []object{q})
		}
	} else {
		send(m, to)
	}
	return p.bus.c.GraphErr == nil
}
func (p *endpoint) run(o *Operation, yes, no func()) {
	if p == nil || p.closed || p.bus.c.GraphErr != nil || o == nil {
		return
	}
	if len(o.Inputs) > 0 {
		o = p.sampleOperation(o)
		if o == nil {
			return
		}
	}
	ok := true
	switch o.Op {
	case "recordHit":
		ok = p.recordHit(o)
	case "publish":
		ok = p.publish(o)
	case "start", "stop":
		ok = p.control(o)
	case "sample":
		p.draw(o)
	case "snapshot":
		fixed := p.selectObjects(o.Targets)
		if o.Mode == "shuffle" {
			// Draw exactly once per execution. Source sets may be shared across reads.
			shuffled := make([]object, len(fixed))
			for i, j := range p.bus.c.Rand.Perm(len(fixed)) {
				shuffled[i] = fixed[j]
			}
			fixed = shuffled
		}
		p.sets[o.Node] = fixed
	case "foreach":
		prev, index := p.item, p.index
		for i, q := range p.selectObjects(o.Targets) {
			if !q.alive() {
				continue
			}
			if p.bus.current != nil && !p.bus.charge(p.bus.current, o.Node) {
				break
			}
			p.item = q
			p.index = i
			yes()
		}
		p.item = prev
		p.index = index
		return
	case "store":
		ok = p.write(o)
	}
	if ok {
		yes()
	} else {
		no()
	}
}
func (p *endpoint) draw(o *Operation) {
	r := p.draws[o.Node]
	if r == nil {
		h := fnv.New64a()
		fmt.Fprintf(h, "%d/%s/%s/%s", p.bus.c.Seed, p.owner.Base.Key, p.id, o.Node)
		r = rand.New(rand.NewSource(int64(h.Sum64())))
		p.draws[o.Node] = r
	}
	var v float64
	switch o.Mode {
	case "normal":
		v = r.NormFloat64()
	case "combatNormal":
		v = p.bus.c.Rand.NormFloat64()
	case "combatDisk":
		point := info.CalcRandomPointFromCenter(info.Point{}, o.Min, o.Max, p.bus.c.Rand)
		v = point.X
		p.values["y."+o.Node] = point.Y
	case "combatShuffle":
		// Match a single Fisher-Yates swap from math/rand.Shuffle. The range
		// is validated before use. A singleton has no swap and consumes no RNG.
		n := uint32(o.Max-o.Min) + 1
		v = o.Min
		if n > 1 {
			for {
				product := uint64(n) * uint64(p.bus.c.Rand.Uint32())
				if uint32(product) >= -n%n {
					v += float64(product >> 32)
					break
				}
			}
		}
	case "combatInt":
		v = o.Min + float64(p.bus.c.Rand.Intn(int(o.Max-o.Min)+1))
	case "combatReal":
		v = o.Min + (o.Max-o.Min)*p.bus.c.Rand.Float64()
	case "int":
		v = o.Min + float64(r.Int63n(int64(o.Max-o.Min)+1))
	case "real":
		v = o.Min + (o.Max-o.Min)*r.Float64()
	case "weight":
		sum := 0.
		for _, w := range o.Weights {
			sum += w
		}
		target := sum * r.Float64()
		for i, w := range o.Weights {
			if w > 0 {
				v = float64(i)
			}
			target -= w
			if target < 0 {
				break
			}
		}
	}
	p.values["n."+o.Node]++
	p.values[o.Node] = v
	if t := p.bus.c.Trace; t != nil {
		t.Put(observation{Kind: "random", Key: "抽样", Node: o.Node, Actor: p.owner.Index(), Address: o.Addr, Mount: p.id, Value: &v, After: number(p.values["n."+o.Node])})
	}
}
