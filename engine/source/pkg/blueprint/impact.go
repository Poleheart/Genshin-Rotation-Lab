package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"math"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A single evaluation produces one set of candidate keys. Damage and
// application are payloads of the same contact, never two damage calls.
type Submission struct {
	Targets *Objects
	SetOnly bool
	Probe   string
	Area    HitArea
	Damage  *HitSpec
	Aura    *AuraRequest
	Follow  *FollowRequest
}
type HitArea struct {
	Node                                   string
	Inputs                                 nodeInputs
	Shape, Pick                            string
	Width, Length, OffsetX, OffsetY, Angle float64
	Rotation                               float64 `json:"rotation,omitempty"`
	Limit                                  int
}

// Rotation changes the facing of the volume, not its anchor. Offsets use
// the original local axes so rotating a fan never moves its apex.
func (a *HitArea) facing(dir info.Point) info.Point {
	if a.Rotation == 0 {
		return dir
	}
	return info.DegreesToDirection(a.Rotation).Rotate(dir)
}
func (a *HitArea) pattern(center interface{ Pos() info.Point }) info.AttackPattern {
	offset := info.Point{X: a.OffsetX, Y: a.OffsetY}
	if a.Shape == "circle" {
		return combat.NewCircleHitOnTarget(center, offset, a.Width)
	}
	dir := info.DefaultDirection()
	if t, ok := center.(info.Target); ok {
		dir = t.Direction()
	}
	return a.orientedPattern(center.Pos(), dir)
}

// A line, sector or offset circle can face a deployed object without
// turning the player or changing the facing of the next attack.
func (a *HitArea) orientedPattern(pos, dir info.Point) info.AttackPattern {
	at := info.CalcOffsetPoint(pos, info.Point{X: a.OffsetX, Y: a.OffsetY}, dir)
	dir = a.facing(dir)
	var ap info.AttackPattern
	if a.Shape == "box" {
		ap.Shape = info.NewRectangle(at, a.Width, a.Length, dir)
	} else {
		angle := a.Angle
		if a.Shape == "circle" {
			angle = 360
		}
		ap.Shape = info.NewCircle(at, a.Width, dir, angle)
	}
	ap.SkipTargets[info.TargettablePlayer] = true
	return ap
}

type AuraRequest struct {
	Node           string     `json:"node,omitempty"`
	Inputs         nodeInputs `json:"inputs,omitempty"`
	TimerOnly      bool
	Element, Group string
	Units          float64
	GadgetUnits    float64 `json:"gadgetUnits,omitempty"`
	Frames, Every  int
}
type FollowRequest struct {
	Node    string     `json:"node,omitempty"`
	Inputs  nodeInputs `json:"inputs,omitempty"`
	Counter string
	Shared  bool
	Every   int
	Damage  HitSpec
}
type seriesKey struct {
	group  string
	target info.TargetKey
}
type auraSeries struct{ end, hits int }
type impactState struct {
	labNormal                                *info.NormalAttempt
	labRequest                                int
	path                                      *core.SkillPath
	modID, flights                            int
	ended                                     bool
	bindings                                  []*bindingSet
	applications                              map[seriesKey]auraSeries
	count                                     map[seriesKey]int
	turns                                     map[string]int
	cast, serial                              int
	cancelUntil, resistUntil, vulnerableUntil int
}

