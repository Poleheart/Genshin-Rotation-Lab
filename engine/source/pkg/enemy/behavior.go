// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

type evadeWindow struct {
	actor, from, until int
	reason             string
}

type behaviorParty struct {
	wounds      [4]*huntWound
	charged     [4]*chargedContact
	nextPulse   [4]int
	settings    *BehaviorOptions
	dash, burst evadeWindow
	fields      []*behaviorFieldState
	serial      int
	nextDuck    int
}

func (p *behaviorParty) avoid(who, f int) string {
	for _, x := range []evadeWindow{p.dash, p.burst} {
		if x.actor == who && x.from <= f && f < x.until {
			return x.reason
		}
	}
	return ""
}

// state is per instance. A respawn inherits only definitions and the party
// clock, not an old projectile, the previous lock or the old cooldowns.
type behaviorState struct {
	commands                 *commandBoard
	guard                    *guardState
	tracking                 *targetTrack
	orders                   *[2]targetOrder
	probe                    *choiceProbe
	memory                   *actionMemory
	strategy                 *selectionState
	focus                    behaviorFocus
	hatReady                 int
	volleyAt                 int
	previous                 castOutcome
	blocked                  rejected
	lastBlockedMask          rejected
	lastApproach             *BehaviorMove
	blockedText              string
	nextAura                 map[contactKey]int
	lastElement              info.HostileElement
	counters                 *behaviorCounters
	party                    *behaviorParty
	profile                  *BehaviorProfile
	slot                     int
	ready                    bool
	fallen                   bool
	staggerEnd               int
	staggerReason            string
	home, dir                info.Point
	born, last, wait, cursor int
	cool                     []int
	current, callback        *behaviorCast
	intent                   spatial.Intent
	volume                   *spatial.Shape
	lastResult               string
	lastLost, lastBlocked    float64
}

type behaviorCast struct {
	rawAim             info.Point
	aimSlot            int
	newAim             bool
	focus              behaviorFocus
	result             castOutcome
	why                string
	m                  *BehaviorMove
	start, stage, part int
	stop               int  // exclusive end of a charge stopped by contact
	halted             bool // suppress later contacts while completing the locked motion
	contacts, lastHit  int  // hit sequence on this cast, independent of the scheduled part
	aim, dir, origin   info.Point
	resolved, locked   bool
	detached           bool
	scale              float64
}

func (b *behaviorState) fresh() *behaviorState {
	a := b.counters
	if a == nil {
		a = &behaviorCounters{frame: -1}
	}
	state := &behaviorState{counters: a, profile: b.profile, party: b.party, slot: b.slot, last: -1, volleyAt: -1, cool: make([]int, len(b.profile.Moves))}
	state.initMemory()
	state.initStrategy(b)
	state.initPoise()
	state.initTargeting()
	state.initCommands()
	return state
}

// Only explicitly assigned members participate. A newly spawned decoy,
// mechanism or reinforcement must never borrow its owner's AI by accident.
func bindBehavior(c *core.Core, settings *BehaviorOptions) error {
	if settings == nil {
		return nil
	}
	party := &behaviorParty{settings: settings}
	used := 0
	for i, t := range c.Combat.Enemies() {
		e, ok := t.(*Enemy)
		if !ok || e.phase != nil && e.phase.owner != nil {
			continue
		}
		var selected *BehaviorProfile
		for j := range settings.Profiles {
			p := &settings.Profiles[j]
			if p.Slot == i+1 {
				selected = p
				break
			}
			if p.Slot == 0 && !duckling(e, i) && (e.phase == nil || e.phase.body == nil || i == 0) {
				selected = p
			}
		}
		if selected == nil {
			continue
		}
		if settings.Mode == "auto" && selected.TauntRange > 0 {
			c.Combat.Lures.Enabled = true
		}
		e.behavior = (&behaviorState{party: party, profile: selected, slot: i}).fresh()
		used++
	}
	if used == 0 {
		return fmt.Errorf("敌人行为未匹配到任何首领或遭遇成员，请检查成员槽")
	}
	c.Events.Subscribe(event.OnActionExec, func(args ...any) {
		who, a := args[0].(int), args[1].(action.Action)
		switch a {
		case action.ActionDash:
			from := c.F + settings.DashStart
			party.dash = evadeWindow{who, from, from + settings.DashFrames, "闪避"}
		case action.ActionBurst:
			n := settings.BurstFrames
			if n < 0 {
				n = min(600, c.Player.RecoveryFrames(action.ActionSwap))
			}
			party.burst = evadeWindow{who, c.F, c.F + n, "元素爆发无敌"}
		case action.ActionSwap:
			party.dash, party.burst = evadeWindow{}, evadeWindow{}
		}
	}, "enemy-behavior-evasion")
	// Preserve legacy and contact-only simulations. Declaring a fall event in a
	// graph is still sufficient to opt in even outside hostile rehearsals.
	if settings.Damage > 0 {
		c.Player.CombatDefeat = true
	}
	party.bindFields(c)
	party.bindCharged(c)
	party.bindWounds(c)
	c.Events.Subscribe(event.OnInitialize, func(...any) {
		for _, t := range c.Combat.Enemies() {
			if e, ok := t.(*Enemy); ok && e.behavior != nil && e.IsAlive() {
				e.behavior.tick(e)
			}
		}
	}, "enemy-behavior-entry")
	return nil
}

