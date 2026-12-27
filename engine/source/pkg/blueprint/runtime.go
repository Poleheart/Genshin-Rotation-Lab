package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// instance is one equipped blueprint. Stacks are evaluated lazily inside
// modifier amounts so a buff applied earlier still follows later stack changes.
type pendingTask struct{ layer *layerRef }
type instance struct {
	activeMods  map[modAddress]*bindingSet
	latestMods  map[string][]*bindingSet
	trigger     *actorEvent
	behavior    *abilityOverride
	closing     bool
	actionDepth int
	port        *endpoint
	recipients  map[int]*instance
	parent      *instance

	buffs     map[string][]*buffInstance
	exclusive map[string]*buffInstance
	serial    uint64
	created   map[string]*buffInstance
	pending   map[string]map[*pendingTask]bool
	c         *core.Core
	owner     *character.CharWrapper
	spec      *Spec
	refine    int
	setCount  int
	profile   info.WeaponProfile
	groups    map[string]*groupState
	detached  bool
}

type groupState struct {
	generation []uint64
	born       []uint64
	serial     uint64
	def        Stack
	until      []int
	slots      [][]*buffInstance
	icd        int
	icdHitlag  bool
	// The capacity is capped at 64. New inputs may change the choice of
	// clock without changing the remaining lifetime of earlier layers.
	localClock uint64
}

func newInstance(c *core.Core, h *character.CharWrapper, spec *Spec, refine, setCount int, profile info.WeaponProfile) *instance {
	spec = importEquipment(spec)
	in := &instance{c: c, owner: h, spec: spec, refine: refine, setCount: setCount, profile: profile, groups: map[string]*groupState{}}
	in.bindEndpoint()
	in.initStacks()
	if len(in.spec.Variables) > 0 {
		in.program()
	}
	for i, r := range spec.Rules {
		in.subscribe(i, r)
	}
	in.lifecycle("equip")
	in.equipmentEvent("equip")
	return in
}

// A plan normally constructs a fresh instance. These hooks also support a
// change of set count without resetting the character or other instances.
func (in *instance) lifecycle(name string) {
	for _, r := range in.spec.Rules {
		if r.Event == name && in.conditions(r.When, nil) {
			in.triggered(r, nil)
		}
	}
}
func (in *instance) updatePieces(count int) {
	if in.detached || count == in.setCount {
		return
	}
	in.setCount = count
	for _, child := range in.recipients {
		child.setCount = count
	}
	in.lifecycle("piecesChanged")
	in.equipmentEvent("pieces")
}
func (in *instance) detach() {
	if in.detached || in.closing {
		return
	}
	in.closing = true
	in.lifecycle("unequip")
	in.equipmentEvent("unequip")
	in.stopBehavior()
	if in.port != nil {
		in.port.close()
	}
	for _, g := range in.recipients {
		g.clearGrants()
	}
	clear(in.pending)
	in.clearGrants()
	for id := range in.groups {
		in.resetStacks(id)
	}
}

var reactionKeys = map[event.Event]string{
	event.OnOverload:           "overload",
	event.OnSuperconduct:       "superconduct",
	event.OnMelt:               "melt",
	event.OnVaporize:           "vaporize",
	event.OnFrozen:             "frozen",
	event.OnElectroCharged:     "electrocharged",
	event.OnSwirlHydro:         "swirl",
	event.OnSwirlPyro:          "swirl",
	event.OnSwirlElectro:       "swirl",
	event.OnSwirlCryo:          "swirl",
	event.OnCrystallizeHydro:   "crystallize",
	event.OnCrystallizePyro:    "crystallize",
	event.OnCrystallizeElectro: "crystallize",
	event.OnCrystallizeCryo:    "crystallize",
	event.OnAggravate:          "aggravate",
	event.OnSpread:             "spread",
	event.OnQuicken:            "quicken",
	event.OnBloom:              "bloom",
	event.OnHyperbloom:         "hyperbloom",
	event.OnBurgeon:            "burgeon",
	event.OnBurning:            "burning",
	event.OnLunarCharged:       "lunarcharged",
	event.OnLunarBloom:         "lunarbloom",
	event.OnLunarCrystallize:   "lunarcrystallize",
	event.OnStellarConduct:     "stellarconduct",
	event.OnStellarSwirl:       "stellarswirl",
	event.OnShatter:            "shatter",
}

