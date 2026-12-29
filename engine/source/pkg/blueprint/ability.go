package blueprint

import (
	"fmt"
	"math"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

// chargeHost exposes only shared resource state and the character's hit effects.
// The graph still drives every timing, condition, gain and multiplier.
type chargeHost interface {
	BindCharge(func(int, bool) bool, func(), func(int) int)
	StartCharge()
	SetChargeMode(int)
	SetChargePower(int)
	ChargePower() int
	ArmChargeCap(int, func())
	FireChargeHit(float64, bool, bool)
	LabDecode() (float64, int, int, int, int)
}

// abilityOverride replaces one ability of a character while every other action
// keeps delegating to the native implementation. Character state is integer
// fixed-point (10x) so frame boundaries are stable.
type abilityOverride struct {
	strikeContext                          *strikeScope
	labTriggered                           bool
	effects                                *instance
	layer                                  *layerRef
	castCycles                             []*livingObject
	castShields                            []*shield.Tmpl
	actionDepth                            int
	immediateCycles                        []*livingObject
	contextObject, pendingRealm, iteration *livingObject
	traceStart                             int
	port                                   *endpoint
	actor                                  *customActor
	hook                                   *actorEvent
	invoked                                map[string]bool
	character.Character
	c       *core.Core
	owner   *character.CharWrapper
	spec    *CharacterSpec
	name    string
	ability string

	shared     map[string]*sharedCell
	vars       map[string]int
	maxVar     map[string]int
	src        int
	generation int // changes on a new cast only, not on animation cleanup
	host       chargeHost
	overdrive  bool
	frames     bool
	length     int
	first      int
	end        int
	active     bool
	tl         *timelineState
	finishing  bool
	impact     *impactState
	owned      []*ownerTask
	clock      *actionClock
	inputs     map[string]int
	bus        *resourceBus
	change     *resourceEvent
	consumed   map[string]bool
	waiting    map[string]*resourceRequest
	normal     normalRelay
}

// Per-cast timeline cursor. Pause keeps the cursor, resume continues without
// replaying events, and a jump is budgeted per frame to catch loops.
type timelineState struct {
	windows map[string]bool
	mode    *int
	src     int
	cursor  int

	lastTick                          int
	redirected                        bool
	trackID, eventID, groupID, nodeID string
	ended                             map[int]bool
	counts                            map[int]int
	paused                            bool
	inEvent                           bool
	stopped                           bool
}

func wrapCharacter(c *core.Core, w *character.CharWrapper) character.Character {
	spec := charSpecFor(w.Base.Key.String())
	if spec == nil || spec.Character == nil {
		return nil
	}
	o := &abilityOverride{
		Character: w.Character, c: c, owner: w, spec: spec.Character, ability: spec.Ability, name: spec.Name,
		vars: map[string]int{}, maxVar: map[string]int{},
	}
	o.impact = &impactState{applications: make(map[seriesKey]auraSeries)}
	o.reset()
	o.bus = &resourceBus{graphs: []*abilityOverride{o}}
	o.bindEndpoint()
	if h, ok := w.Character.(chargeHost); ok {
		o.host = h
		var transition func(int, bool) bool
		if o.spec.Enter != nil {
			transition = o.checkTransition
		}
		h.BindCharge(transition, o.onSkill, o.mode)
	}
	o.startGlobal()
	o.bindInterrupts()
	for _, r := range o.spec.Rules {
		if r.Event == "swap" {
			c.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
				if args[0].(int) == o.owner.Index() {
					o.lifecycle("swap")
				}
			}, fmt.Sprintf("blueprint-swap-%d", o.owner.Index()))
			break
		}
	}
	return o
}

func (o *abilityOverride) reset() {
	o.vars = map[string]int{"decode": 0, "fagio": 0, "shots": 0, "maxBeams": o.maxBeams()}
	o.maxVar = map[string]int{"decode": 1000, "fagio": 2, "shots": 64, "maxBeams": 64}
	for _, v := range o.spec.Variables {
		o.vars[v.ID] = v.Initial
		if !v.Shared && (v.Real || v.PerCast) {
			if o.shared == nil {
				o.shared = make(map[string]*sharedCell)
			}
			o.shared[v.ID] = &sharedCell{value: float64(v.Initial), real: v.Real, private: true}
		}
		if v.Max > 0 {
			o.maxVar[v.ID] = v.Max
		}
	}
}