func (s *impactState) begin() {
	// Application ICD belongs to the actor and target, not the cast.
	*s = impactState{applications: s.applications, cast: s.cast + 1}
}
func (s *impactState) window(mode string, end int) {
	switch mode {
	case "cancel":
		s.cancelUntil = max(s.cancelUntil, end)
	case "resist":
		s.resistUntil = max(s.resistUntil, end)
	case "vulnerable":
		s.vulnerableUntil = max(s.vulnerableUntil, end)
	}
}
func watchesDrain(actions []CharAction) bool {
	for _, a := range actions {
		for _, list := range a.programs() {
			if watchesDrain(list) {
				return true
			}
		}
		if a.Type == "window" && a.Op == "vulnerable" {
			return true
		}
	}
	return false
}
func (o *abilityOverride) bindInterrupts() {
	enabled := false
	for _, r := range o.spec.Rules {
		enabled = enabled || watchesDrain(r.Do)
	}
	for _, t := range o.spec.Timeline {
		enabled = enabled || t.Clip != nil && t.Clip.Protection == "vulnerable" || t.Window == "vulnerable" || watchesDrain(t.Actions)
	}
	if !enabled {
		return
	}
	o.c.Events.Subscribe(event.OnPlayerHPDrain, func(args ...any) {
		vulnerable := o.c.F < o.impact.vulnerableUntil || o.timelineWindow("vulnerable")
		resist := o.c.F < o.impact.resistUntil || o.timelineWindow("resist") || o.c.Player.ResistsControl(o.owner.Index())
		if o.vars["casting"] == 0 || !vulnerable || resist || len(args) == 0 {
			return
		}
		di, ok := args[0].(*info.DrainInfo)
		if ok && di != nil && di.External && di.Amount > 0 && (di.PoiseDMG <= 0 || di.PoiseBroken) && di.ActorIndex == o.owner.Index() {
			o.exit(o.src)
		}
	}, fmt.Sprintf("bp-window-%d-%s", o.owner.Index(), o.ability))
}
func validateSubmission(s *Submission) error {
	if s == nil || s.Probe == "" || (s.Damage == nil && s.Aura == nil) {
		return fmt.Errorf("missing hit probe or both requests")
	}
	a := s.Area
	if s.SetOnly && s.Targets == nil {
		return fmt.Errorf("缺少候选集合")
	}
	if s.Targets != nil {
		if err := s.Targets.check(0); err != nil {
			return err
		}
	}
	if !contains([]string{"circle", "box", "fan"}, a.Shape) || !contains([]string{"all", "rotate"}, a.Pick) || a.Limit < 0 || a.Limit > 64 || !a.validWidth() || math.Abs(a.OffsetY) > 120 || math.Abs(a.OffsetX) > 120 || math.Abs(a.Rotation) > 360 || a.Shape == "box" && (a.Length <= 0 || a.Length > 120) || a.Shape == "fan" && (a.Angle <= 0 || a.Angle > 360) {
		return fmt.Errorf("invalid hit area")
	}
	valid := func(h *HitSpec) bool {
		return h != nil && h.Delay >= 0 && h.Delay <= 3600 && (h.Element == "physical" || abilityElement(h.Element) != attributes.Physical) && contains([]string{"charge", "normal", "skill", "burst", "plunge"}, h.Tag)
	}
	if s.Damage != nil && !valid(s.Damage) {
		return fmt.Errorf("invalid damage request")
	}
	if r := s.Aura; r != nil {
		if abilityElement(r.Element) == attributes.Physical || r.Units <= 0 || r.Units > 4 || r.Frames < 0 || r.Frames > 36000 || r.Every < 1 || r.Every > 1000 || r.Group == "" {
			return fmt.Errorf("invalid application request")
		}
		if s.Damage != nil && r.Element != s.Damage.Element {
			return fmt.Errorf("contact elements differ")
		}
	}
	if r := s.Follow; r != nil && (s.Damage == nil || r.Counter == "" || r.Every < 1 || r.Every > 1000 || !valid(&r.Damage)) {
		return fmt.Errorf("invalid follow-up")
	}
	return nil
}

func (s *impactState) apply(r *AuraRequest, key info.TargetKey, frame int) bool {
	if r == nil {
		return false
	}
	if r.Frames == 0 {
		return true
	}
	if s.applications == nil {
		s.applications = make(map[seriesKey]auraSeries)
	}
	k := seriesKey{r.Group, key}
	v, ok := s.applications[k]
	if !ok || frame >= v.end {
		v = auraSeries{end: frame + r.Frames}
	}
	allow := v.hits == 0 || !r.TimerOnly && v.hits%r.Every == 0
	v.hits++
	s.applications[k] = v
	return allow
}
func (s *impactState) follow(r *FollowRequest, key info.TargetKey) bool {
	if r == nil {
		return false
	}
	if s.count == nil {
		s.count = make(map[seriesKey]int)
	}
	if r.Shared {
		key = info.InvalidTargetKey
	}
	k := seriesKey{r.Counter, key}
	s.count[k] = (s.count[k] + 1) % r.Every
	return s.count[k] == 0
}

func (o *abilityOverride) candidates(p *Submission) []info.Target {
	a, ok := o.port.sampleArea(p.Area)
	if !ok {
		return nil
	}
	origin := o.c.Combat.Player()
	shape := a.pattern(origin)
	seen := make(map[info.TargetKey]bool)
	var targets []info.Target
	var filter []object
	if p.Targets != nil {
		filter = o.port.selectObjects(p.Targets)
		if len(filter) == 0 {
			return nil
		}
	}
	for _, t := range o.c.Combat.Enemies() {
		if p.Targets != nil && !member(filter, object{t: t}) {
			continue
		}
		if !info.Undefeated(t) || seen[t.Key()] {
			continue
		}
		if ok, _ := t.AttackWillLand(shape); !p.SetOnly && !ok {
			continue
		}
		var probe info.AttackInfo
		if p.Damage != nil {
			probe.AttackTag = abilityTag(p.Damage.Tag)
			if p.Damage.Beam {
				probe.AttackTag = attacks.AttackTagSandroneBeam
			}
		}
		if !info.CanReach(t, &probe, true) {
			continue
		}
		seen[t.Key()] = true
		targets = append(targets, t)
	}
	sort.Slice(targets, func(i, j int) bool {
		x, y := targets[i], targets[j]
		dx, dy := origin.Pos().Distance(x.Pos()), origin.Pos().Distance(y.Pos())
		if dx == dy {
			return x.Key() < y.Key()
		}
		return dx < dy
	})
	if len(targets) > 0 && a.Pick == "rotate" {
		if o.impact.turns == nil {
			o.impact.turns = make(map[string]int)
		}
		pos := o.impact.turns[p.Probe] % len(targets)
		o.impact.turns[p.Probe]++
		return targets[pos : pos+1]
	}
	if a.Limit > 0 && len(targets) > a.Limit {
		targets = targets[:a.Limit]
	}
	return targets
}
func (o *abilityOverride) impactLog(cast int, name string, key info.TargetKey, id, parent int, units float64, trace ...*info.LabDecision) {
	if !o.c.Flags.LogDebug {
		return
	}
	evt := o.c.Log.NewEvent("蓝图命中 · "+name, glog.LogSimEvent, o.owner.Index())
	if len(trace) > 0 && trace[0] != nil {
		evt.Write("lab_detail", trace[0])
	}
	evt.Write("target", key).Write("cast", cast).Write("contact", id).Write("parent", parent).Write("units", units)
}

