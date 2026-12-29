package blueprint

import (
	"math"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// A strike owns immutable launch-time inputs and its own aggregate. Only the
// original cast's explicitly addressed counters and target ICDs are shared.
type strikeRun struct {
	view                           *core.Scan
	bindings                       []*bindingSet
	castOwner                      *impactState
	o                              *abilityOverride
	p                              LaunchSpec
	cb                             *StrikeCallbacks
	act                            *CharAction
	obj                            *livingObject
	state                          *impactState
	restore                        func() func()
	params                         map[string]int
	ae                             info.AttackEvent
	parent                         *strikeScope
	err                            strikeError
	id, frame, src                 int
	parentID, cause                int
	index, count, applied, pending int
	origin                         info.Point

	selection       *spatial.Selection
	locked          []info.Target
	results         []*strikeHit
	total           float64
	closed, snapped bool
	orbiting        bool
	endFlow         bool // synchronous launch from the owning object's end callback
}
type strikeHit struct {
	bindings      []*bindingSet
	id, ordinal   int
	contactFrame  int
	target        info.Target
	event         *info.AttackEvent
	report        info.ContactReport
	damage        float64
	crit, settled bool
}
type strikeScope struct {
	run   *strikeRun
	hit   *strikeHit
	stage string
	// Only a synchronous per-target "before" arm may edit this copy.
	pending *info.AttackEvent
	origin  *message
}

// A child action and a surviving object keep the counters of their creator,
// even when its owner casts the same skill again before the next pulse.
func (o *abilityOverride) strikeState() *impactState {
	if s := o.strikeContext; s != nil {
		return s.run.state
	}
	if x := o.contextObject; x != nil && x.impact != nil {
		return x.impact
	}
	return o.impact
}

// Callback programs may share their creator's cast, ICD and counters. They
// do not share its input. This also covers the hit and damage event adapters.
func (o *abilityOverride) triggeredStrike() bool {
	return o.labTriggered || o.hook != nil && o.hook.attack != nil ||
		o.port != nil && o.port.msg != nil && o.port.msg.attack != nil
}

func (o *abilityOverride) enterStrikeCallback() func() {
	before := o.labTriggered
	o.labTriggered = true
	// A synchronous callback can also enqueue a legacy or native hit. Keep
	// Core.labInput from filling in the outer dispatch's normal again.
	owner := o.owner
	origin := owner.LabOrigin
	owner.LabOrigin = nil
	return func() {
		o.labTriggered = before
		owner.LabOrigin = origin
	}
}

// Freeze ownership once, after sampling the attacker and damage type. The
// flight may land after another input, a recast or a character swap.
func (r *strikeRun) normalAttempt() *info.NormalAttempt {
	o, ai := r.o, &r.ae.Info
	if !r.p.damaging() || r.p.Role == "follow" || ai.ActorIndex != o.owner.Index() || o.triggeredStrike() {
		return nil
	}
	if command := o.commandedNormal(); command != nil {
		return command
	}
	if r.obj != nil || r.state == nil || r.state.labNormal == nil {
		return nil
	}
	// IsDeployable also controls hitlag on real projectiles and on the
	// converted hit of a normal. A separate deployed spell has no such owner.
	if ai.IsDeployable && ai.AttackTag != attacks.AttackTagNormal && ai.AttackTag != attacks.AttackTagDirectStellarConduct {
		return nil
	}
	return r.state.labNormal
}

func (o *abilityOverride) strike(a CharAction) {
	b := bus(o.c)
	if !b.charge(&message{name: "发射攻击", depth: b.attackDepth, node: a.Node}, a.Node) {
		return
	}
	r := &strikeRun{o: o, act: &a, obj: o.contextObject, state: o.strikeState(),
		params: o.inputs, restore: o.port.capture(), frame: o.c.F, src: o.src,
		parent: o.strikeContext, cb: a.Launch.Callbacks}
	if r.obj != nil && r.obj.reason != "" {
		// End programs run after releasing the object slot. Let an immediate
		// launch finish that program, without reviving delayed callbacks.
		r.endFlow = true
		defer func() { r.endFlow = false }()
	}
	if r.cb == nil {
		r.cb = &StrikeCallbacks{}
	}
	if r.parent != nil && r.parent.hit != nil {
		r.parentID = r.parent.hit.id
	}
	var mult float64
	var reaction int
	r.p, mult, reaction = o.sampleStrike(a, &r.err)
	if key := r.p.StoredStats; key != "" {
		panel, ok := o.port.lookupPanel(key)
		if !ok || r.p.SkipStats || r.p.InheritStats {
			r.err.fail(4, r.p.site("storedStats", a.Node), "stored", "已保存面板缺少执行上下文，或与其他取样方式冲突")
		} else {
			// Freeze now, before the enclosing scope exits or the next cast begins.
			r.ae.Snapshot = panel
		}
	}
	if r.p.InheritStats && (r.p.SkipStats || r.parent == nil || !r.parent.run.snapped || r.parent.stage == "then") {
		r.err.fail(4, r.p.site("snapshot", a.Node), "inheritStats", "继承快照需要已取样的上一次攻击，且不能同时跳过角色面板")
	}
	if r.err.code == 0 {
		r.prepareTargets()
	}
	if r.err.code != 0 {
		if o.c.Flags.LogDebug {
			o.c.Log.NewEvent("蓝图攻击 · 拒绝", glog.LogSimEvent, o.owner.Index()).Write("node", r.err.node).Write("port", r.err.port).Write("code", r.err.code).Write("reason", r.err.detail)
		}
		r.emit("rejected", nil, r.cb.Rejected)
		return
	}
	b.attackID++
	r.id = b.attackID
	p := &r.p
	if o.c.Flags.LogDebug {
		request := r.state.labRequest
		if o.contextObject != nil && o.contextObject.impact == r.state {
			request = o.contextObject.labRequest
		}
		if request == 0 && o.contextObject == nil && o.c.LabRequest > 0 && o.c.Player.Active() == o.owner.Index() {
			request = o.c.LabRequest
		}
		r.ae.Lab = &info.LabDecision{Publisher: o.owner.Index() + 1, Node: a.Node, Request: request, Slot: o.ability, Cast: r.state.cast, Parent: r.parentID}
		if x := o.contextObject; x != nil {
			r.ae.Lab.Object = x.instance
			r.ae.Lab.ObjectBorn = x.born
			r.ae.Lab.ObjectName = x.label
		}
		if o.port != nil && o.port.msg != nil {
			msg := o.port.msg
			l := r.ae.Lab
			l.Trigger = msg.name
			l.TriggerRequest = msg.labRequest
			l.TriggerID = msg.id
			l.TriggerFrame = msg.frame
			l.TriggerSource = int(msg.source.id())
			l.TriggerTarget = int(msg.target.id())
			if msg.attack != nil && msg.attack.Lab != nil {
				if msg.attack.Lab.Request != 0 {
					l.TriggerRequest = msg.attack.Lab.Request
				}
				l.TriggerContact = msg.attack.Lab.Contact
			}
		}
	}
	h := p.Damage
	if !p.damaging() {
		h.Element = p.Aura.Element
		h.Label = o.name + " · 单独附着"
	}
	if h.Label == "" {
		h.Label = o.name + " · 主攻击"
		if p.Role == "follow" {
			h.Label = o.name + " · 追击"
		}
	}
	// Attribute the hit, its launch modifiers and deferred snapshot to the
	// designated party member. The graph, origin object and callbacks stay
	// with their publisher, including during a swap or a nested projection.
	attacker := o.owner
	if p.attacker != 0 {
		attacker = o.c.Player.ByIndex(p.attacker - 1)
	}
	ai := info.AttackInfo{ActorIndex: attacker.Index(), Abil: h.Label, Element: abilityElement(h.Element), Mult: mult, FlatDmg: h.Flat, IgnoreInfusion: h.IgnoreInfusion, IsDeployable: h.Deployable, PoiseDMG: h.Poise, HitlagFactor: p.Factor, HitlagHaltFrames: p.Hitlag, CanBeDefenseHalted: p.DefenseHalt}
	if r.ae.Lab != nil {
		r.ae.Lab.Ability = h.Label
		r.ae.Lab.Element = ai.Element.String()
	}
	if p.damaging() {
		ai.AttackTag = abilityTag(h.Tag)
		ai.HitWeakPoint = h.WeakPoint
		ai.HitlagOnHeadshotOnly = p.HeadshotOnly
		ai.NoImpulse = p.NoImpulse
		ai.UseHP, ai.UseDef, ai.UseEM = h.Scaling == "hp", h.Scaling == "def", h.Scaling == "em"
		switch h.Arkhe {
		case "pneuma":
			ai.Arkhe = info.ArkhePneuma
		case "ousia":
			ai.Arkhe = info.ArkheOusia
		}
		ai.IgnoreDefPercent = h.IgnoreDefense
	}
	if p.Aura != nil {
		ai.Durability = info.Durability(25 * p.Aura.Units)
		ai.GadgetGauge = info.Durability(25 * p.Aura.GadgetUnits)
	}
	setStrikeTags(&ai, p, reaction)
	ai.FinalPulse = p.finalPulse
	r.ae.SourceFrame = o.c.F
	if p.NativeBeam && h.Beam {
		if host, ok := o.host.(beamSource); ok {
			ai.AdditionalTags = nil
			if h.Nightsoul {
				ai.AdditionalTags = []attacks.AttackTag{attacks.AttackTagNightsoul}
			}
			if cb := host.PrepareChargeBeam(&ai); cb != nil {
				r.ae.Callbacks = []info.AttackCBFunc{cb}
			}
		}
	}
	r.ae.Info = ai
	r.ae.Normal = r.normalAttempt()
	r.ae.ModAttack = r.id
	r.ae.ModPayload = p.payload
	if r.obj == nil && r.state != nil && (!r.state.ended || r.parent != nil && r.parent.run.castOwner == r.state) {
		r.castOwner = r.state
		r.state.flights++
		r.ae.ModCast = r.state.bindingID(b)
	}
	if len(r.cb.Prepare) > 0 {
		r.emit("prepare", nil, r.cb.Prepare)
	}
	if p.damaging() && o.c.Rules != nil {
		r.ae.ModLaunch = o.c.Rules.Capture(o.c.F, attacker.Index(), r.id, r.ae.ModCast)
	}
	r.observe("launch", nil)
	r.operands(mult, reaction)
	// Match QueueAttack's original scheduling: enqueue the remaining flight
	// only at sampling time, including synchronous zero-duration transitions.
	if p.damaging() {
		r.after(p.Snapshot, func() {
			if p.InheritStats {
				r.ae.Snapshot = r.parent.run.ae.Snapshot
			} else if !p.SkipStats && p.StoredStats == "" {
				r.ae.Snapshot = attacker.Snapshot(&r.ae.Info)
			}
			if !r.snapshotBonus() {
				r.releaseBindings()
				return
			}
			r.snapped = true
			r.emit("ready", nil, r.cb.Ready)
			r.after(p.Delay-p.Snapshot, r.beginImpact)
		})
	} else {
		r.after(p.Delay, r.resolve)
	}
	r.emit("then", nil, a.Then)
}
func (r *strikeRun) after(delay int, f func()) {
	if delay == 0 {
		f()
		return
	}
	if r.p.BoundFlight {
		if job := r.obj.after(delay, f); job != nil {
			job.abandoned = r.releaseBindings
		} else {
			r.releaseBindings()
		}
		return
	}
	r.o.c.Tasks.Add(f, delay)
}

func (r *strikeRun) prepareTargets() {
	p := &r.p
	a, o := p.Area, r.o
	center := o.c.Combat.Player()
	var position info.Point
	var target info.Target
	if o.hook != nil {
		target = o.hook.target
	}
	if target == nil && o.port.msg != nil {
		target = o.port.msg.target.t
	}
	single := p.Center == "victim" || p.Center == "currentVictim"
	switch p.Center {
	case "currentVictim":
		if o.port.item.t == nil || o.port.item.t.Type() != info.TargettableEnemy {
			r.err.fail(4, p.site("center", p.Probe), "center", "锁定单体目标需要当前正在遍历的敌人")
			return
		}
		center = o.port.item.t
	case "primary":
		center = nil
		for _, v := range o.c.Combat.Enemies() {
			if v != nil && v.Key() == o.c.Combat.DefaultTarget {
				center = v
				break
			}
		}
	case "target":
		center = target
	case "victim":
		if target == nil {
			r.err.fail(4, p.site("center", p.Probe), "center", "读取本次目标需要命中上下文")
			return
		}
		center = target
	case "fixed", "origin", "current", "object", "impact":
		center = nil
		var ok bool
		switch p.Center {
		case "fixed":
			ok = true
		case "impact":
			if o.port.msg != nil {
				position, ok = o.port.msg.impact, o.port.msg.hasImpact
			}
		case "origin":
			if o.port.msg != nil {
				position = o.port.msg.pos
				ok = true
			}
		case "current":
			position, ok = o.port.position(o.port.item)
		case "object":
			position, ok = r.obj.sourcePosition()
		}
		if !ok {
			r.err.fail(4, p.site("center", p.Probe), "center", "缺少可用的对象位置")
			return
		}
	}
	if center != nil {
		position = center.Pos()
	}
	r.origin = position
	var c interface{ Pos() info.Point } = position
	if center != nil {
		c = center
	}
	var ap info.AttackPattern
	switch {
	case single:
		ap = combat.NewSingleTargetHit(center.Key())
	case p.Center == "towardObject":
		endpoint, ok := r.obj.sourcePosition()
		if !ok || center == nil {
			r.err.fail(4, p.site("center", p.Probe), "center", "需要角色和来源实例的位置")
			return
		}
		ap = a.orientedPattern(position, info.CalcDirection(position, endpoint))
	default:
		ap = a.pattern(c)
	}
	if p.ViewTargets != nil {
		if scan, enabled := o.port.scan(p.ViewTargets); enabled {
			r.view = &scan
		}
	}
	if p.Targets != nil {
		ap.Selected = map[info.TargetKey]info.Target{}
		for _, q := range o.port.selectObjects(p.Targets) {
			if q.t != nil {
				ap.Selected[q.t.Key()] = q.t
			}
		}
	}
	if single {
		if ap.Selected != nil && ap.Selected[center.Key()] != center {
			ap.Selected = map[info.TargetKey]info.Target{}
		} else {
			ap.Selected = map[info.TargetKey]info.Target{center.Key(): center}
		}
	}
	if center == nil && (p.Center == "primary" || p.Center == "target") {
		ap.Selected = map[info.TargetKey]info.Target{}
	}
	if p.Index != nil {
		v := o.eval(*p.Index)
		if !(v >= 0 && v <= 1e9 && math.Trunc(v) == v) {
			r.err.bounds(p.site("index", p.Probe), "index", v)
			return
		}
		r.index = int(v)
	}
	r.ae.Pattern = ap
	if p.Timing == "lock" || p.SetOnly || single {
		r.locked = r.selectTargets()
	}
}
func (r *strikeRun) selectTargets() []info.Target {
	p, ap := r.p, r.ae.Pattern
	scene := r.o.c.Combat.Scene
	r.selection = scene.Select(p.SetOnly)
	targets := make([]info.Target, 0, 4)
	seen := map[info.TargetKey]bool{}
	for _, t := range r.o.c.Combat.Enemies() {
		if !info.Undefeated(t) || seen[t.Key()] {
			continue
		}
		if ap.Selected != nil && ap.Selected[t.Key()] != t {
			r.selection.Record(scene, t, "filtered")
			continue
		}
		if !p.SetOnly {
			if hit, _ := t.AttackWillLand(ap); !hit {
				r.selection.Record(scene, t, "outside")
				continue
			}
		}
		r.selection.Record(scene, t, "candidate")
		seen[t.Key()] = true
		targets = append(targets, t)
	}
	order := p.Order
	origin := r.origin
	if order == "native" && (p.Area.Limit > 0 || p.Limit > 0) {
		order = "near"
		origin = r.o.c.Combat.Player().Pos()
	}
	if order == "random" {
		r.o.c.Rand.Shuffle(len(targets), func(i, j int) { targets[i], targets[j] = targets[j], targets[i] })
	} else if order != "native" {
		sort.SliceStable(targets, func(i, j int) bool {
			l, h := targets[i], targets[j]
			if order == "highestHP" {
				hp := func(t info.Target) float64 {
					if v, ok := t.(interface{ HP() float64 }); ok {
						return v.HP()
					}
					return 0
				}
				if a, b := hp(l), hp(h); a != b {
					return a > b
				}
			}
			if order == "near" || order == "far" {
				dl, dh := origin.Distance(l.Pos()), origin.Distance(h.Pos())
				if dl != dh {
					if order == "near" {
						return dl < dh
					}
					return dl > dh
				}
			}
			if order == "reverse" {
				return l.Key() > h.Key()
			}
			return l.Key() < h.Key()
		})
	}
	if len(targets) > 0 && p.Area.Pick == "rotate" {
		pos := r.index % len(targets)
		r.selection.Chosen(targets[pos : pos+1])
		return targets[pos : pos+1]
	}
	for _, limit := range []int{p.Area.Limit, p.Limit} {
		if limit > 0 && len(targets) > limit {
			targets = targets[:limit]
		}
	}
	r.selection.Chosen(targets)
	return targets
}

// A single attack owns all orbital contacts. Its ready and complete arms
// fire only once. Contact, application and settlement remain per target.
func (r *strikeRun) beginImpact() {
	if r.ae.Normal == nil && r.o.owner.LabOrigin != nil {
		defer r.o.enterStrikeCallback()()
	}
	if m := r.p.Window; m != nil {
		area := r.p.Area
		var live func() bool
		if m.Cast {
			live = func() bool {
				return r.state != nil && !r.state.ended && r.o.c.Player.Active() == r.o.owner.Index() && r.src == r.o.src
			}
		}
		ae := r.ae
		ae.Contact = r.submit
		r.orbiting = true
		r.o.c.StartWindow(&ae, *m, info.Point{X: area.OffsetX, Y: area.OffsetY}, area.Rotation, live, func() { r.orbiting = false; r.endImpact() })
		return
	}
	if r.view != nil {
		r.locked, r.selection = r.o.c.ViewTargets(*r.view)
		r.resolve()
		return
	}
	if r.p.Orbit == nil {
		// For a channel the graph owns the original flight, not a new launch
		// per frame. Its completion and binding release wait for the last contact.
		if h := r.o.c.Steering; h != nil && r.p.damaging() && r.locked == nil && r.ae.Pattern.Selected == nil && r.p.Limit == 0 && r.p.Area.Limit == 0 && !r.p.Damage.Split {
			ae := r.ae
			ae.Contact = r.submit
			r.orbiting = true
			if h.TrySweep(&ae, func() { r.orbiting = false; r.endImpact() }) {
				return
			}
			r.orbiting = false
		}
		r.resolve()
		return
	}
	r.orbiting = true
	r.o.c.Combat.StartOrbit(r.ae.Info.ActorIndex, r.ae.Info.Abil, *r.p.Orbit, r.p.Area.Width, func(ap info.AttackPattern) {
		r.ae.Pattern = ap
		r.resolve()
	}, func() {
		r.orbiting = false
		r.endImpact()
	})
}

// Only resample the pose. Candidate identities, the attack values, the
// local offsets and the snapshot all retain their original time bases.
func (r *strikeRun) refreshImpactCenter() {
	if r.p.Center != "ownerImpact" {
		return
	}
	player := r.o.c.Combat.Player()
	r.origin = player.Pos()
	r.ae.Pattern.Shape = r.p.Area.pattern(player).Shape
}

func (r *strikeRun) resolve() {
	r.refreshImpactCenter()
	r.o.c.AimStream(&r.ae)
	targets := r.locked
	if targets == nil {
		targets = r.selectTargets()
	}
	// Intersect the captured references with live instances. A replacement with
	// the same key cannot inherit a projectile in flight.
	current := map[info.TargetKey]info.Target{}
	for _, t := range r.o.c.Combat.Enemies() {
		if info.Undefeated(t) {
			current[t.Key()] = t
		}
	}
	live := make([]info.Target, 0, len(targets))
	for _, t := range targets {
		if current[t.Key()] == t {
			live = append(live, t)
		}
	}
	if r.p.damaging() {
		event := r.ae
		event.Order = live
		// Fix the denominator once per attack. Individual reactions, defence
		// and per-target effects such as quills are evaluated after this point.
		if r.p.Damage.Split && len(live) > 1 {
			event.Info.Mult /= float64(len(live))
			event.Info.FlatDmg /= float64(len(live))
		}
		// Collision has already taken place. Keep the original shape for
		// gadget interaction but never run a second AOE on the ordered enemies.
		if r.locked != nil {
			event.Pattern.Selected = map[info.TargetKey]info.Target{}
			for _, t := range live {
				event.Pattern.Selected[t.Key()] = t
			}
			event.Pattern.SelectionOnly = true
		}
		event.Contact = r.submit
		r.o.c.QueueSelectedAttack(&event, 0, r.selection)
	} else {
		scene := r.o.c.Combat.Scene
		view := scene.Begin(&r.ae, r.selection, true)
		if view != nil {
			view.Locked = r.locked != nil
		}
		for _, t := range live {
			if info.Undefeated(t) {
				view.Record(scene, t, "aura")
				r.applyOnly(t)
			}
		}
	}
	if !r.orbiting {
		r.endImpact()
	}
}
func (r *strikeRun) endImpact() {
	if r.count == 0 {
		r.o.impactLog(r.state.cast, "未命中", info.InvalidTargetKey, 0, r.parentID, 0, r.ae.Lab)
		r.emit("missed", nil, r.cb.Missed)
	}
	if r.pending == 0 {
		// ApplyElementOnly schedules actual aura attachment on the native
		// combat queue. An aggregate must run after those writes, too.
		if !r.p.damaging() && r.count > 0 {
			r.o.c.Combat.Tasks.Add(r.finish, 0)
		} else {
			r.finish()
		}
	}
}
func (r *strikeRun) attemptsAura() bool {
	return r.ae.Info.Durability > 0 && r.ae.Info.Element != attributes.Physical
}
func (r *strikeRun) open(t info.Target, ae *info.AttackEvent) *strikeHit {
	b := bus(r.o.c)
	b.contactID++
	r.count++
	h := &strikeHit{contactFrame: r.o.c.F, id: b.contactID, ordinal: r.count, event: ae, target: t}
	if len(r.cb.Complete) > 0 {
		r.results = append(r.results, h)
	}
	ae.Report = &h.report
	if ae.Lab != nil {
		record := *ae.Lab
		ae.Lab = &record
		record.Contact = h.id
		if spec := r.p.Aura; spec != nil && r.attemptsAura() {
			record.AuraNode = spec.Node
			record.CooldownNode = r.p.site("icd", "")
			record.Intended = spec.Units
			if r.p.ICD == "custom" {
				record.Group = spec.Group
				record.Period = spec.Frames
				record.Every = spec.Every
				record.TimerOnly = spec.TimerOnly
				v := r.state.applications[seriesKey{spec.Group, t.Key()}]
				if v.end <= r.o.c.F {
					v = auraSeries{end: r.o.c.F + spec.Frames}
				}
				record.Opened = v.end - spec.Frames
				record.Resets = v.end
				record.Position = v.hits + 1
			}
		}
	}
	if r.attemptsAura() && r.p.ICD == "custom" && !r.state.apply(r.p.Aura, t.Key(), r.o.c.F) {
		if ae.Lab != nil {
			ae.Lab.Suppressed = "custom"
		}
		ae.Info.Durability = 0
	}
	return h
}
func (r *strikeRun) submit(t info.Target, ae *info.AttackEvent) func() {
	h := r.open(t, ae)
	ae.ModContact = h.id
	if len(r.cb.Before) > 0 {
		r.emit("before", h, r.cb.Before)
	}
	name := "仅伤害"
	if r.p.Role == "follow" {
		name = "追击"
	} else if r.attemptsAura() && ae.Info.Durability > 0 {
		name = "伤害与附着"
	} else if r.attemptsAura() {
		name = "伤害 · 附着冷却"
	}
	units := 0.0
	if r.attemptsAura() {
		units = float64(ae.Info.Durability) / 25
	}
	r.o.impactLog(r.state.cast, name, t.Key(), h.id, r.parentID, units)
	r.pending++
	ae.Callbacks = append(ae.Callbacks, func(cb info.AttackCB) {
		h.damage, h.crit, h.settled = cb.Damage, cb.IsCrit, true
		if cb.AttackEvent != nil {
			h.event = cb.AttackEvent
		}
		r.total += cb.Damage
		closeBindings(h.bindings, "settled")
		r.emit("contact", h, r.cb.Contact)
		r.pending--
		if r.pending == 0 {
			r.finish()
		}
	})
	return func() {
		r.emit("submitted", h, r.cb.Submitted)
		if r.attemptsAura() {
			r.application(h)
		}
	}
}
func (r *strikeRun) applyOnly(t info.Target) {
	enemy, ok := t.(interface{ ApplyElementOnly(*info.AttackEvent) })
	if !ok {
		return
	}
	ae := r.ae
	h := r.open(t, &ae)
	ae.Pattern = combat.NewSingleTargetHit(t.Key())
	name := "附着冷却"
	units := float64(ae.Info.Durability) / 25
	if units > 0 {
		name = "单独附着"
		ae.Snapshot = r.o.c.Player.ByIndex(ae.Info.ActorIndex).Snapshot(&ae.Info)
		if ae.Lab != nil {
			ae.Lab.Snapshot = ae.Snapshot.SourceFrame
		}
		enemy.ApplyElementOnly(&ae)
	}
	r.o.impactLog(r.state.cast, name, t.Key(), h.id, r.parentID, units, ae.Lab)
	r.application(h)
}
func (r *strikeRun) application(h *strikeHit) {
	if h.report.Applied {
		r.applied++
	}
	r.emit("applied", h, r.cb.Applied)
}
func (r *strikeRun) finish() {
	if r.closed || r.orbiting {
		return
	}
	r.closed = true
	r.releaseBindings()
	r.emit("complete", nil, r.cb.Complete)
}

// HP-scaled flat damage is committed on launch. A separate modifier is
// evaluated at snapshot, including for projectiles whose owner has switched.
func (r *strikeRun) snapshotBonus() bool {
	h := r.p.Damage
	value := h.Bonus
	if h.Inputs.has("bonus") || r.p.Inputs.has("snapshotElement") || r.p.Inputs.has("snapshotScale") || r.p.Inputs.has("snapshotCR") || r.p.Inputs.has("snapshotCD") {
		o := r.o
		old, obj, ctx := o.inputs, o.contextObject, o.strikeContext
		defer func() { o.inputs, o.contextObject, o.strikeContext = old, obj, ctx }()
		defer r.restore()()
		o.inputs, o.contextObject, o.strikeContext = r.params, r.obj, r.parent
		v := sampledInputs{p: o.port, node: h.Node, inputs: h.Inputs, reject: r.err.bounds}
		value = v.get("bonus", h.Bonus, -1e6, 1e6, false)
		// The optional override is evaluated with the original cast's inputs
		// and current resources, after the ordinary infusion has been sampled.
		sample := sampledInputs{p: o.port, node: r.p.site("snapshotElement", r.act.Node), inputs: r.p.Inputs, reject: r.err.bounds}
		if !v.bad && r.p.Inputs.has("snapshotElement") && sample.flag("snapshotWhen", true) {
			el := sample.choice("snapshotElement", h.Element, attackElements...)
			r.ae.Info.Element = abilityElement(el)
		}
		if !v.bad && !sample.bad && r.p.Inputs.has("snapshotScale") {
			sample.node = r.p.site("snapshotScale", r.act.Node)
			scale := sample.get("snapshotScale", 1, 0, 1e6, false)
			if !sample.bad {
				r.ae.Info.Mult *= scale
				if t := o.tape(); t != nil && t.Values() {
					row := o.at(r.act.Addr, "attackInput", "快照时倍率系数")
					row.Strike, row.Cause, row.ParentHit = r.id, r.cause, r.parentID
					row.Node, row.Port, row.Value, row.Unit = sample.node, "snapshotScale", number(scale), "factor"
					t.Put(row)
				}
			}
		}
		// Apply only to this attack's copy of the sampled panel. Already
		// queued shots and the character's live stats must stay unchanged.
		for i, key := range [...]string{"snapshotCR", "snapshotCD"} {
			if v.bad || sample.bad || !r.p.Inputs.has(key) {
				continue
			}
			sample.node = r.p.site(key, r.act.Node)
			bonus := sample.get(key, 0, -1e6, 1e6, false)
			if !sample.bad {
				field := [...]attributes.Stat{attributes.CR, attributes.CD}[i]
				r.ae.Snapshot.Stats[field] += bonus
				if t := o.tape(); t != nil && t.Values() {
					row := o.at(r.act.Addr, "attackInput", [...]string{"本击额外暴击率", "本击额外暴击伤害"}[i])
					row.Strike, row.Cause, row.ParentHit = r.id, r.cause, r.parentID
					row.Node, row.Port, row.Value, row.Unit = sample.node, key, number(bonus), "ratio"
					t.Put(row)
				}
			}
		}
		if v.bad || sample.bad {
			r.emit("rejected", nil, r.cb.Rejected)
			return false
		}
	}
	if value != 0 {
		r.ae.Snapshot.Stats[attributes.DmgP] += value
	}
	return true
}