func (e *Enemy) EnemyIntent() (*spatial.Intent, *spatial.Shape) {
	b := e.behavior
	if b == nil || !b.ready || b.intent.State == "" {
		return nil, nil
	}
	v := b.intent
	return &v, b.volume
}

func (b *behaviorState) idle(reason string) {
	b.intent = spatial.Intent{State: reason, Focus: b.focus.name}
	b.volume = nil
}

func (b *behaviorState) cancel(e *Enemy, reason string) {
	b.probe = nil
	if b.commands != nil {
		b.commands.reset(e.behaviorStage(), e.Core.F+1)
	}
	if b.tracking != nil {
		b.tracking.seen = false
		b.tracking.reason = ""
	}
	if b.orders != nil {
		b.orders[0].frame, b.orders[1].frame = -1, -1
	}
	if b.memory != nil {
		b.memory.target.valid = false
	}
	if x := b.current; x != nil {
		b.current = nil
		if !x.resolved || !x.halted && x.part < x.m.Hits && !x.skipFollowUp() {
			b.note(e, x, "中断", reason, nil)
		} else {
			b.note(e, x, "收招完成", reason, nil)
		}
	}
	b.idle(reason)
}

// Encounter clocks run before behavior.tick. A move whose recovery ends on
// this frame is ready to hand off, even if the next move has no downtime.
func (b *behaviorState) canStart(e *Enemy) bool {
	return b != nil && b.ready && e.Core.GraphErr == nil && b.disabled(e) == "" &&
		(b.current == nil || e.Core.F >= b.current.endFrame()) &&
		(b.party.settings.Mode != "auto" || e.Core.F >= b.wait)
}

// Block new actions on [now, now+duration). Cancel immediately so an
// already locked attack cannot resolve later this frame. Overlapping
// shorter effects must not shorten the original lockout.
func (b *behaviorState) stagger(e *Enemy, duration int, reason string) {
	b.forceStagger(e, duration, reason, reason)
}

// Keep the original collision receipt distinct from its idle caption.
// Several controls on one frame must not shorten the longest one.
func (b *behaviorState) forceStagger(e *Enemy, duration int, reason, receipt string) {
	if b == nil || duration <= 0 {
		return
	}
	if end := e.Core.F + duration; end > b.staggerEnd {
		if reason == "" {
			reason = "硬直"
		}
		b.staggerEnd, b.staggerReason = end, reason
	} else {
		receipt = b.staggerReason
	}
	if receipt == "" {
		receipt = b.staggerReason
	}
	b.cancel(e, receipt)
}