func (in *instance) subscribe(index int, r Rule) {
	if r.Listen != nil {
		return
	}
	// The event bus replaces subscriptions with equal keys. Keep owners, slots
	// and parallel rules distinct, even for copies of the same graph.
	key := fmt.Sprintf("bp-%d-%t-%d-%s-%s", in.owner.Index(), in.setCount > 0, index, in.spec.ID, r.Event)
	if r.Event == "reaction" {
		if in.c.Elements != nil && r.Reactions == nil {
			in.c.Events.Subscribe(event.OnRuleReaction, in.handler(r, event.OnRuleReaction), key)
		}
		for ev := event.ReactionEventStartDelim + 1; ev < event.ReactionEventEndDelim; ev++ {
			ev := ev
			if r.Reactions != nil && !contains(*r.Reactions, reactionKeys[ev]) {
				continue
			}
			in.c.Events.Subscribe(ev, in.handler(r, ev), key)
		}
		return
	}
	ev, ok := eventFor(r.Event)
	if !ok {
		return
	}
	in.c.Events.Subscribe(ev, in.handler(r, ev), key)
}

func eventFor(name string) (event.Event, bool) {
	switch name {
	case "externalDrain":
		return event.OnPlayerHPDrain, true
	case "hit":
		return event.OnEnemyHit, true
	case "damage":
		return event.OnEnemyDamage, true
	case "skill":
		return event.OnSkill, true
	case "burst":
		return event.OnBurst, true
	case "attack":
		return event.OnAttack, true
	case "heal":
		return event.OnHeal, true
	case "bloom":
		return event.OnBloom, true
	case "hyperbloom":
		return event.OnHyperbloom, true
	case "burgeon":
		return event.OnBurgeon, true
	case "lunarbloom":
		return event.OnLunarBloom, true
	}
	return 0, false
}

func tagFor(name string) attacks.AttackTag {
	switch name {
	case "normal":
		return attacks.AttackTagNormal
	case "charge":
		return attacks.AttackTagExtra
	case "hold":
		return attacks.AttackTagElementalArtHold
	case "skill":
		return attacks.AttackTagElementalArt
	case "burst":
		return attacks.AttackTagElementalBurst
	case "bountiful":
		return attacks.AttackTagBountifulCore
	case "bloom":
		return attacks.AttackTagBloom
	case "hyperbloom":
		return attacks.AttackTagHyperbloom
	case "burgeon":
		return attacks.AttackTagBurgeon
	case "lunarbloom", "lunarbploom": // accept early IR v1 spelling
		return attacks.AttackTagDirectLunarBloom
	case "overload":
		return attacks.AttackTagOverloadDamage
	case "burning":
		return attacks.AttackTagBurningDamage
	case "superconduct":
		return attacks.AttackTagSuperconductDamage
	case "reactionstellarswirl":
		return attacks.AttackTagReactionStellarSwirl
	case "electrocharged":
		return attacks.AttackTagECDamage
	case "lunarcharged":
		return attacks.AttackTagReactionLunarCharge
	case "directlunarcharged":
		return attacks.AttackTagDirectLunarCharged
	case "lunarcrystallize":
		return attacks.AttackTagReactionLunarCrystallize
	case "directlunarcrystallize":
		return attacks.AttackTagDirectLunarCrystallize
	case "stellarconduct":
		return attacks.AttackTagDirectStellarConduct
	}
	return attacks.AttackTagNone
}

func statFor(name string) attributes.Stat { return attributes.StrToStatType(name) }