func (o *abilityOverride) maxBeams() int {
	if o.owner.Base.Cons >= 1 && o.spec.MaxBeamsC1 > 0 {
		return o.spec.MaxBeamsC1
	}
	if o.spec.MaxBeams > 0 {
		return o.spec.MaxBeams
	}
	return 3
}

// LabDecode keeps the frame readout of the replaced ability working.
func (o *abilityOverride) LabDecode() (float64, int, int, int, int) {
	if o.host != nil {
		power, mode, stacks, left, _ := o.host.LabDecode()
		return power, o.mode(mode), stacks, left, o.vars["shots"]
	}
	return float64(o.vars["decode"]) / 10, o.readVar("fagio"), 0, 0, o.vars["shots"]
}

// Pick up changes made by non-overridden skills before the next graph action.
func (o *abilityOverride) syncPower() {
	if o.host == nil {
		return
	}
	o.vars["decode"] = o.host.ChargePower()
	_, mode, _, _, _ := o.host.LabDecode()
	o.overdrive = mode >= 2
}

func (o *abilityOverride) overdriveTick() int {
	if o.spec.OverdriveFirstTick > 0 {
		return o.spec.OverdriveFirstTick
	}
	return 21
}

func (o *abilityOverride) ChargeAttack(p map[string]int) (action.Info, error) {
	if o.ability != "charge" {
		return o.Character.ChargeAttack(p)
	}
	if o.spec.StateVersion == 1 {
		m := Move{Frames: maxActionFrames - 1}
		onRemove := o.beginMove(m, p)
		if clock := o.clock; clock != nil {
			act := action.Info{Frames: clock.frames, AnimationLength: clock.total, CanQueueAfter: clock.queue, State: action.ChargeAttackState, OnRemoved: onRemove}
			o.armBreak(&act)
			return act, nil
		}
		return action.Info{}, fmt.Errorf("动作轨道缺失")
	}
	windup := 0
	switch o.c.Player.CurrentState() {
	case action.Idle, action.JumpState, action.DashState, action.SwapState:
		windup = o.spec.Windup
	}
	beams, hasBeams := p["beams"]
	hold, hasFrames := p["frames"]
	if hasBeams && hasFrames {
		return action.Info{}, fmt.Errorf("beams and frames cannot be used together")
	}
	maxBeams := o.maxBeams()
	if !hasBeams {
		beams = maxBeams
	}
	if beams < 1 || beams > maxBeams {
		return action.Info{}, fmt.Errorf("beams must be between 1 and %d", maxBeams)
	}
	if hasFrames && (hold < 1 || hold > 10800) {
		return action.Info{}, fmt.Errorf("frames must be between 1 and 10800")
	}
	rate := o.spec.BeamRate
	if rate <= 0 {
		rate = 60
	}
	if !hasFrames {
		hold = beams * rate
	}
	o.syncPower()
	firstTick := o.spec.FirstTick
	if o.overdrive {
		firstTick = o.overdriveTick()
	}
	if o.host != nil {
		o.host.StartCharge()
	}
	o.src++
	o.generation++
	if o.tape() != nil {
		o.castInputs(p)
	}
	o.beginVariables()
	o.localWrite("maxBeams", maxBeams, o.spec.Addr, "施放开始")
	o.localWrite("shots", 0, o.spec.Addr, "施放开始")
	o.localWrite("casting", 1, o.spec.Addr, "施放开始")
	o.inputs = p
	o.consumed = nil
	o.waiting = nil
	o.frames = hasFrames
	o.length = hold
	first := windup + firstTick
	o.first = o.c.F + first
	o.end = o.first + hold
	src := o.src
	// Launched hits retain their cast identity, including during a recast.
	o.impact = &impactState{applications: o.impact.applications, cast: o.impact.cast}
	o.impact.begin()
	o.impact.labRequest = o.c.LabRequest
	o.scheduleCues()
	o.startTimeline(src)
	o.c.Tasks.Add(func() {
		if o.src != src {
			return
		}
		o.active = true
		o.syncPower()
		o.enterMode(o.overdrive, src, 0)
	}, first)
	o.c.Tasks.Add(func() { o.exit(src) }, first+hold+1)
	act := action.Info{
		Frames:          func(next action.Action) int { return first + o.length + 1 + abilityEndFrame(next) },
		AnimationLength: first + hold + 1 + abilityEndFrame(action.ActionCharge),
		CanQueueAfter:   first,
		State:           action.ChargeAttackState,
		OnRemoved: func(_ action.AnimationState) {
			// A removed animation must never shorten the next action.
			if o.src == src {
				o.finish(o.c.F <= o.end)
			}
		},
	}
	o.armBreak(&act)
	return act, nil
}