func (b *behaviorState) disabled(e *Enemy) string {
	if !e.IsAlive() || e.lab != nil && e.lab.dead || e.phase != nil && e.phase.retired {
		return "已击破"
	}
	if duckling(e, b.slot) && !e.lab.active {
		return "等待召唤"
	}
	if e.Core.F < b.staggerEnd {
		return b.staggerReason
	}
	if g := b.guard; g != nil && e.Core.F < g.brokenUntil && g.stage == e.behaviorStage() {
		return "破韧硬直"
	}
	if e.Petrified() {
		return "石化"
	}
	if e.GetAuraDurability(info.ReactionModKeyFrozen) > info.ZeroDur {
		return "冻结"
	}
	if e.lab != nil && b.profile.StopOnBreak && e.lab.weakEnd > e.Core.F {
		return "瘫痪"
	}
	if e.phase != nil && b.profile.RestStage > 0 && e.phase.stage == b.profile.RestStage {
		return "停止行动"
	}
	if e.Core.Player.Active() < 0 || e.Core.Player.Fallen(e.Core.Player.Active()) {
		return "无目标"
	}
	return ""
}

// Recheck after a contact. The same frame may still have pending tasks,
// including death, a broken shield and other hits on the same target.
func (b *behaviorState) check(e *Enemy) bool {
	if b.current == nil {
		return false
	}
	if reason := b.disabled(e); reason != "" {
		b.cancel(e, reason)
		return false
	}
	x := b.current
	if e.phase != nil && x.stage != e.phase.stage || !b.gate(e, x.m) {
		b.cancel(e, "阶段切换")
		return false
	}
	return true
}

func (b *behaviorState) tick(e *Enemy) {
	c := e.Core
	f := c.F
	if f < 0 || f == b.last || c.GraphErr != nil {
		return
	}
	// Dormant slots exist before the summon and still receive combat ticks.
	// Use the actual arrival frame and position for delay, fixed casts and home.
	if !b.ready && duckling(e, b.slot) && (!e.IsAlive() || e.lab.dead || !e.lab.active) {
		return
	}
	b.last = f
	if !b.ready {
		b.ready = true
		b.home = e.Pos()
		b.born = f
		b.dir = info.CalcDirection(b.home, c.Combat.Player().Pos())
		b.wait = f + b.profile.Delay
	}
	b.memory.enterStage(e, f)
	b.alignCommands(e)
	if b.guard != nil {
		b.updatePoise(e)
	}
	if reason := b.disabled(e); reason != "" {
		// While controlled, forget expired lures without acquiring a new
		// one. A locked cast has its own immutable target for the log.
		if b.focus.name != "" {
			if reason == "无目标" || reason == "已击破" || reason == "等待召唤" {
				b.focus = behaviorFocus{}
			} else {
				b.selectFocus(e, false)
			}
		}
		b.cancel(e, reason)
		return
	}
	commanded := b.selectFocus(e, true)
	b.observeTarget(e, commanded)
	b.trackMemory(e)
	auto := b.party.settings.Mode == "auto"
	if b.current != nil {
		x := b.current
		if e.phase != nil && x.stage != e.phase.stage || !b.gate(e, x.m) {
			b.cancel(e, "阶段切换")
			return
		}
		if f < x.endFrame() {
			b.advance(e, x)
			if b.tracking != nil && b.tracking.changed && b.current == x && c.GraphErr == nil {
				target := b.focus.point(c.Combat.Player().Pos())
				b.observeChoices(e, e.Pos().Distance(target), b.home.Distance(target))
				b.recordChoice(e, "目标变化", x.m)
			}
			return
		}
		b.current = nil
		why := ""
		if x.skipFollowUp() {
			why = "首段未命中，取消后续追击"
		}
		b.note(e, x, "收招完成", why, nil)
		if !e.IsAlive() || c.GraphErr != nil {
			return
		}
		// A moveEnd graph can immediately put the actor in a rest stage.
		if auto {
			b.alignCommands(e)
			if b.memory.enterStage(e, f) {
				b.trackMemory(e)
			}
			if reason := b.disabled(e); reason != "" {
				b.idle(reason)
				return
			}
		}
	}
	p := b.profile
	target := b.focus.point(c.Combat.Player().Pos())
	dist := e.Pos().Distance(target)
	homeDist := b.home.Distance(target)
	if auto {
		b.observeChoices(e, dist, homeDist)
	}
	if auto && !b.canPursue(e, dist, homeDist) {
		if e.Pos().Distance(b.home) > walkTolerance && p.Speed > 0 {
			b.face(e, b.home)
			b.idle("返回出生点")
		} else {
			b.idle("警戒")
		}
		b.intent.Reason = "目标超出警戒或活动范围"
		b.recordChoice(e, b.intent.State, nil)
		b.step(e, b.home, p.Speed/60)
		return
	}
	if f < b.wait && auto {
		b.idle("准备")
		b.intent.Reason = "等待登场准备结束"
		b.recordChoice(e, b.intent.State, nil)
		return
	}
	if b.tracking != nil && !b.tracking.confirmed(f) {
		b.face(e, target)
		b.idle("重新索敌")
		b.intent.X, b.intent.Y = target.X, target.Y
		b.intent.Reason = "等待重新确认目标"
		b.recordChoice(e, b.intent.State, nil)
		return
	}
	j, approach := b.choose(e, dist, homeDist, auto)
	if c.GraphErr != nil {
		return
	}
	if j >= 0 {
		m := &p.Moves[j]
		if m.Home && auto && p.Speed > 0 && e.Pos().Distance(b.home) > walkTolerance {
			b.face(e, b.home)
			b.idle("回到场中")
			b.intent.Reason = "招式需要先回出生点"
			b.recordChoice(e, b.intent.State, m)
			b.step(e, b.home, p.Speed/60)
			return
		}
		if auto && b.needTurn(e.Pos(), target, m) {
			b.face(e, target)
			b.idle("转身")
			b.intent.X, b.intent.Y = target.X, target.Y
			b.intent.Reason = "当前朝向无法在锁定前对准目标，先转身再选招"
			b.recordChoice(e, b.intent.State, m)
			return
		}
		x := &behaviorCast{m: m, start: f, part: 1, origin: e.Pos(), aim: target, focus: b.focus}
		if b.tracking != nil {
			x.rawAim, x.aimSlot = target, b.tracking.actor+1
		}
		if e.phase != nil {
			x.stage = e.phase.stage
		}
		b.recordChoice(e, "起手", m)
		if auto && m.Command != nil {
			sent, _ := b.response(e, m.Command)
			b.commands.used[m.Command.Move] = sent + 1
		}
		if b.strategy != nil {
			b.strategy.serial++
		}
		b.current = x
		b.cool[j] = f + m.Cooldown
		b.cursor = (j + 1) % len(p.Moves)
		if c.Flags.LogDebug || c.Combat.Scene != nil {
			x.why = b.decision(m, auto, dist)
		}
		b.beginHunt(e, x)
		b.note(e, x, "起手", x.why, nil)
		if b.current != x || c.GraphErr != nil || !b.check(e) {
			return
		}
		if b.commands != nil {
			b.publishCommand(m, f)
		}
		b.advance(e, x)
		return
	}
	b.face(e, target)
	if !auto {
		b.idle("等待固定行动")
		b.explainWait(e, nil)
		return
	}
	b.reposition(e, target, dist, homeDist, approach)
}