func (in *instance) handler(r Rule, ev event.Event) event.Hook {
	return func(args ...any) {
		var atk *info.AttackEvent
		for _, v := range args {
			if x, ok := v.(*info.AttackEvent); ok {
				atk = x
				break
			}
		}
		var primary any
		if len(args) > 0 {
			primary = args[0]
		}
		prev := in.trigger
		if atk != nil {
			target, _ := primary.(info.Target)
			var damage float64
			if ev == event.OnEnemyDamage && len(args) > 2 {
				damage, _ = args[2].(float64)
			}
			in.trigger = &actorEvent{attack: atk, target: target, damage: damage}
		} else {
			in.trigger = nil
		}
		defer func() { in.trigger = prev }()
		in.handle(r, ev, primary, atk)
	}
}
func (in *instance) handle(r Rule, ev event.Event, primary any, atk *info.AttackEvent) {
	if in.detached {
		return
	}

	if r.Event == "bloom" || r.Event == "lunarbloom" {
		// Bloom on a gadget (dendro core) does not count for equipment effects.
		if _, ok := primary.(*enemy.Enemy); !ok {
			return
		}
	}
	actor := -1
	switch r.Event {
	case "externalDrain":
		if primary == nil {
			return
		}
		di, ok := primary.(*info.DrainInfo)
		if !ok || di == nil || !di.External || di.Amount <= 0 {
			return
		}
		actor = di.ActorIndex
	case "skill", "burst", "attack":
		actor = in.c.Player.Active()
	case "heal":
		if hi, ok := primary.(*info.HealInfo); ok {
			actor = hi.Caller
		}
	default:
		if atk != nil {
			actor = atk.Info.ActorIndex
		}
	}
	if !in.matchWho(r.Who, actor) {
		if t := in.tape(); t != nil {
			t.Put(in.at(r.Addr, "skip", "行为来源不符", nil))
		}
		return
	}
	if !in.conditions(r.When, atk) {
		if t := in.tape(); t != nil {
			t.Put(in.at(r.Addr, "skip", "装备触发条件未满足", nil))
		}
		return
	}
	in.triggered(r, atk)
}

func (in *instance) matchWho(who string, actor int) bool {
	switch who {
	case "", "self":
		return actor == in.owner.Index()
	case "active":
		return in.c.Player.Active() == in.owner.Index()
	case "any":
		return true
	case "sourceActive":
		return actor >= 0 && actor == in.c.Player.Active()
	case "sourceBack":
		return actor >= 0 && actor != in.c.Player.Active()
	case "background":
		return in.c.Player.Active() != in.owner.Index()
	}
	return false
}

func (in *instance) conditions(cs []Condition, atk *info.AttackEvent) bool {
	for _, c := range cs {
		if len(c.Inputs) > 0 && !in.sampleCondition(&c) {
			return false
		}
		if c.StackAtLeast != nil && in.stackCount(c.StackAtLeast.ID) < c.StackAtLeast.Value {
			return false
		}
		if c.StackBelow != nil && in.stackCount(c.StackBelow.ID) >= c.StackBelow.Value {
			return false
		}
		if c.StatusActive != "" && in.owner.StatusDuration(in.key(c.StatusActive, "")) <= 0 {
			return false
		}
		if c.GameStatus != "" && in.owner.StatusDuration(c.GameStatus) <= 0 {
			return false
		}
		if c.IsActive != nil && (in.c.Player.Active() == in.owner.Index()) != *c.IsActive {
			return false
		}
		if len(c.TagIn) > 0 {
			if atk == nil || !tagIn(c.TagIn, atk.Info.AttackTag) {
				return false
			}
		}
		if c.SetCountAtLeast != nil && in.setCount < *c.SetCountAtLeast {
			return false
		}
	}
	return true
}

func tagIn(names []string, tag attacks.AttackTag) bool {
	for _, name := range names {
		if tagFor(name) == tag {
			return true
		}
	}
	return false
}

type layerRef struct {
	group   *groupState
	slot    int
	version uint64
	suffix  string
}