func (o *abilityOverride) enterMode(overdrive bool, src, delay int) {
	mode := 1
	if overdrive {
		mode = 2
	}
	o.set("fagio", mode)
	for _, rule := range o.spec.Rules {
		if rule.Event == "" && !rule.Global && rule.Overdrive == overdrive {
			if rule.After+delay == 0 {
				o.run(rule, src, 0)
			} else {
				o.schedule(rule, src, rule.After+delay, 0)
			}
		}
	}
}

func (o *abilityOverride) startGlobal() {
	for _, rule := range o.spec.Rules {
		if rule.Global {
			o.scheduleGlobal(rule, rule.After)
		}
	}
}

func (o *abilityOverride) scheduleGlobal(rule CharRule, delay int) {
	o.c.Tasks.Add(func() {
		o.syncPower()
		if (o.c.Player.Active() != o.owner.Index() || o.c.Player.CurrentState() != action.SkillState) && o.conds(rule.While) {
			o.fromRule(rule, o.src)
		}
		if rule.Every > 0 {
			o.scheduleGlobal(rule, rule.Every)
		}
	}, delay)
}

func (o *abilityOverride) schedule(rule CharRule, src, delay, index int) {
	o.c.Tasks.Add(func() { o.run(rule, src, index) }, delay)
}

func (o *abilityOverride) run(rule CharRule, src, index int) {
	if o.src != src || !o.active || o.c.F > o.end {
		return
	}
	if !o.conds(rule.While) {
		return
	}
	o.fromRule(rule, src)
	if o.src != src || !o.active {
		return
	}
	delay := rule.Every
	if n := len(rule.Intervals); n > 0 {
		delay = rule.Intervals[index%n]
	}
	if delay > 0 && o.c.F+delay <= o.end {
		o.schedule(rule, src, delay, index+1)
	}
}

func (o *abilityOverride) actions(actions []CharAction, src int) {
	if o.effects == nil && o.actionDepth == 0 {
		defer func() {
			if o.effects != nil {
				o.effects.created = nil
			}
		}()
	}
	if in := o.effects; in != nil {
		if in.detached {
			return
		}
		if o.actionDepth == 0 && in.actionDepth == 0 {
			previous := in.created
			in.created = nil
			defer func() { in.created = previous }()
		}
	}
	o.actionDepth++
	defer o.endBatch()
	for _, a := range actions {
		if src != o.src {
			return
		}
		if !o.conds(a.When) {
			if t := o.tape(); t != nil {
				t.Put(o.at(a.Addr, "skip", "执行条件不满足"))
			}
			continue
		}
		if len(a.Inputs) > 0 && !o.sampleAction(&a) {
			return
		}
		if a.Type == "effect" {
			if !o.applyEffect(a) {
				o.actions(a.Else, src)
				return
			}
			continue
		}
		if a.Type == "consume" {
			o.consume(a, src)
			continue
		}
		if a.Type == "wait" {
			o.delay(a, src)
			continue
		}
		if a.Type == "finishCap" && o.host != nil {
			o.host.ArmChargeCap(a.Delay, func() {
				// A custom low gain can reach the cap on the delayed tick
				// while the user is still holding the same charge.
				if o.src == src && o.active && o.frames && o.vars["fagio"] == 1 {
					o.syncPower()
					o.enterMode(true, src, o.overdriveTick())
				}
			})
			continue
		}
		if a.Type == "release" && o.frames && (o.tl == nil || !o.tl.inEvent) {
			continue
		}
		if a.Delay > 0 {
			a := a
			if x := o.contextObject; x != nil {
				x.after(a.Delay, func() { o.action(a, o.src) })
				continue
			}
			triggered := o.triggeredStrike()
			o.c.Tasks.Add(func() {
				if o.src == src {
					if triggered {
						defer o.enterStrikeCallback()()
					}
					o.action(a, src)
				}
			}, a.Delay)
			continue
		}
		o.action(a, src)
	}
}