func (b *behaviorState) explainWait(e *Enemy, approach *BehaviorMove) {
	if !e.Core.Flags.LogDebug && e.Core.Combat.Scene == nil {
		return
	}
	if b.blockedText == "" || b.lastBlockedMask != b.blocked || b.lastApproach != approach {
		b.blockedText = b.blocked.text()
		if approach != nil {
			b.blockedText += " · 进入「" + approach.Name + "」起手距离"
		}
		b.lastBlockedMask, b.lastApproach = b.blocked, approach
	}
	b.intent.Reason = b.blockedText
}

// Cursor rotation is the default. Explicit strategy profiles collect the
// entire ready tier before picking. Neither path consumes the combat RNG.
func (b *behaviorState) choose(e *Enemy, dist, homeDist float64, auto bool) (int, *BehaviorMove) {
	f := e.Core.F
	best := -1
	var ready uint32
	var approach *BehaviorMove
	b.blocked = 0
	if b.probe != nil {
		b.probe.considered = true
	}
	moves := b.profile.Moves
	for k := range moves {
		j := k
		if auto {
			j = b.candidateIndex(k)
		}
		m := &moves[j]
		outOfRange := false
		if !auto {
			delta := f - b.born - m.First
			if delta < 0 || delta > 0 && (m.Every == 0 || delta%m.Every != 0) {
				b.reject(j, offSchedule)
				continue
			}
		} else {
			if duckling(e, b.slot) && duckShot(m) && b.volleyAt != f {
				b.reject(j, awaitingVolley)
				continue
			}
			if m.Command != nil {
				if _, reason := b.response(e, m.Command); reason != 0 {
					b.reject(j, reason)
					continue
				}
			}
			if !b.previous.permits(m, f) {
				if s := b.previous; s.move != nil && s.move.Node == m.After && m.FollowWindow > 0 && f-s.end >= m.FollowWindow {
					b.reject(j, expired)
				} else {
					b.reject(j, wrongPredecessor)
				}
				continue
			}
			if f < b.cool[j] {
				b.reject(j, onCooldown)
				continue
			}
			if s := m.Strategy; s != nil && s.AvoidRepeat && b.memory.run == m {
				b.reject(j, repeatedChoice)
				continue
			}
			if reason := b.memory.test(m, f, nil); reason != 0 {
				b.reject(j, reason)
				continue
			}
			// Home casts must launch from the spawn. Using the
			// moving actor's range here makes it chase and return forever
			// when the target is just beyond reach of its spawn.
			d := dist
			if m.Home {
				if b.profile.Speed == 0 && e.Pos().Distance(b.home) > walkTolerance {
					b.reject(j, needsHome)
					continue
				}
				d = homeDist
			}
			if d < m.Min-walkTolerance || d > min(m.Max, b.profile.Sight)+walkTolerance {
				if d < m.Min {
					b.reject(j, tooNear)
				} else {
					b.reject(j, tooFar)
				}
				if best >= 0 || m.Home || b.profile.Speed == 0 || !b.profile.canReach(m, homeDist) || !policyAbove(m, approach) {
					continue
				}
				outOfRange = true
			}
		}
		if best >= 0 && !outranks(m, &moves[best], auto) {
			if b.probe != nil {
				b.probe.current.skipped |= 1 << j
			}
			continue
		}
		if !b.gate(e, m) {
			b.reject(j, phaseRejected)
			continue
		}
		if m.HPBelow > 0 && (e.MaxHP() <= 0 || e.HP()*100 >= e.MaxHP()*m.HPBelow) {
			b.reject(j, hpRejected)
			continue
		}
		var filter *PhaseValue
		if b.strategy != nil && m.Strategy != nil {
			filter = m.Strategy.Filter
		}
		if m.When != nil || filter != nil {
			s := e.phase
			if s == nil {
				s = &phaseState{boss: e, index: b.slot, stage: 1, hp: e.HP(), maxHP: e.MaxHP()}
				if a := e.lab; a != nil {
					s.stage = a.stage + 1
					if a.active {
						if a.Rule == "anchor" {
							// Courage and expiry can change without restarting
							// this stage or altering its actual barrier.
							if a.Mode != "W9" {
								s.shield = max(0., a.wave.shield)
							}
							s.entered = a.wave.entered
						} else {
							s.shield = max(0., a.g)
							s.entered = a.expire - a.Period
						}
					}
				}
			}
			if s.body != nil {
				// The shared scene owns stage time and counters. Conditions on
				// this member still read its own distance, health and age.
				local := *s
				local.boss = e
				local.entered = s.body.scene.entered
				local.counters = s.body.scene.counters
				s = &local
			}
			if m.When != nil {
				v := s.eval(m.When, phaseHit{before: e.HP()}, f)
				if !phaseBound(v, -phaseLimit, phaseLimit) {
					e.Core.GraphErr = fmt.Errorf("敌人招式 %s 的选招条件不是有限值", m.Node)
					return -1, nil
				}
				if v == 0 {
					b.reject(j, predicateRejected)
					continue
				}
			}
			if filter != nil {
				h := b.history(m, f)
				v := s.eval(filter, phaseHit{before: e.HP(), history: &h}, f)
				if !phaseBound(v, -phaseLimit, phaseLimit) {
					e.Core.GraphErr = fmt.Errorf("敌人招式 %s 的策略条件不是有限值", m.Node)
					return -1, nil
				}
				if v == 0 {
					b.reject(j, strategyRejected)
					continue
				}
			}
		}
		if outOfRange {
			approach = m
		} else if b.strategy != nil {
			ready |= 1 << j
		} else {
			best = j
		}
	}
	if b.strategy != nil {
		best = b.pick(e, ready)
	}
	return best, approach
}