func (in *instance) actions(as []Action, atk *info.AttackEvent) {
	prev := in.created
	in.created = nil
	defer func() { in.created = prev }()
	in.runActions(as, atk, nil)
}
func (in *instance) runActions(as []Action, atk *info.AttackEvent, layer *layerRef) {
	in.actionDepth++
	defer func() { in.actionDepth-- }()
	for i := range as {
		if !in.runOne(&as[i], atk, layer) {
			return
		}
	}
}
func (in *instance) runOne(item *Action, atk *info.AttackEvent, layer *layerRef) bool {
	a := *item
	if t := in.tape(); t != nil {
		defer in.entered(a)()
	}

	switch a.Type {
	case "behavior":
		in.enterBehavior(a.Behavior, atk, layer)
	case "shared":
		in.port.run(a.Operation, func() { in.runActions(a.Do, atk, layer) }, func() { in.runActions(a.Else, atk, layer) })
	case "guard":
		if a.Guard == nil || !in.conditions([]Condition{*a.Guard}, atk) {
			return false
		}
	case "bindMod", "alterMod":
		if !in.executeModifier(a) {
			in.runActions(a.Else, atk, layer)
			return false
		}
	case "createBuff", "changeBuff":
		if a.Spawn != nil && len(a.Spawn.Inputs) > 0 {
			a.Spawn = in.sampleBuff(a.Spawn)
			if a.Spawn == nil {
				return false
			}
		}
		if a.Change != nil && len(a.Change.Inputs) > 0 {
			change := *a.Change
			v := sampledInputs{p: in.port, node: change.Node, inputs: change.Inputs}
			change.Frames = v.integer("frames", change.Frames, 1, maxActionFrames)
			change.Restart = v.flag("restart", change.Restart)
			if v.bad {
				return false
			}
			a.Change = &change
		}
		if a.Spawn != nil && a.Spawn.MinPieces > in.setCount {
			return true
		}
		if !in.executeForTargets(a, layer) {
			in.runActions(a.Else, atk, layer)
			return false
		}
	case "choose":
		pass := a.Test != nil && in.eval(*a.Test) != 0
		if t := in.tape(); t != nil {
			line := in.at(a.Addr, "branch", "分支", nil)
			line.Unit = "boolean"
			line.Value = traceBool(pass)
			t.Put(line)
		}
		if pass {
			in.runActions(a.Do, atk, layer)
		} else {
			in.runActions(a.Else, atk, layer)
		}
	case "mount":
		if a.Buff != nil && !in.owner.StatModIsActive(in.key(a.Buff.Key, "")) {
			in.addBuff(*a.Buff, "")
		}
	case "unmount":
		in.owner.DeleteStatMod(in.key(a.Ref, ""))
	case "addStack":
		in.addStack(a.Stack)
	case "resetStacks":
		in.resetStacks(a.Stack)
	case "status":
		dur := a.Duration
		if dur <= 0 {
			dur = 1
		}
		in.owner.AddStatus(a.Status, dur, false)
	case "cancelTask":
		delete(in.pending, a.Ref)
	case "schedule":
		if len(a.Inputs) > 0 {
			v := sampledInputs{p: in.port, node: a.Node, inputs: a.Inputs}
			a.Delay = v.integer("delay", a.Delay, 0, maxActionFrames)
			if v.bad {
				return false
			}
		}
		in.schedule(a, layer)
	case "log":
		in.log(a.Message)
	}
	return true
}

func (in *instance) validTask(t *pendingTask) bool {
	l := t.layer
	if l == nil {
		return !in.detached
	}
	return !in.detached && l.group.generation[l.slot] == l.version && (l.group.until[l.slot] < 0 || l.group.until[l.slot] > in.c.F)
}
func (in *instance) schedule(a Action, layer *layerRef) {
	if in.pending == nil {
		in.pending = make(map[string]map[*pendingTask]bool)
	}
	if in.pending[a.Ref] == nil {
		in.pending[a.Ref] = make(map[*pendingTask]bool)
	}
	captured := make(map[string]*buffInstance, len(in.created))
	for k, x := range in.created {
		captured[k] = x
	}
	restore := in.port.capture()
	t := &pendingTask{layer}
	in.pending[a.Ref][t] = true
	in.c.Tasks.Add(func() {
		slots := in.pending[a.Ref]
		if !slots[t] {
			return
		}
		delete(slots, t)
		if len(slots) == 0 {
			delete(in.pending, a.Ref)
		}
		if in.validTask(t) {
			defer restore()()
			prev := in.created
			in.created = captured
			defer func() { in.created = prev }()
			in.runActions(a.Do, nil, layer)
		}
	}, a.Delay)
}

func (in *instance) log(msg string) {
	if in.c.Log == nil {
		return
	}
	in.c.Log.NewEvent("blueprint "+msg, glog.LogDebugEvent, in.owner.Index())
}

// key namespaces every modifier by blueprint so two items cannot overwrite each
// other, and a reload starts from a clean process anyway.
func (in *instance) key(name, extra string) string {
	key := fmt.Sprintf("bp-%s-%s", in.spec.ID, name)
	if extra != "" {
		key += "-" + extra
	}
	return key
}

func base(m Mod, key string) modifier.Base {
	dur := m.Duration
	if dur <= 0 {
		dur = -1
	}
	if m.Hitlag {
		return modifier.NewBaseWithHitlag(key, dur)
	}
	return modifier.NewBase(key, dur)
}