func (o *abilityOverride) action(a CharAction, src int) {
	if t := o.tape(); t != nil {
		defer o.entered(a, "exec")()
	}
	switch a.Type {
	case "storePanel", "loadPanel", "registerConstruct", "relocateHost":
		o.linkObject(a, src)
	case "order", "vitality", "bodyAura":
		o.companionAction(a, src)
	case "repeat", "afterHit", "hitFlat", "hitRate", "hitIgnore", "hitStat", "hitTaken", "mitigate", "survive", "poise":
		o.transactionAction(a, src)
	case "requestSwap":
		o.requestSwap(a, src)
	case "grant", "purge", "move", "objects", "eachMember":
		o.fieldAction(a, src)
	case "spawn", "renew", "retime", "dismiss":
		o.objectAction(a, src)
	case "shared":
		o.port.run(a.Operation, func() { o.actions(a.Then, src) }, func() { o.actions(a.Else, src) })
	case "launch":
		o.launch(a)
	case "strikeWrite":
		o.writeStrike(a)
	case "command":
		o.command(a, src)
	case "transition":
		o.transition(a)
	case "captureStats":
		o.withSavedPanel(a, src)
	case "sequence":
		o.actions(a.Then, src)
	case "branch":
		pass := o.conds(a.Test)
		if t := o.tape(); t != nil {
			line := o.at(a.Addr, "branch", "条件分支")
			line.Value = traceBool(pass)
			line.Unit = "boolean"
			t.Put(line)
		}
		if pass {
			o.actions(a.Then, src)
		} else {
			o.actions(a.Else, src)
		}
	case "add":
		o.storeNumber(a.Var, o.eval(a.Amount), true)
	case "write":
		o.storeNumber(a.Var, o.eval(a.Amount), false)
	case "set":
		o.set(a.Var, a.Value)
	case "state":
		if a.Op != "span" && a.Op != "spanEnd" {
			o.set("fagio", a.State)
		}
	case "finishCap":
		o.set("decode", 1000)
	case "exit", "release":
		o.exit(src)
	case "submit":
		o.submit(a.Submit)
	case "window":
		o.impact.window(a.Op, o.c.F+a.Value)
	case "tryCancel":
		if o.c.F < o.impact.cancelUntil || o.timelineWindow("cancel") {
			o.exit(src)
		}
	case "hit":
		o.hit(a.Hit)
	case "timeline":
		if o.tl != nil && o.tl.inEvent {
			o.tl.nodeID = a.Node
		}
		o.timelineControl(a.Op, a.Value)
	case "log":
		if o.c.Log != nil {
			o.c.Log.NewEvent("blueprint ability "+o.name, glog.LogDebugEvent, o.owner.Index())
		}
	}
}