// A usable attack always beats walking. Within each group prefer a matching
// follow-up to an equally ranked starter, then keep the stable cursor order.
func outranks(m, prior *BehaviorMove, auto bool) bool {
	return prior == nil || m.Priority > prior.Priority ||
		auto && m.Priority == prior.Priority && m.After != "" && prior.After == ""
}

func (e *Enemy) behaviorStage() int {
	if e.lab != nil {
		return e.lab.stage + 1
	}
	if e.phase != nil {
		return e.phase.stage
	}
	return 1
}

func (b *behaviorState) gate(e *Enemy, m *BehaviorMove) bool {
	active, weak, shield := false, false, false
	stage := e.behaviorStage()
	if x := e.lab; x != nil {
		active, weak = x.active, x.weakEnd > e.Core.F
		shield = x.active && x.g > 0 && (x.Rule != "turtle" || x.stage > 0)
		if x.Rule == "anchor" {
			// The open-world variant gains resistance without a barrier.
			shield = x.active && x.Mode != "W9"
		}
	} else if s := e.phase; s != nil {
		shield = s.shield > 0
		active = shield || stage > 1
		weak = b.profile.RestStage > 0 && stage == b.profile.RestStage
	}
	if m.Ram && e.phase != nil && e.phase.body != nil {
		l, _ := e.phase.body.ramLink(nil)
		if l == nil {
			return false
		}
	}
	if m.Stage != 0 && m.Stage != stage {
		return false
	}
	switch m.Gate {
	case "shield":
		return shield
	case "clear":
		return !shield
	case "mechanism":
		return active
	case "normal":
		return !active
	case "weak":
		return weak
	}
	return true
}