func (in *instance) addBuff(m Mod, extra string) {
	in.install(m, in.key(m.Key, extra), func() float64 { return in.eval(m.Value) })
}
func (in *instance) install(m Mod, key string, amount func() float64) {
	if m.SetCount > in.setCount {
		return
	}

	switch m.Kind {
	case "stat":
		stat := statFor(m.Stat)
		if stat < 0 {
			return
		}
		mod := character.StatMod{Base: base(m, key), AffectedStat: stat, Extra: m.Extra}
		mod.Amount = func() []float64 {
			if !in.conditions(m.When, nil) {
				return nil
			}
			out := make([]float64, attributes.EndStatType)
			out[stat] = amount()
			return out
		}
		in.owner.AddStatMod(mod)
	case "react":
		mod := character.ReactBonusMod{Base: base(m, key)}
		mod.Amount = func(ai info.AttackInfo) float64 {
			if !tagIn(m.Tags, ai.AttackTag) || !in.conditions(m.When, nil) {
				return 0
			}
			return amount()
		}
		in.owner.AddReactBonusMod(mod)
	case "attack":
		stat := statFor(m.Stat)
		if stat < 0 {
			return
		}
		mod := character.AttackMod{Base: base(m, key)}
		mod.Amount = func(a *info.AttackEvent, _ info.Target) []float64 {
			if a == nil || !tagIn(m.Tags, a.Info.AttackTag) || !in.conditions(m.When, a) {
				return nil
			}
			out := make([]float64, attributes.EndStatType)
			out[stat] = amount()
			return out
		}
		in.owner.AddAttackMod(mod)
	}
}

func (in *instance) stackTime(local bool) int {
	if local && in.owner != nil {
		return in.owner.TimePassed
	}
	return in.c.F
}

func (g *groupState) local(slot int) bool {
	return g.localClock&(uint64(1)<<slot) != 0
}

func (g *groupState) setDeadline(slot, value int, local bool) {
	g.until[slot] = value
	g.localClock &^= uint64(1) << slot
	if local {
		g.localClock |= uint64(1) << slot
	}
}

func (in *instance) stackCount(id string) int {
	g := in.groups[id]
	if g == nil || (g.def.ActiveWhile != "" && in.owner.StatusDuration(in.key(g.def.ActiveWhile, "")) <= 0) {
		return 0
	}
	count := 0
	for slot, until := range g.until {
		if until != 0 && (until < 0 || until > in.stackTime(g.local(slot))) {
			count++
		}
	}
	return count
}

func (in *instance) addStack(id string) {
	if in.tape() != nil {
		defer in.traceStack(id, "尝试叠层", in.stackCount(id))
	}
	g := in.groups[id]
	if g == nil || (g.def.ActiveWhile != "" && in.owner.StatusDuration(in.key(g.def.ActiveWhile, "")) <= 0) {
		return
	}
	def := g.def
	if len(def.Inputs) > 0 && !in.sampleStack(g, &def) {
		return
	}
	now := in.stackTime(def.Hitlag)
	if def.ICD > 0 && g.icd > in.stackTime(g.icdHitlag) {
		return
	}
	slot := -1
	for i, until := range g.until[:def.Max] {
		if until == 0 || until > 0 && until <= in.stackTime(g.local(i)) {
			slot = i
			break
		}
	}
	if slot < 0 {
		if def.Policy == 2 {
			if def.Duration == 0 {
				return
			}
			for i := range g.until[:def.Max] {
				g.setDeadline(i, now+def.Duration, def.Hitlag)
				in.expire(g, i)
				// Refresh the current grants without replaying callbacks.
				for _, x := range g.slots[i] {
					if !x.dead && x.def.Duration >= def.Duration {
						x.until = x.host.clock(x.def) + x.def.Duration
						x.host.attachBuff(x)
						x.host.notifyChange(x, "refresh")
					}
				}
			}
			g.icd, g.icdHitlag = now+def.ICD, def.Hitlag
			return
		}
		if !def.Rotate && def.Policy != 1 {
			return
		}
		slot = 0
		for i := 1; i < def.Max; i++ {
			if g.born[i] < g.born[slot] {
				slot = i
			}
		}
	}
	// Only a successful application spends the trigger interval.
	g.icd, g.icdHitlag = now+def.ICD, def.Hitlag
	in.deleteSlot(g, slot)
	g.serial++
	g.born[slot] = g.serial
	g.setDeadline(slot, -1, def.Hitlag)
	if def.Duration > 0 {
		g.setDeadline(slot, now+def.Duration, def.Hitlag)
		in.expire(g, slot)
	}
	// Rebound group callbacks may also arrive in the frozen v1 format.
	g.def.OnAdd, _ = importActions(g.def.OnAdd, true)
	in.runActions(g.def.OnAdd, nil, &layerRef{g, slot, g.generation[slot], fmt.Sprintf("%s-%d", id, slot)})
}