func (o *abilityOverride) set(name string, value int) {
	if c := o.shared[name]; c != nil {
		o.storeNumber(name, float64(value), false)
		return
	}
	max := o.maxVar[name]
	if max > 0 {
		value = min(value, max)
	}
	if value < 0 {
		value = 0
	}
	if name == "fagio" && o.host != nil {
		o.host.SetChargeMode(value)
	}
	old := o.readVar(name)
	if old != value && o.bus != nil {
		defer o.changed(name, float64(old), float64(value))
	}
	o.vars[name] = value
	o.recordWrite(name, old, value, origin{}, "")
	if name != "decode" {
		return
	}
	wasOverdrive := o.overdrive
	if o.host != nil {
		o.host.SetChargePower(value)
		o.syncPower()
	} else if o.spec.Enter != nil {
		if o.overdrive && o.checkTransition(value, false) {
			o.overdrive = false
		} else if !o.overdrive && o.checkTransition(value, true) {
			o.overdrive = true
		}
	} else if value >= 995 {
		o.overdrive = true
	} else if value <= 500 {
		o.overdrive = false
	}
	if wasOverdrive || !o.overdrive || !o.active {
		return
	}
	if o.frames {
		o.enterMode(true, o.src, o.overdriveTick())
		return
	}
	o.set("fagio", 2)
	src := o.src
	o.c.Tasks.Add(func() { o.exit(src) }, 1)
}

func (o *abilityOverride) lifecycle(name string) {
	o.syncPower()
	o.motionEvent(name)
	for _, rule := range o.spec.Rules {
		if rule.Event == name && o.conds(rule.While) {
			o.fromRule(rule, o.src)
		}
	}
}

func (o *abilityOverride) finish(cancel bool) {
	if o.finishing {
		return
	}
	o.finishing = true
	defer func() { o.finishing = false }()
	o.closeCycles()
	o.cancelWaiting()
	if o.clock != nil {
		o.clock.cleanup(cancel)
	}
	if cancel {
		if o.active && o.impact != nil && o.impact.labRequest != 0 {
			o.c.LabCancelled = append(o.c.LabCancelled, o.impact.labRequest)
		}
		if o.tl != nil && !o.tl.stopped {
			o.fireTimelineCancel(o.src)
		}
		o.lifecycle("cancel")
	} else {
		o.lifecycle("end")
	}
	if o.tl != nil {
		o.tl.stopped = true
	}
	o.active = false
	if o.impact != nil {
		o.impact.endBindings()
	}
	// Only shorten the shield instances granted by this cast. A newer
	// replacement from another cast or a persistent node keeps its own clock.
	for _, s := range o.castShields {
		s.Expires = min(s.Expires, o.c.F+1)
	}
	o.castShields = nil
	o.localWrite("casting", 0, o.spec.Addr, "施放结束")
	o.src++
	o.set("fagio", 0)
}

// Only an explicit event opts a charge into poise interruptions. Recast
// and character-clock jobs belong to this generation, while independent
// attacks, world objects and tasks retain their own lifetimes.
func (o *abilityOverride) armBreak(act *action.Info) {
	if o.c.Steering == nil {
		return
	}
	for _, r := range o.spec.Rules {
		if r.Event != "poiseBreak" {
			continue
		}
		src := o.src
		act.OnPoiseBreak = func() bool {
			if src != o.src || o.finishing || o.vars["casting"] == 0 {
				return false
			}
			o.generation++
			o.lifecycle("poiseBreak")
			if src == o.src {
				o.finish(true)
			}
			return true
		}
		return
	}
}

func (o *abilityOverride) exit(src int) {
	if src != o.src || o.finishing || o.vars["casting"] == 0 {
		return
	}
	if o.clock != nil {
		o.clock.stop(true)
		return
	}
	o.length = max(0, o.c.F-o.first-1)
	if o.spec.Motion != nil && o.spec.Motion.Channel {
		o.finish(false)
		tail := o.spec.Motion.Queue
		if n, ok := o.spec.Motion.Cancel["charge"]; ok {
			tail = n
		}
		o.c.Player.SetActionLength(max(1, o.c.F-o.c.Player.CurrentStateStart()+tail), 0)
		return
	}
	o.finish(o.c.F <= o.end)
	tail := 0
	if _, custom := o.Character.(*customActor); !custom && o.ability == "charge" {
		tail = abilityEndFrame(action.ActionCharge)
	}
	o.c.Player.SetActionLength(max(1, o.c.F-o.c.Player.CurrentStateStart()+tail), 0)
}