// The only prediction is how far this move can turn before it locks,
// assuming the current target stays put. Once started, never postpone it.
// A facing sample is available on both the start and the lock frame.
func (b *behaviorState) needTurn(pos, target info.Point, m *BehaviorMove) bool {
	if pos == target {
		return false
	}
	switch m.Shape {
	case "fan":
		if m.Angle >= 360 {
			return false
		}
	case "box", "shot", "charge", "sweep":
	default:
		return false
	}
	arc := float64(m.Lock+1) * b.profile.Turn * math.Pi / (60 * 180)
	if arc >= math.Pi {
		return false
	}
	want := info.CalcDirection(pos, target)
	return math.Abs(math.Atan2(b.dir.Cross(want), b.dir.Dot(want))) > arc+1e-10
}

func (b *behaviorState) face(e *Enemy, target info.Point) {
	if e.Pos() == target {
		return
	}
	want := info.CalcDirection(e.Pos(), target)
	limit := b.profile.Turn * math.Pi / (60 * 180)
	signed := math.Atan2(b.dir.Cross(want), b.dir.Dot(want))
	if math.Abs(signed) <= limit {
		b.dir = want
		return
	}
	a := math.Copysign(limit, signed)
	b.dir = b.dir.Scale(math.Cos(a)).Add(b.dir.Perp().Scale(math.Sin(a))).Normalize()
}

func (b *behaviorState) step(e *Enemy, end info.Point, d float64) {
	pos := e.Pos()
	if d <= 0 || pos == end {
		return
	}
	if pos.Distance(end) > d {
		end = pos.Add(info.CalcDirection(pos, end).Scale(d))
	}
	if r := b.profile.Leash; r > 0 && end.Distance(b.home) > r {
		// Forced displacement can put a walker outside the leash. Returning
		// to the boundary is still subject to its per-frame speed.
		end = b.home.Add(info.CalcDirection(b.home, end).Scale(r))
		if b.party.settings.Mode == "auto" && pos.Distance(end) > d {
			end = pos.Add(info.CalcDirection(pos, end).Scale(d))
		}
	}
	threshold := 1e-7
	if b.party.settings.Mode == "auto" {
		threshold = walkTolerance
	}
	if pos.Distance(end) > threshold && e.Core.Combat.Enemy(b.slot) == e {
		e.Core.Combat.SetEnemyPos(b.slot, end)
	}
}
