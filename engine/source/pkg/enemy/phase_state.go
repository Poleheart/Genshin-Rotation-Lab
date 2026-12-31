package enemy

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

type phaseState struct {
	body *sceneBody
	encounterState
	def                                *phaseDefinition
	owner                              *Enemy
	source, name, label                string
	index, stage, entered, immuneUntil int
	lastFrame                          int
	started, retired                   bool
	hp, maxHP, shield, total, blocked  float64
	crossed                            map[string]bool
	reserves                           []*Enemy
}

// A hit snapshot stays fixed for all thresholds crossed by the same attack.
// Live reads (such as hp and shield) can see changes by earlier actions.
type phaseHit struct {
	history                *candidateHistory
	move                   string
	arkhe                  info.Arkhe
	before, lost, absorbed float64
	unit                   *phaseState
}

func (s *phaseState) eval(v *PhaseValue, h phaseHit, f int) float64 {
	switch v.Op {
	case "distance", "taunted", "focusDistance", "homeDistance", "facingError", "moveAge", "movePart", "moveLost", "moveAbsorbed", "moveConnected", "moveDodged", "moveMissed", "moveAura", "moveReacted", "moveAmplify", "moveExtra", "moveFreeze", "moveICD", "enemyX", "enemyY", "targetX", "targetY", "targetHP", "targetMaxHP", "targetSlot":
		e := s.boss
		if s.body != nil {
			e = s.body.e
		}
		if e == nil {
			return 0
		}
		t := e.Core.Combat.Player().Pos()
		switch v.Op {
		case "distance":
			return t.Distance(e.Pos())
		case "enemyX":
			return e.Pos().X
		case "enemyY":
			return e.Pos().Y
		case "targetX":
			return t.X
		case "targetY":
			return t.Y
		case "targetSlot":
			return float64(e.Core.Player.Active() + 1)
		case "targetHP", "targetMaxHP":
			if e.Core.Player.Active() < 0 {
				return 0
			}
			if v.Op == "targetHP" {
				return e.Core.Player.ActiveChar().CurrentHP()
			}
			return e.Core.Player.ActiveChar().MaxHP()
		}
		b := e.behavior
		if b == nil {
			return 0
		}
		x := b.current
		if b.callback != nil {
			x = b.callback
		}
		switch v.Op {
		case "taunted", "focusDistance":
			subject := b.focus
			if x != nil {
				subject = x.focus
			}
			if v.Op == "taunted" {
				if subject.name != "" {
					return 1
				}
				return 0
			}
			return subject.point(t).Distance(e.Pos())
		case "homeDistance":
			return b.home.Distance(e.Pos())
		case "facingError":
			if t == e.Pos() {
				return 0
			}
			return math.Acos(min(1., max(-1., b.dir.Dot(info.CalcDirection(e.Pos(), t))))) * 180 / math.Pi
		case "moveAge":
			if x != nil {
				return float64(f - x.start)
			}
		case "movePart":
			if x != nil {
				return float64(x.part)
			}
		case "moveLost":
			return b.lastLost
		case "moveAbsorbed":
			return b.lastBlocked
		case "moveConnected":
			if b.lastResult == "moveHit" {
				return 1
			}
		case "moveDodged":
			if b.lastResult == "moveEvade" {
				return 1
			}
		case "moveAura":
			return b.lastElement.Units
		case "moveReacted":
			if b.lastElement.Name != "" {
				return 1
			}
		case "moveAmplify":
			if b.lastElement.Name != "" {
				return max(1., b.lastElement.Amplify)
			}
		case "moveExtra":
			return b.lastElement.Extra
		case "moveFreeze":
			return float64(b.lastElement.Frozen)
		case "moveICD":
			return float64(b.lastElement.Cooldown)
		case "moveMissed":
			if b.lastResult == "moveMiss" {
				return 1
			}
		}
		return 0
	case "literal":
		return v.Value
	case "counter":
		return s.counters[v.Key]
	case "live":
		return float64(s.live())
	case "taken":
		return s.taken
	case "transitions":
		return float64(max(0, s.epoch-1))
	case "unitAge":
		if h.unit != nil {
			return float64(f - h.unit.entered)
		}
		return 0
	case "party":
		return float64(len(s.eligible()))
	case "hp":
		return s.hp
	case "maxHP":
		return s.maxHP
	case "shield":
		return s.shield
	case "frame":
		return float64(f)
	case "stage":
		return float64(s.stage)
	case "stageAge":
		return float64(max(0, f-s.entered))
	case "index":
		return float64(s.index + 1)
	case "before":
		return h.before
	case "lost":
		return h.lost
	case "absorbed":
		return h.absorbed
	case "arkhe":
		return float64(h.arkhe)
	}
	if h.history != nil && v.A == nil && v.B == nil {
		if value, ok := h.history.read(v.Op); ok {
			return value
		}
		return math.NaN()
	}
	a, b := s.eval(v.A, h, f), s.eval(v.B, h, f)
	if !phaseBound(a, -math.MaxFloat64, math.MaxFloat64) || !phaseBound(b, -math.MaxFloat64, math.MaxFloat64) {
		return math.NaN()
	}
	var yes bool
	switch v.Op {
	case "add":
		return a + b
	case "multiply":
		return a * b
	case "subtract":
		return a - b
	case "divide":
		if b == 0 {
			return 0
		}
		return a / b
	case "min":
		return min(a, b)
	case "max":
		return max(a, b)
	case "gt":
		yes = a > b
	case "gte":
		yes = a >= b
	case "lt":
		yes = a < b
	case "lte":
		yes = a <= b
	case "eq":
		yes = a == b
	case "neq":
		yes = a != b
	}
	if yes {
		return 1
	}
	return 0
}