func (o *abilityOverride) startTimeline(src int) {
	if len(o.spec.Timeline) == 0 {
		return
	}
	o.tl = &timelineState{src: src, lastTick: -1, ended: map[int]bool{}, counts: map[int]int{}}
	if o.clock != nil {
		o.clock.tick()
		return
	}
	o.tickTimeline(src)
}

// Keep one clock per cast. A stopped timeline can be started again by a
// graph rule, while replacing the cast invalidates its clock completely.
func (o *abilityOverride) tickTimeline(src int) {
	tl := o.tl
	if tl == nil || tl.src != src || o.src != src {
		return
	}
	if !tl.stopped && !tl.paused && tl.lastTick != o.c.F {
		o.advanceTimeline(src)
	}
	if src == o.src {
		o.c.Tasks.Add(func() { o.tickTimeline(src) }, 1)
	}
}

func (o *abilityOverride) advanceTimeline(src int) {
	tl := o.tl
	tl.lastTick = o.c.F
	tl.inEvent = true
	defer func() { tl.inEvent = false }()
	for redirects := 0; ; redirects++ {
		if redirects > 16 {
			tl.stopped = true
			if o.c.Log != nil {
				o.c.Log.NewEvent(fmt.Sprintf("技能时间轴同帧跳转超过 16 次，已终止施放实例 %d 的时间轴（轨道 %s，事件 %s，节点组 %s，节点 %s）",
					src, tl.trackID, tl.eventID, tl.groupID, tl.nodeID), glog.LogDebugEvent, o.owner.Index())
			}
			return
		}
		tl.redirected = false
		tl.resolveMode(o.spec.Timeline)
		for i, e := range o.spec.Timeline {
			if e.Owner || e.World || e.Phase == "cancel" {
				continue
			}
			if e.Phase == "period" {
				if tl.ended[i] || !periodDue(tl.cursor, e) {
					continue
				}
				if (e.Count > 0 && tl.counts[i] >= e.Count) || (len(e.Until) > 0 && o.conds(e.Until)) {
					tl.ended[i] = true
					continue
				}
				tl.counts[i]++
			} else if e.Frame != tl.cursor {
				continue
			}
			tl.trackID, tl.eventID, tl.groupID = e.Track, e.ID, e.Group
			o.timelineEvent(e, src, tl.cursor)
			if o.src != src || tl.stopped {
				return
			}
			if tl.redirected {
				break
			}
		}
		if !tl.redirected {
			tl.cursor++
			return
		}
		if tl.paused {
			return
		}
	}
}

func (o *abilityOverride) timelineControl(op string, value int) {
	tl := o.tl
	if tl == nil || tl.src != o.src || o.finishing {
		return
	}
	switch op {
	case "pause":
		if o.clock == nil && !tl.paused && !tl.stopped && !tl.inEvent && tl.lastTick != o.c.F {
			o.advanceTimeline(o.src)
		}
		tl.paused = true
	case "resume":
		tl.paused = false
	case "stop":
		if o.clock != nil {
			o.clock.stop(true)
			return
		}
		tl.stopped = true
	case "start", "jump":
		if op == "start" {
			value = 0
			tl.paused = false
			tl.stopped = false
		}
		tl.cursor = max(0, value)
		tl.redirected = tl.inEvent
		clear(tl.ended)
		clear(tl.counts)
	}
}

func periodDue(cursor int, e TimelineEventSpec) bool {
	d := cursor - e.Frame
	if d < 0 || (e.Duration > 0 && d >= e.Duration) {
		return false
	}
	if len(e.Sequence) == 0 {
		return e.Interval > 0 && d%e.Interval == 0
	}
	cycle := 0
	for _, n := range e.Sequence {
		cycle += n
	}
	if cycle <= 0 {
		return false
	}
	d %= cycle
	for _, n := range e.Sequence {
		if d == 0 {
			return true
		}
		d -= n
		if d < 0 {
			return false
		}
	}
	return false
}
func (o *abilityOverride) fireTimelineCancel(src int) {
	for _, e := range o.spec.Timeline {
		if e.Phase == "cancel" {
			o.timelineEvent(e, src, o.tl.cursor)
		}
	}
}
func (o *abilityOverride) conds(conds []VarCond) bool {
	for _, c := range conds {
		if c.Predicate != nil && o.eval(*c.Predicate) == 0 {
			return false
		}
		value := o.number(c.Var)
		if c.AtLeast != nil && value < float64(*c.AtLeast) {
			return false
		}
		if c.Below != nil && value >= float64(*c.Below) {
			return false
		}
		if c.Eq != nil && value != float64(*c.Eq) {
			return false
		}
		if c.AtLeastVar != "" && value < o.number(c.AtLeastVar) {
			return false
		}
		if c.BelowVar != "" && value >= o.number(c.BelowVar) {
			return false
		}
	}
	return true
}

