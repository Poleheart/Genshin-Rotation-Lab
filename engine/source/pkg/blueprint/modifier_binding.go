package blueprint

import (
	"fmt"
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// A receiver can own concurrent casts, hits and independent layers of the
// same definition. The address controls refresh; the ID identifies the live
// handle, so a delayed callback cannot revoke a later incarnation.
type modAddress struct {
	key, owner string
	generation int
	target     object
	member     *areaMember
}
type bindingSet struct {
	addr                   modAddress
	host                   *instance
	inline, state          *buffInstance
	member                 *areaMember
	field                  *livingObject
	run                    *strikeRun
	hit                    *strikeHit
	cast                   *impactState
	plan                   *BindPlan
	born, start, until     int
	ended, explicitTargets bool
	slots                  []*liveModifier
	pools                  map[string]*rules.Quota
}
type liveModifier struct {
	group                                  *bindingSet
	slot                                   ClosureEffect
	index, id, nativeID, priority, sampled int
	initial, stored                        float64
	offer                                  *rules.Offer
	quota                                  *rules.Quota
	revoked, reading                       bool
}

func (s *impactState) bindingID(b *signalBus) int {
	if s.modID == 0 {
		b.nextModCast++
		s.modID = b.nextModCast
	}
	return s.modID
}
func (s *impactState) endBindings() {
	s.ended = true
	if s.flights == 0 {
		closeBindings(s.bindings, "castEnd")
		s.bindings = nil
	}
}
func (r *strikeRun) releaseBindings() {
	closeBindings(r.bindings, "attackEnd")
	r.bindings = nil
	if s := r.castOwner; s != nil {
		r.castOwner = nil
		s.flights--
		if s.ended {
			s.endBindings()
		}
	}
}
func closeBindings(sets []*bindingSet, reason string) {
	for _, s := range sets {
		s.close(reason)
	}
}
func (s *bindingSet) clock() int {
	if s.plan != nil && s.plan.Hitlag {
		return s.host.owner.TimePassed
	}
	return s.host.c.F
}
func (s *bindingSet) active() bool {
	if s == nil || s.ended || s.host.detached || s.host.port != nil && s.host.port.closed {
		return false
	}
	if s.state != nil && !s.state.alive(s.host) {
		return false
	}
	if s.run != nil && (s.run.closed || s.run.p.BoundFlight && s.run.obj != nil && !s.run.obj.alive()) {
		return false
	}
	if s.hit != nil && s.hit.settled {
		return false
	}
	if s.cast != nil && s.cast.ended && s.cast.flights == 0 {
		return false
	}
	if m := s.member; m != nil && (!s.field.alive() || !m.q.alive() || !m.present && s.host.c.F >= m.until) {
		return false
	}
	return s.until < 0 || s.clock() < s.until
}
func (s *bindingSet) accepts(attack, hit, cast int) bool {
	if s.plan != nil && s.plan.Who == "active" && !s.explicitTargets && s.host.c.Player.Active() != s.host.owner.Index() {
		return false
	}
	switch s.addr.owner {
	case "attack":
		return s.addr.generation == attack
	case "hit":
		return s.addr.generation == hit
	case "cast":
		return s.addr.generation == cast
	}
	return true
}
func (s *bindingSet) find(id string) *liveModifier {
	if s != nil {
		for _, v := range s.slots {
			if v.slot.ID == id {
				return v
			}
		}
	}
	return nil
}
func (v *liveModifier) alive() bool { return v != nil && !v.revoked && v.group.active() }

// Shields are owned by the player, so two receivers of the same closure
// must not share the key used by their per-character modifier lists.
func (v *liveModifier) shieldKey() string {
	return fmt.Sprintf("bp.shield.%d.%d", v.group.host.owner.Index(), v.nativeID)
}
func (v *liveModifier) nativeKey() string {
	if x := v.group.inline; x != nil {
		return x.key(v.group.host, v.index)
	}
	m := v.slot.Source
	tag := ""
	if len(m.Tags) == 1 {
		tag = m.Tags[0]
	}
	return fmt.Sprintf("bp.mod.%d|%s|%s|%s", v.nativeID, m.Signature.Step, m.Stat, tag)
}
func (v *liveModifier) remove(reason string) {
	if v == nil || v.revoked {
		return
	}
	v.revoked = true
	h, k := v.group.host.owner, v.nativeKey()
	switch v.slot.Source.Kind {
	case "stat":
		h.DeleteStatMod(k)
	case "attack":
		if sig := v.slot.Source.Signature; sig != nil && sig.Step == rules.StepContributor {
			b := bus(v.group.host.c)
			b.contributors = slices.DeleteFunc(b.contributors, func(m *liveModifier) bool { return m == v })
		} else {
			h.DeleteAttackMod(k)
		}
	case "react":
		h.DeleteReactBonusMod(k)
	case "healBonus":
		h.DeleteHealBonusMod(k)
	case "poiseReduction":
		v.group.host.c.Player.RemovePoiseMod(h.Index(), fmt.Sprintf("bp.poise.%d", v.nativeID))
	case "cooldown":
		h.DeleteCooldownMod(k)
	case "stamina":
		v.group.host.c.Player.RemoveStamPercentMod(fmt.Sprintf("bp.stamina.%d", v.nativeID))
	case "shieldBonus":
		v.group.host.c.Player.Shields.RemoveShieldBonusMod(v.shieldKey())
	}
	if reason != "remove" || v.group.state == nil || !v.group.state.traceEnded {
		v.trace(reason, 0)
	}
}
func (s *bindingSet) close(reason string) {
	if s == nil || s.ended {
		return
	}
	s.ended = true
	for _, v := range s.slots {
		v.remove(reason)
	}
	if s.host.activeMods[s.addr] == s {
		delete(s.host.activeMods, s.addr)
	}
}
func (v *liveModifier) readStored() float64 {
	if x := v.group.inline; x != nil {
		return x.stored[v.index]
	}
	return v.stored
}
func (v *liveModifier) write(value float64) {
	v.stored = value
	if x := v.group.inline; x != nil {
		x.stored[v.index] = value
	}
	v.sampled = v.group.host.c.F
	v.trace("write", value)
}
func (v *liveModifier) current() float64 {
	s := v.group
	defer s.host.port.selectingEffect(s.addr.target)()
	if !v.alive() {
		return 0
	}
	if v.reading {
		// A legacy transfer reads the contributing stat without itself.
		if s.plan != nil && s.plan.Provider {
			return 0
		}
		bus(s.host.c).fail("读取面板形成实时循环 · %s → %s.%s → %s。请改读基础面板或捕获值", s.host.spec.ID, s.addr.key, v.slot.ID, v.slot.Source.Stat)
		return 0
	}
	v.reading = true
	defer func() { v.reading = false }()
	m := &v.slot.Source
	if x := s.inline; x != nil {
		if v.slotSample() != "capture" {
			v.sampled = s.host.c.F
		} else if v.slot.Formula.Local == "initial."+v.slot.ID {
			v.sampled = s.born
		}
		return s.host.finalValue(x, v.index)
	}
	if m.Signature.Sample == "capture" {
		return v.stored
	}
	v.sampled = s.host.c.F
	if s.plan.Provider {
		if source := s.host.port.program(); source != nil {
			return source.eval(m.Value)
		}
	}
	return s.host.eval(m.Value)
}
func (v *liveModifier) slotSample() string {
	sig := v.slot.Source.Signature
	if sig == nil {
		return "closure"
	}
	if v.group.inline == nil || sig.Sample == "launch" {
		return sig.Sample
	}
	// A state may wire the live input, a stored capture, or an entire
	// time-dependent expression into its result, overriding the default.
	switch v.slot.Formula.Local {
	case "live." + v.slot.ID:
		return "live"
	case "stored." + v.slot.ID, "initial." + v.slot.ID:
		return "capture"
	default:
		return "closure"
	}
}
func (s *bindingSet) add(slot ClosureEffect, initial float64, priority int) {
	b := bus(s.host.c)
	b.nextMod++
	v := &liveModifier{group: s, slot: slot, index: len(s.slots), initial: initial, stored: initial, id: b.nextMod, nativeID: b.nextMod, priority: priority, sampled: s.born}
	s.slots = append(s.slots, v)
	if offer := slot.Source.Provide; offer != nil && offer.Limit > 0 {
		if s.pools == nil {
			s.pools = map[string]*rules.Quota{}
		}
		if s.pools[offer.Quota] == nil {
			s.pools[offer.Quota] = rules.NewQuota(offer.Quota, offer.Policy, offer.Limit)
		}
		v.quota = s.pools[offer.Quota]
	}
}
func (v *liveModifier) register() {
	if v.revoked {
		return
	}
	if v.offer == nil && v.slot.Source.Kind == "port" {
		v.attachOffer()
	}
	if v.slot.Source.Kind != "port" {
		v.attachNative()
	}
}
func (s *bindingSet) attach() {
	for _, v := range s.slots {
		v.register()
		v.trace("bind", v.initial)
	}
}
func (in *instance) planBinding(p *BindPlan, q object, member *areaMember, source *abilityOverride) (*bindingSet, bool) {
	host := in
	if q.h != nil {
		host = in.recipient(q.h, true)
	} else if q.t == nil {
		return nil, false
	}
	defer host.port.selectingEffect(q)()
	s := &bindingSet{host: host, plan: p, born: in.c.F, until: -1, addr: modAddress{key: p.Key, owner: p.Owner, target: q}}
	s.start = s.clock()
	switch p.Owner {
	case "mount":
	case "timer":
		n := in.eval(*p.Frames)
		if !validObjectFrame(n, 0) {
			return nil, false
		}
		if n > 0 {
			s.until = s.start + int(n)
		}
	case "buff":
		s.state, _ = host.findBuff(*p.State)
		if s.state == nil {
			return nil, false
		}
		s.addr.generation = int(s.state.serial)
	case "member":
		if member == nil || source == nil || source.contextObject == nil || !member.present {
			return nil, false
		}
		s.member = member
		s.addr.member = member
		s.field = source.contextObject
		s.addr.generation = s.field.instance
	case "cast":
		if source == nil || source.impact == nil || source.contextObject != nil {
			return nil, false
		}
		s.cast = source.impact
		if c := source.strikeContext; c != nil {
			s.cast = c.run.castOwner
		}
		if s.cast == nil || s.cast.ended || source.vars["casting"] == 0 {
			return nil, false
		}
		s.addr.generation = s.cast.bindingID(in.port.bus)
	case "attack", "hit":
		if source == nil || source.strikeContext == nil {
			return nil, false
		}
		ctx := source.strikeContext
		s.run = ctx.run
		if p.Owner == "attack" {
			if ctx.stage != "prepare" && ctx.stage != "ready" {
				return nil, false
			}
			s.addr.generation = s.run.id
		} else {
			if ctx.stage != "before" || ctx.hit == nil {
				return nil, false
			}
			s.hit = ctx.hit
			s.addr.generation = s.hit.id
		}
	default:
		return nil, false
	}
	if !s.active() {
		return nil, false
	}
	for _, slot := range p.Slots {
		m := slot.Source
		sig := m.Signature
		if sig == nil || sig.Side == "target" && q.t == nil || sig.Side != "target" && q.h == nil {
			return nil, false
		}
		var value float64
		if p.Provider && source != nil {
			// An on-demand transfer must not sample once during registration:
			// the source's sibling traits may still be initializing.
			if sig.Sample != "live" {
				value = source.eval(m.Value)
			}
		} else {
			value = host.eval(m.Value)
		}
		if math.IsNaN(value) || math.IsInf(value, 0) {
			return nil, false
		}
		priority, ok := host.modPriority(m)
		if !ok {
			return nil, false
		}
		s.add(slot, value, priority)
	}
	return s, in.c.GraphErr == nil
}
func (in *instance) modPriority(m Mod) (int, bool) {
	if m.Signature != nil && m.Signature.Priority != nil {
		v := in.eval(*m.Signature.Priority)
		if !(v >= -10000 && v <= 10000 && math.Trunc(v) == v) {
			return 0, false
		}
		return int(v), true
	}
	if m.Provide != nil {
		return m.Provide.Priority, true
	}
	return 0, true
}
func trackBinding(list []*bindingSet, s *bindingSet) []*bindingSet {
	if len(list) > 32 {
		list = slices.DeleteFunc(list, func(q *bindingSet) bool { return q.ended })
	}
	return append(list, s)
}
func (s *bindingSet) commit() {
	h := s.host
	if h.activeMods == nil {
		h.activeMods = map[modAddress]*bindingSet{}
	}
	if older := h.activeMods[s.addr]; older != nil {
		// Keep the native stats dictionary stable across refresh; the new
		// generation still gets an independent ID for callbacks and replay.
		for _, v := range s.slots {
			if prev := older.find(v.slot.ID); prev != nil {
				v.nativeID = prev.nativeID
			}
		}
		older.close("replace")
	}
	h.activeMods[s.addr] = s
	switch {
	case s.member != nil:
		s.member.bindings = trackBinding(s.member.bindings, s)
	case s.hit != nil:
		s.hit.bindings = trackBinding(s.hit.bindings, s)
	case s.run != nil:
		s.run.bindings = trackBinding(s.run.bindings, s)
	case s.cast != nil:
		s.cast.bindings = trackBinding(s.cast.bindings, s)
	case s.state != nil:
		s.state.dependents = trackBinding(s.state.dependents, s)
	case s.until >= 0:
		var expire func()
		expire = func() {
			if s.ended {
				return
			}
			if d := s.until - s.clock(); d > 0 {
				h.c.Tasks.Add(expire, d)
				return
			}
			s.close("expire")
		}
		h.c.Tasks.Add(expire, s.until-s.start)
	}
	s.attach()
}
func (in *instance) executeModifier(a Action) bool {
	if in.detached || in.port == nil || in.port.closed {
		return false
	}
	if c := a.Alter; c != nil {
		v, _ := in.selectModifier(c.ModRef)
		if !v.alive() {
			return false
		}
		if c.Op == "revoke" {
			v.remove("revoke")
			return true
		}
		x := in.eval(*c.Value)
		if math.IsNaN(x) || math.IsInf(x, 0) || in.c.GraphErr != nil {
			return false
		}
		v.write(x)
		return true
	}
	p := a.Bind
	if p == nil {
		return false
	}
	port := in.port
	if len(p.Inputs) > 0 {
		v := sampledInputs{p: port, node: p.Key, inputs: p.Inputs}
		local := *p
		local.Who = v.choice("who", p.Who, "self", "team", "active")
		local.Hitlag = v.flag("hitlag", p.Hitlag)
		local.Extra = v.flag("extra", p.Extra)
		if p.Inputs.has("tag") {
			tag := v.choice("tag", "any", commandFilters...)
			local.Slots = slices.Clone(p.Slots)
			local.Slots[0].Source.Tags = nil
			if tag != "any" {
				local.Slots[0].Source.Tags = []string{tag}
			}
		}
		if v.bad {
			return false
		}
		p = &local
	}
	before := port.item
	defer func() { port.item = before }()
	source := port.program()
	targets := port.grantSet(a.Targets)
	var member *areaMember
	if p.Owner == "member" {
		if source == nil || source.contextObject == nil || source.contextObject.field == nil {
			return false
		}
		member = source.contextObject.field.contains(before)
		if member == nil {
			return false
		}
		if a.Targets == nil {
			targets = []object{before}
		}
	} else if a.Targets == nil && (p.Who == "active" || p.Who == "team") {
		targets = nil
		for _, u := range in.c.Player.Chars() {
			targets = append(targets, object{h: u})
		}
	}
	if len(targets) == 0 {
		if p.Provider {
			delete(in.latestMods, p.Key)
			if port.pinnedMods != nil {
				delete(port.pinnedMods, p.Key)
			}
			return true
		}
		return false
	}
	sets := make([]*bindingSet, 0, len(targets))
	for _, q := range targets {
		port.item = q
		s, ok := in.planBinding(p, q, member, source)
		if !ok {
			return false
		}
		s.explicitTargets = a.Targets != nil
		sets = append(sets, s)
	}
	// Acquire all receivers and evaluate every input before replacing any handle.
	for _, s := range sets {
		s.commit()
	}
	if port.bus.aid != nil && source != nil {
		defer port.issueAid()()
		for _, s := range sets {
			if s.addr.target.h != nil && (p.Who != "active" || a.Targets != nil || in.c.Player.Active() == s.host.owner.Index()) {
				label := p.Key
				if p.Provider {
					label = p.Label
				}
				port.bus.help(in.owner.Index(), s.host.owner.Index(), aidStat, 0, label)
			}
		}
	}
	if in.latestMods == nil {
		in.latestMods = map[string][]*bindingSet{}
	}
	in.latestMods[p.Key] = sets
	if port.pinnedMods != nil {
		port.pinnedMods[p.Key] = sets
	}
	return true
}
func (in *instance) selectModifier(q ModRef) (*liveModifier, int) {
	if q.State != nil {
		x, n := in.findBuff(*q.State)
		if x == nil {
			return nil, n
		}
		return x.inline.find(q.Slot), n
	}
	sets := in.latestMods[q.Key]
	if in.port != nil && in.port.pinnedMods != nil {
		if items, ok := in.port.pinnedMods[q.Key]; ok {
			sets = items
		}
	}
	index := 1
	if q.Index != nil {
		raw := in.eval(*q.Index)
		if !validObjectFrame(raw, 1) {
			return nil, 0
		}
		index = int(raw)
	}
	var selected *liveModifier
	count := 0
	for i, s := range sets {
		v := s.find(q.Slot)
		if v.alive() {
			count++
			if i+1 == index {
				selected = v
			}
		}
	}
	return selected, count
}
func (in *instance) readModifier(q ModRef) float64 {
	v, count := in.selectModifier(q)
	if q.Field == "count" {
		return float64(count)
	}
	if !v.alive() {
		return 0
	}
	return v.field(q.Field)
}

func (v *liveModifier) field(field string) float64 {
	s := v.group
	m := v.slot.Source
	h := s.host
	flag := func(v bool) float64 {
		if v {
			return 1
		}
		return 0
	}
	switch field {
	case "exists":
		return 1
	case "id":
		return float64(v.id)
	case "owner":
		return float64(h.port.owner.Index() + 1)
	case "receiver":
		return s.addr.target.id()
	case "source":
		return float64(slices.Index(modOwners, s.addr.owner) + 1)
	case "serial":
		return float64(s.addr.generation)
	case "born":
		return float64(s.born)
	case "age":
		return float64(s.clock() - s.start)
	case "left":
		if s.state != nil {
			return h.local(s.state, "left")
		}
		if s.until >= 0 {
			return float64(max(0, s.until-s.clock()))
		}
	case "stored":
		return v.readStored()
	case "initial":
		return v.initial
	case "attribute":
		if m.Kind == "stat" || m.Kind == "attack" {
			return float64(statFor(m.Stat) + 1)
		}
	case "kind":
		return float64(slices.Index([]string{"stat", "attack", "react", "port", "healBonus", "shieldBonus", "stamina", "poiseReduction", "cooldown"}, m.Kind) + 1)
	case "unit":
		return float64(slices.Index([]rules.Unit{rules.Amount, rules.Percent, rules.Factor, rules.Number, rules.Boolean}, v.portUnit()) + 1)
	case "priority":
		return float64(v.priority)
	case "sampleFrame":
		return float64(v.sampled)
	case "step", "side":
		if m.Signature != nil {
			if field == "step" {
				return float64(slices.Index(modSteps, m.Signature.Step) + 1)
			}
			return float64(slices.Index([]string{"actor", "recipient", "healer", "target"}, m.Signature.Side) + 1)
		}
	case "canRead", "final":
		ok := v.canEvaluate()
		if field == "canRead" {
			return flag(ok)
		}
		if ok {
			return v.current()
		}
	default:
		if v.quota != nil {
			return v.quota.Read(field)
		}
	}
	return 0
}
func (v *liveModifier) portUnit() rules.Unit {
	m := v.slot.Source
	if m.Signature != nil {
		return m.Signature.Unit
	}
	if m.Provide != nil {
		return m.Provide.Unit
	}
	if m.Kind == "stat" || m.Kind == "attack" {
		return rules.StatUnit(m.Stat)
	}
	return rules.Percent
}
func (v *liveModifier) matchesAttack(a *info.AttackEvent) bool {
	if !v.alive() {
		return false
	}
	if a != nil {
		return v.group.accepts(a.ModAttack, a.ModContact, a.ModCast)
	}
	return v.group.accepts(0, 0, 0)
}

func (v *liveModifier) canEvaluate() bool {
	h := v.group.host
	m := v.slot.Source
	if !v.alive() {
		return false
	}
	if m.Kind == "port" || m.Kind == "attack" || m.Kind == "react" {
		if h.port == nil {
			return false
		}
		if p := h.port.program(); p != nil {
			if s := p.strikeContext; s != nil {
				if s.hit == nil && (m.Kind == "port" || s.stage != "prepare" && s.stage != "ready") {
					return false
				}
				id := 0
				if s.hit != nil {
					id = s.hit.id
				}
				return v.group.accepts(s.run.id, id, s.run.ae.ModCast)
			}
		}
		return h.port.msg != nil && h.port.msg.attack != nil && v.matchesAttack(h.port.msg.attack)
	}
	return true
}