func (s *phaseState) role() string {
	if s.body != nil {
		return s.body.unit.Role
	}
	if s.owner != nil {
		return "增援"
	}
	return "首领"
}
func (s *phaseState) note(e *Enemy, node, msg string, delta float64) {
	c := e.Core
	if c.Flags.LogDebug {
		c.Log.NewEvent(msg, glog.LogEnemyEvent, -1).Write("target", e.Key()).Write("monster", s.name).
			Write("hp", s.hp).Write("gauge", s.shield).Write("phase", s.label).Write("phase_node", node).
			Write("phase_role", s.role()).Write("phase_value", delta).Write("phase_stage", s.stage).
			Write("phase_until", max(0, s.immuneUntil-c.F)).Write("x", e.Pos().X).Write("y", e.Pos().Y)
	}
	if c.Trace != nil {
		c.Trace.Put(labtrace.Entry{Kind: "enemyPhase", Key: msg, Actor: -1, Target: labtrace.I(int(e.Key())), Node: node,
			Address: labtrace.Address{Asset: "enemy/" + s.def.ID, Path: "$"}, Value: labtrace.N(delta), After: labtrace.N(s.hp), State: s.label, Note: s.name})
	}
}
func (s *phaseState) frame(e *Enemy, row []any) []any {
	pos := e.Pos()
	owner := 0
	if s.owner != nil {
		owner = int(s.owner.Key())
	}
	row = append(row, s.hp, s.shield, s.label, max(0, s.immuneUntil-e.Core.F), "", s.stage, 0, s.role(), s.name, e.IsAlive(), s.maxHP, pos.X, pos.Y, owner, s.blocked, s.total)
	if s.body != nil {
		return s.body.frame(row)
	}
	if s.dynamic || s.generation > 0 {
		row = append(row, s.details(e))
	}
	return row
}
func (s *phaseState) tick(e *Enemy) {
	if s.body != nil {
		return
	}
	f := e.Core.F
	if s.retired || s.owner != nil || f < 0 || s.started && s.lastFrame == f {
		return
	}
	s.lastFrame = f
	if !s.started {
		s.started = true
		s.note(e, "", "登场", s.hp)
		s.fire(e, "start", phaseHit{before: s.hp})
	}
	if s.immuneUntil > 0 && f >= s.immuneUntil {
		s.immuneUntil = 0
		s.note(e, "", "无敌结束", 0)
	}
	s.fire(e, "frame", phaseHit{before: s.hp})
	if s.dynamic && !s.retired {
		s.advance(e)
	}
}
func (s *phaseState) fire(e *Enemy, on string, h phaseHit) {
	if s.owner != nil || s.retired {
		return
	}
	if s.depth >= 24 {
		e.Core.GraphErr = fmt.Errorf("敌人事件 %s 嵌套过深，检查循环切换或补员", on)
		return
	}
	s.depth++
	defer func() { s.depth-- }()
	epoch := s.epoch
	events := s.def.routes[on]
	if on == "cross" {
		events = s.def.cross
	} else if on == "frame" {
		events = s.def.frames[e.Core.F]
	}
	for _, ev := range events {
		if ev.On != on || !s.matches(e, ev, h) {
			continue
		}
		if ev.On == "cross" {
			boundary := s.maxHP * ev.At / 100
			if s.crossed[ev.Node] || h.before <= boundary || h.before-h.lost > boundary {
				continue
			}
			s.crossed[ev.Node] = true
			s.note(e, ev.Node, fmt.Sprintf("首次降至 %g%% 生命值", ev.At), ev.At)
		}
		for _, a := range ev.Actions {
			if !s.act(e, a, h) || s.epoch != epoch || e.Core.GraphErr != nil {
				break
			}
		}
		if s.retired || s.epoch != epoch || e.Core.GraphErr != nil {
			return
		}
	}
}