func (o *abilityOverride) evalValue(e Expr) float64 {
	switch {
	case e.ReadMod != nil || e.Lookup != nil || e.Pending != "" || e.Pieces || e.Mounted != "" || e.Refine != nil || e.RefinePlus != nil || e.Query == "layer" || len(e.Curve) > 0:
		return o.effectStore().evalValue(e, nil)
	case e.Query == "variable":
		return o.number(e.Key)
	case e.Source != nil:
		return o.port.read(e.Source)
	case strings.HasPrefix(e.Query, "attack."):
		return o.readStrike(e)
	case strings.HasPrefix(e.Query, "object."):
		if e.ObjectKind != "" && o.lookupObject(e.Key).kind() != e.ObjectKind {
			return 0
		}
		return o.objectValue(e.Key, e.Query[len("object."):])
	case e.Query == "actor":
		return o.actorValue(e.Key)
	case e.Query == "status":
		return float64(max(o.owner.StatusDuration(o.statusKey(e.Key)), 0))
	case e.Query == "hasStatus":
		if o.owner.StatusIsActive(o.statusKey(e.Key)) {
			return 1
		}
		return 0
	case e.Query == "param":
		v, ok := o.inputs[e.Key]
		// Script names can contain dashes while graph socket identifiers
		// use underscores. Prefer the exact name even when its value is zero.
		if !ok && strings.Contains(e.Key, "_") {
			v, ok = o.inputs[strings.ReplaceAll(e.Key, "_", "-")]
		}
		if ok {
			return float64(v)
		}
		if e.Const != nil {
			return *e.Const
		}
		return 0
	case e.Frame || e.Query == "frame":
		return float64(o.c.F)
	case e.Query == "before" || e.Query == "after" || e.Query == "difference":
		if o.change == nil {
			return 0
		}
		if e.Query == "before" {
			return float64(o.change.from)
		}
		if e.Query == "after" {
			return float64(o.change.to)
		}
		return float64(o.change.to - o.change.from)
	case e.Query == "elapsed" || e.Query == "local" || e.Query == "cursor" || e.Query == "input" || e.Query == "loop" || e.Query == "timeout" || e.Query == "inState":
		if o.clock == nil {
			return 0
		}
		return o.clock.query(e)
	case e.Query == "cons":
		return float64(o.owner.Base.Cons)
	case e.Query == "active":
		if o.c.Player.Active() == o.owner.Index() {
			return 1
		}
		return 0
	case e.Query == "held":
		if o.frames && o.vars["casting"] != 0 {
			return 1
		}
		return 0
	case e.Op == "menu":
		return menuValue(e, o.eval, bus(o.c))
	case e.Op != "":
		return apply(e, o.eval)
	case e.Const != nil:
		return *e.Const
	case e.IfActive != nil || e.IfOffField != nil:
		if o.c.Player.Active() == o.owner.Index() {
			if e.IfActive != nil {
				return o.eval(*e.IfActive)
			}
			return 0
		}
		if e.IfOffField != nil {
			return o.eval(*e.IfOffField)
		}
		return 0
	case e.IfConsAtLeast != nil:
		if o.owner.Base.Cons >= *e.IfConsAtLeast {
			if e.Then != nil {
				return o.eval(*e.Then)
			}
			return 0
		}
		if e.Else != nil {
			return o.eval(*e.Else)
		}
		return 0
	case len(e.Talent) > 0:
		// Default to the bound action. A connected input is the displayed
		// one-based rank, including any bonuses already in the source.
		index := o.talentIndex(o.ability)
		if e.Sample != nil {
			rank := o.eval(*e.Sample)
			if rank < 1 || rank > 64 || math.Trunc(rank) != rank {
				bus(o.c).fail("节点 %s 的天赋等级须为 1 至 64 的整数，收到 %v", e.Addr.Path, rank)
				return 0
			}
			index = int(rank) - 1
		}
		return e.Talent[max(0, min(index, len(e.Talent)-1))]
	case e.Stack != "":
		if o.gearMount() != nil {
			return float64(o.effects.stackCount(e.Stack))
		}
		return o.number(e.Stack)
	case len(e.Add) > 0:
		sum := 0.0
		for _, sub := range e.Add {
			sum += o.eval(sub)
		}
		return sum
	case len(e.Mul) > 0:
		product := 1.0
		for _, sub := range e.Mul {
			product *= o.eval(sub)
		}
		return product
	case len(e.Min) > 0:
		value := o.eval(e.Min[0])
		for _, sub := range e.Min[1:] {
			value = min(value, o.eval(sub))
		}
		return value
	case len(e.Max) > 0:
		value := o.eval(e.Max[0])
		for _, sub := range e.Max[1:] {
			value = max(value, o.eval(sub))
		}
		return value
	}
	return 0
}