// A character may add reaction conversion, constellation hooks and a particle
// callback. The graph supplies the shape, hit, multiplier, delay and application.
type beamSource interface {
	PrepareChargeBeam(*info.AttackInfo) info.AttackCBFunc
}

func (o *abilityOverride) prepareDamage(h *HitSpec, label string, units float64) info.AttackEvent {
	if h.Label != "" {
		label = h.Label
	} else {
		label = o.name + " · " + label
	}
	ai := info.AttackInfo{ActorIndex: o.owner.Index(), Abil: label, AttackTag: abilityTag(h.Tag), Element: abilityElement(h.Element), Mult: o.eval(h.Mult), Durability: info.Durability(25 * units)}
	ae := info.AttackEvent{SourceFrame: o.c.F}
	if h.Beam {
		if host, ok := o.host.(beamSource); ok {
			ae.Callbacks = []info.AttackCBFunc{host.PrepareChargeBeam(&ai)}
		}
	}
	ae.Snapshot = o.owner.Snapshot(&ai)
	ae.Info = ai
	return ae
}
func (o *abilityOverride) submit(p *Submission) {
	p = o.sampleSubmission(p)
	if p == nil {
		return
	}
	state := o.impact
	targets := o.candidates(p)
	var shot info.AttackEvent
	if p.Damage != nil {
		amount := 0.0
		if p.Aura != nil {
			amount = p.Aura.Units
		}
		shot = o.prepareDamage(p.Damage, "主攻击", amount)
		if p.Damage.Delay > 0 {
			o.c.Tasks.Add(func() { o.resolveContacts(p, state, targets, shot) }, p.Damage.Delay)
			return
		}
	}
	o.resolveContacts(p, state, targets, shot)
}
func (o *abilityOverride) resolveContacts(p *Submission, state *impactState, targets []info.Target, shot info.AttackEvent) {
	if len(targets) == 0 {
		o.impactLog(state.cast, "未命中", info.InvalidTargetKey, 0, 0, 0)
	}
	for _, t := range targets {
		if !info.Undefeated(t) {
			continue
		}
		key := t.Key()
		state.serial++
		id := state.serial
		units := 0.0
		if (p.Damage == nil || shot.Info.Durability > 0) && state.apply(p.Aura, key, o.c.F) {
			units = p.Aura.Units
		}
		if p.Damage == nil {
			if units == 0 {
				o.impactLog(state.cast, "附着冷却", key, id, 0, 0)
				continue
			}
			ai := info.AttackInfo{ActorIndex: o.owner.Index(), Abil: o.name + " · 单独附着", Element: abilityElement(p.Aura.Element), Durability: info.Durability(25 * units)}
			ap := combat.NewSingleTargetHit(key)
			if enemy, ok := t.(interface{ ApplyElementOnly(*info.AttackEvent) }); ok {
				snap := o.owner.Snapshot(&ai)
				enemy.ApplyElementOnly(&info.AttackEvent{Info: ai, Snapshot: snap, SourceFrame: o.c.F, Pattern: ap})
				o.impactLog(state.cast, "单独附着", key, id, 0, units)
			}
			continue
		}
		name := "仅伤害"
		if units > 0 {
			name = "伤害与附着"
		} else if p.Aura != nil && shot.Info.Durability > 0 {
			name = "伤害 · 附着冷却"
		}
		o.impactLog(state.cast, name, key, id, 0, units)
		hit := shot
		hit.Info.Durability = info.Durability(25 * units)
		hit.Pattern = combat.NewSingleTargetHit(key)
		o.c.QueueAttackEvent(&hit, 0)
		if state.follow(p.Follow, key) {
			state.serial++
			bonus := o.prepareDamage(&p.Follow.Damage, "追击", 0)
			bonus.Pattern = combat.NewSingleTargetHit(key)
			o.impactLog(state.cast, "追击", key, state.serial, id, 0)
			o.c.QueueAttackEvent(&bonus, p.Follow.Damage.Delay)
		}
	}
}

// A zero-width rectangle is a segment. It still intersects collision
// volumes on either side of the line. Discs and fans require a radius.
func (a HitArea) validWidth() bool {
	return a.Width <= 120 && (a.Width > 0 || a.Shape == "box" && a.Width == 0)
}