func (s *phaseState) act(e *Enemy, a PhaseAction, h phaseHit) bool {
	c := e.Core
	if newPhaseOp(a.Op) {
		return s.perform(e, a, h)
	}
	var amount float64
	var pos info.Point
	fail := func() bool {
		if c.GraphErr == nil {
			c.GraphErr = fmt.Errorf("敌人 %s 的节点 %s 数值越界（第 %d 帧）", s.name, a.Node, c.F)
		}
		return false
	}
	if a.Value != nil {
		amount = s.eval(a.Value, h, c.F)
		if !phaseBound(amount, -phaseLimit, phaseLimit) || a.Op != "require" && amount < 0 {
			return fail()
		}
	}
	if a.X != nil {
		pos = info.Point{X: s.eval(a.X, h, c.F), Y: s.eval(a.Y, h, c.F)}
		if !phaseBound(pos.X, -100, 100) || !phaseBound(pos.Y, -100, 100) {
			return fail()
		}
	}
	switch a.Op {
	case "require":
		return amount != 0
	case "stage":
		s.stage++
		s.entered = c.F
		s.label = a.Name
		s.note(e, a.Node, "进入"+a.Name, float64(s.stage))
	case "shield":
		s.shield = amount
		s.note(e, a.Node, "设置护盾", amount)
	case "dispel":
		removed := s.shield
		s.shield = 0
		s.note(e, a.Node, "解除护盾", removed)
	case "heal":
		recovered := min(s.maxHP-s.hp, amount)
		s.hp += recovered
		s.note(e, a.Node, "恢复生命值", recovered)
	case "immune":
		if amount > 10800 || math.Trunc(amount) != amount {
			return fail()
		}
		if amount == 0 {
			s.immuneUntil = 0
			s.note(e, a.Node, "无敌结束", 0)
		} else {
			s.immuneUntil = c.F + int(amount)
			s.note(e, a.Node, "进入无敌", amount)
		}
	case "move":
		c.Combat.SetEnemyPos(s.index, pos)
		s.note(e, a.Node, "位置改变", 0)
	case "reinforce":
		if amount < 1 {
			return fail()
		}
		for _, r := range s.reserves {
			u := r.phase
			if u.source != a.Node || u.started || u.retired {
				continue
			}
			u.name = a.Name
			u.hp, u.maxHP = amount, amount
			u.stage, u.entered, u.label = 1, c.F, "在场"
			u.started, r.Alive = true, true
			pos.X += e.Pos().X
			pos.Y += e.Pos().Y
			c.Combat.SetEnemyPos(u.index, pos)
			u.note(r, a.Node, "增援登场", amount)
			break
		}
	case "withdraw":
		s.withdraw(a.Node)
	case "leave":
		s.end(e, a.Node, false)
	}
	return !s.retired
}

func (s *phaseState) withdraw(node string) {
	for _, r := range s.reserves {
		if r.IsAlive() {
			r.phase.end(r, node, false)
		}
	}
}

func (s *phaseState) end(e *Enemy, node string, defeated bool) {
	if s.body != nil {
		s.body.end(node, defeated)
		return
	}
	if s.retired {
		return
	}
	s.retired = true
	s.shield, s.immuneUntil = 0, 0
	s.label = "已退场"
	if defeated {
		s.label = "已击破"
	}
	s.cleanup(e)
	s.withdraw(node)
	e.killTarget()
	e.Core.Combat.RefreshFields()
	s.note(e, node, s.label, 0)
	s.onExit(e, defeated)
}

// resolve applies the OLD shield, snapshots actual HP loss, and only then
// runs the graph. Healing during a transition never reduces damage dealt.
// A lethal hit wins over shield break callbacks and all threshold actions.
func (s *phaseState) resolve(e *Enemy, raw float64, arkhe info.Arkhe) phaseHit {
	h := phaseHit{before: s.hp, arkhe: arkhe}
	if s.retired || raw <= 0 {
		return h
	}
	if e.Core.F < s.immuneUntil && s.immuneUntil > 0 {
		s.note(e, "", "无敌 · 未扣血", raw)
		return h
	}
	if s.taken != 0 {
		raw *= 1 + s.taken
	}
	h.absorbed = min(raw, s.shield)
	s.shield -= h.absorbed
	s.blocked += h.absorbed
	h.lost = min(s.hp, raw-h.absorbed)
	s.hp -= h.lost
	s.total += h.lost
	broke := h.absorbed > 0 && s.shield == 0
	if h.absorbed > 0 {
		s.note(e, "", "护盾吸收", h.absorbed)
	}
	if broke {
		s.note(e, "", "击破护盾", 0)
	}
	if s.hp <= 0 {
		s.end(e, "", true)
		return h
	}
	if broke {
		s.fire(e, "break", h)
	}
	// Resolve only the current target. No implicit damage, element or
	// shield bypass. Each enemy graph chooses its own polarity and response.
	if !s.retired && (arkhe == info.ArkhePneuma || arkhe == info.ArkheOusia) {
		s.fire(e, "arkhe", h)
	}
	if h.lost > 0 {
		s.fire(e, "cross", h)
	}
	return h
}