func (o *abilityOverride) hit(h *HitSpec) {
	if h == nil {
		return
	}
	if o.host != nil && h.Tag == "charge" && h.Element == "cryo" {
		o.host.FireChargeHit(o.eval(h.Mult), h.Beam, o.readVar("fagio") == 2)
		return
	}
	ai := info.AttackInfo{
		ActorIndex: o.owner.Index(),
		Abil:       o.name,
		AttackTag:  abilityTag(h.Tag),
		Element:    abilityElement(h.Element),
		Mult:       o.eval(h.Mult),
		PoiseDMG:   h.Poise,
		Durability: 25,
	}
	if h.Beam {
		ai.AdditionalTags = []attacks.AttackTag{attacks.AttackTagSandroneBeam}
	}
	boxW := h.BoxW
	if boxW <= 0 {
		boxW = 3
	}
	boxL := h.BoxL
	if boxL <= 0 {
		boxL = 15
	}
	ap := combat.NewBoxHitOnTarget(o.c.Combat.Player(), info.Point{Y: h.OffsetY}, boxW, boxL)
	o.c.QueueAttack(ai, ap, 0, 0)
}

func abilityTag(name string) attacks.AttackTag {
	switch name {
	case "lunarbloom", "directlunarcharged", "directlunarcrystallize", "hold":
		return tagFor(name)
	case "weapon":
		return attacks.AttackTagWeaponSkill
	case "untyped":
		return attacks.AttackTagNone
	case "nonStat":
		return attacks.AttackTagNoneStat
	case "plunge":
		return attacks.AttackTagPlunge
	case "normal":
		return attacks.AttackTagNormal
	case "charge", "":
		return attacks.AttackTagExtra
	case "skill":
		return attacks.AttackTagElementalArt
	case "burst":
		return attacks.AttackTagElementalBurst
	}
	return attacks.AttackTagExtra
}

func abilityElement(name string) attributes.Element {
	switch name {
	case "cryo":
		return attributes.Cryo
	case "pyro":
		return attributes.Pyro
	case "hydro":
		return attributes.Hydro
	case "electro":
		return attributes.Electro
	case "anemo":
		return attributes.Anemo
	case "geo":
		return attributes.Geo
	case "dendro":
		return attributes.Dendro
	case "physical", "":
		return attributes.Physical
	}
	return attributes.Physical
}

func abilityEndFrame(next action.Action) int {
	switch next {
	case action.ActionAttack:
		return 2
	case action.ActionCharge:
		return 28
	case action.ActionSkill, action.ActionBurst, action.ActionDash, action.ActionJump:
		return 0
	case action.ActionWalk:
		return 16
	case action.ActionSwap:
		return 1
	}
	return 20
}
