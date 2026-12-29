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
	focus                    behaviorFocus
	hatReady                 int
	previous                 castOutcome
	blocked                  rejected
	lastBlockedMask          rejected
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
	focus              behaviorFocus
	result             castOutcome
	why                string
	m                  *BehaviorMove
	start, stage, part int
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
	return &behaviorState{counters: a, profile: b.profile, party: b.party, slot: b.slot, last: -1, cool: make([]int, len(b.profile.Moves))}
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
			if p.Slot == 0 && (e.phase == nil || e.phase.body == nil || i == 0) {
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
	if x := b.current; x != nil {
		b.current = nil
		if !x.resolved || x.part < x.m.Hits {
			b.note(e, x, "中断", reason, nil)
		} else {
			b.note(e, x, "收招完成", reason, nil)
		}
	}
	b.idle(reason)
}

func (b *behaviorState) disabled(e *Enemy) string {
	if !e.IsAlive() || e.lab != nil && e.lab.dead || e.phase != nil && e.phase.retired {
		return "已击破"
	}
	if e.Core.F < b.staggerEnd {
		return b.staggerReason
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
	b.last = f
	if !b.ready {
		b.ready = true
		b.home = e.Pos()
		b.born = f
		b.dir = info.CalcDirection(b.home, c.Combat.Player().Pos())
		b.wait = f + b.profile.Delay
	}
	if reason := b.disabled(e); reason != "" {
		b.cancel(e, reason)
		return
	}
	b.selectFocus(e)
	if b.current != nil {
		x := b.current
		if e.phase != nil && x.stage != e.phase.stage || !b.gate(e, x.m) {
			b.cancel(e, "阶段切换")
			return
		}
		if f < x.endFrame() {
			b.advance(e, x)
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
	}
	p := b.profile
	target := b.focus.point(c.Combat.Player().Pos())
	dist := e.Pos().Distance(target)
	auto := b.party.settings.Mode == "auto"
	if auto && (dist > p.Sight || p.Leash > 0 && b.home.Distance(target) > p.Leash+p.Far) {
		if e.Pos().Distance(b.home) > .001 && p.Speed > 0 {
			b.face(e, b.home)
			b.step(e, b.home, p.Speed/60)
			b.idle("返回出生点")
		} else {
			b.idle("警戒")
		}
		b.intent.Reason = "目标超出警戒或活动范围"
		return
	}
	if f < b.wait && auto {
		b.idle("准备")
		b.intent.Reason = "等待登场准备结束"
		return
	}
	j := b.choose(e, dist, auto)
	if j >= 0 {
		m := &p.Moves[j]
		if m.Home && auto && p.Speed > 0 && e.Pos().Distance(b.home) > .001 {
			b.face(e, b.home)
			b.step(e, b.home, p.Speed/60)
			b.idle("回到场中")
			b.intent.Reason = "招式需要先回出生点"
			return
		}
		if auto && b.needTurn(e.Pos(), target, m) {
			b.face(e, target)
			b.idle("转身")
			b.intent.X, b.intent.Y = target.X, target.Y
			b.intent.Reason = "当前朝向无法在锁定前对准目标，先转身再选招"
			return
		}
		x := &behaviorCast{m: m, start: f, part: 1, origin: e.Pos(), aim: target, focus: b.focus}
		if e.phase != nil {
			x.stage = e.phase.stage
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
		b.advance(e, x)
		return
	}
	b.face(e, target)
	if !auto {
		b.idle("等待固定行动")
		b.explainWait(e)
		return
	}
	if p.Speed > 0 && dist > p.Far+.001 {
		b.step(e, target, min(p.Speed/60, dist-p.Far))
		b.idle("接近")
	} else if p.Speed > 0 && dist < p.Near-.001 {
		v := b.dir
		if dist > 1e-9 {
			v = info.CalcDirection(e.Pos(), target)
		}
		b.step(e, e.Pos().Sub(v.Scale(p.Near-dist)), p.Speed/60)
		b.idle("拉开距离")
	} else {
		b.idle("观察")
	}
	b.explainWait(e)
}

func (b *behaviorState) explainWait(e *Enemy) {
	if !e.Core.Flags.LogDebug && e.Core.Combat.Scene == nil {
		return
	}
	if b.blockedText == "" || b.lastBlockedMask != b.blocked {
		b.blockedText = b.blocked.text()
		b.lastBlockedMask = b.blocked
	}
	b.intent.Reason = b.blockedText
}

// Stable rotation breaks ties between equally ranked moves. Waiting and
// movement never draw from the simulation RNG.
func (b *behaviorState) choose(e *Enemy, dist float64, auto bool) int {
	f := e.Core.F
	best, rank := -1, -1
	b.blocked = 0
	moves := b.profile.Moves
	for k := range moves {
		j := k
		if auto {
			j = (b.cursor + k) % len(moves)
		}
		m := &moves[j]
		if !auto {
			delta := f - b.born - m.First
			if delta < 0 || delta > 0 && (m.Every == 0 || delta%m.Every != 0) {
				b.blocked |= offSchedule
				continue
			}
		} else {
			if !b.previous.permits(m, f) {
				if s := b.previous; s.move != nil && s.move.Node == m.After && m.FollowWindow > 0 && f-s.end >= m.FollowWindow {
					b.blocked |= expired
				} else {
					b.blocked |= wrongPredecessor
				}
				continue
			}
			if f < b.cool[j] {
				b.blocked |= onCooldown
				continue
			}
			if dist < m.Min {
				b.blocked |= tooNear
				continue
			}
			if dist > m.Max {
				b.blocked |= tooFar
				continue
			}
		}
		// Among equal priorities, a matching follow-up outranks a fresh
		// starter. Keep the stable cursor order within either class.
		if m.Priority < rank || m.Priority == rank && (!auto || m.After == "" || moves[best].After != "") {
			continue
		}
		if !b.gate(e, m) {
			b.blocked |= phaseRejected
			continue
		}
		if m.HPBelow > 0 && (e.MaxHP() <= 0 || e.HP()*100 >= e.MaxHP()*m.HPBelow) {
			b.blocked |= hpRejected
			continue
		}
		if m.When != nil {
			s := e.phase
			if s == nil {
				s = &phaseState{boss: e, index: b.slot, stage: 1, hp: e.HP(), maxHP: e.MaxHP()}
				if a := e.lab; a != nil {
					s.stage = a.stage + 1
					if a.active {
						s.shield = max(0., a.g)
						s.entered = a.expire - a.Period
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
			v := s.eval(m.When, phaseHit{before: e.HP()}, f)
			if !phaseBound(v, -phaseLimit, phaseLimit) {
				e.Core.GraphErr = fmt.Errorf("敌人招式 %s 的选招条件不是有限值", m.Node)
				return -1
			}
			if v == 0 {
				b.blocked |= predicateRejected
				continue
			}
		}
		best, rank = j, m.Priority
	}
	return best
}

func (b *behaviorState) gate(e *Enemy, m *BehaviorMove) bool {
	active, weak, shield := false, false, false
	stage := 1
	if x := e.lab; x != nil {
		active, weak = x.active, x.weakEnd > e.Core.F
		shield = x.active && x.g > 0 && (x.Rule != "turtle" || x.stage > 0)
		stage = x.stage + 1
	} else if s := e.phase; s != nil {
		stage = s.stage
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
		end = b.home.Add(info.CalcDirection(b.home, end).Scale(r))
	}
	if pos.Distance(end) > 1e-7 && e.Core.Combat.Enemy(b.slot) == e {
		e.Core.Combat.SetEnemyPos(b.slot, end)
	}
}