func (in *instance) expire(g *groupState, slot int) {
	version, deadline, local := g.generation[slot], g.until[slot], g.local(slot)
	in.c.Tasks.Add(func() {
		if g.generation[slot] != version || g.until[slot] != deadline || local != g.local(slot) {
			return
		}
		// A hit may have paused the owner since the expiry was queued.
		if in.stackTime(local) < deadline {
			in.expire(g, slot)
			return
		}
		in.deleteSlot(g, slot)
		g.until[slot] = 0
	}, deadline-in.stackTime(local))
}

func (in *instance) resetStacks(id string) {
	if in.tape() != nil {
		defer in.traceStack(id, "清空叠层", in.stackCount(id))
	}
	g := in.groups[id]
	if g == nil {
		return
	}
	for i := range g.until {
		in.deleteSlot(g, i)
		g.until[i] = 0
	}
}

// eval resolves an expression against the live run state.
func (in *instance) eval(e Expr) float64 {
	return in.evaluate(e, nil)
}
func (in *instance) evalValue(e Expr, x *buffInstance) float64 {
	read := func(child Expr) float64 { return in.evaluate(child, x) }
	switch {
	case e.Query == "layer":
		return float64(in.stackCount(e.Key))
	case e.Query != "" && e.Query != "frame" || len(e.Talent) > 0 || e.IfConsAtLeast != nil || e.IfActive != nil || e.IfOffField != nil:
		source := in
		if in.parent != nil {
			source = in.parent
		}
		return source.program().evalValue(e)
	case e.Source != nil:
		return in.port.read(e.Source)
	case len(e.Curve) >= 2 && e.Sample != nil:
		last := len(e.Curve) - 1
		p := read(*e.Sample)
		if !(p > 0) {
			return e.Curve[0]
		}
		if p >= 1 {
			return e.Curve[last]
		}
		scaled := p * float64(last)
		i := min(last-1, int(scaled))
		return e.Curve[i] + (scaled-float64(i))*(e.Curve[i+1]-e.Curve[i])
	case e.Local != "":
		if x == nil {
			panic("blueprint: closure input outside closure")
		}
		return in.local(x, e.Local)
	case e.ReadMod != nil:
		return in.readModifier(*e.ReadMod)
	case e.Lookup != nil:
		return in.readBuff(*e.Lookup)
	case e.Frame || e.Query == "frame":
		return float64(in.c.F)
	case e.Pending != "":
		for t := range in.pending[e.Pending] {
			if in.validTask(t) {
				return 1
			}
		}
		return 0
	case e.Pieces:
		return float64(in.setCount)
	case e.Mounted != "":
		if in.owner.StatModIsActive(in.key(e.Mounted, "")) {
			return 1
		}
		return 0
	case e.Op == "menu":
		return menuValue(e, read, bus(in.c))
	case e.Op != "":
		return apply(e, read)
	case e.Const != nil:
		return *e.Const
	case e.Refine != nil:
		return float64(in.refine)
	case e.RefinePlus != nil:
		return float64(in.refine) + *e.RefinePlus
	case e.Stack != "":
		if in.port != nil && in.port.ability != nil {
			return in.port.ability.number(e.Stack)
		}
		return float64(in.stackCount(e.Stack))
	case len(e.Add) > 0:
		sum := 0.0
		for _, sub := range e.Add {
			sum += read(sub)
		}
		return sum
	case len(e.Mul) > 0:
		product := 1.0
		for _, sub := range e.Mul {
			product *= read(sub)
		}
		return product
	case len(e.Min) > 0:
		value := read(e.Min[0])
		for _, sub := range e.Min[1:] {
			value = min(value, read(sub))
		}
		return value
	case len(e.Max) > 0:
		value := read(e.Max[0])
		for _, sub := range e.Max[1:] {
			value = max(value, read(sub))
		}
		return value
	}
	return 0
}

// deleteSlot removes the modifiers a stack slot added when it is replaced.
func (in *instance) deleteSlot(g *groupState, slot int) {
	g.generation[slot]++
	for _, x := range g.slots[slot] {
		x.host.dropBuff(x)
	}
	g.slots[slot] = nil
}
