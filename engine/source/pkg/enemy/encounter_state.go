package enemy

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"maps"
)

type encounterState struct {
	boss                     *Enemy
	dynamic, switching       bool
	counters                 map[string]float64
	epoch, generation, depth int
	taken                    float64
	tag                      string
}

func (e *Enemy) PhaseIndex() int {
	if e.phase != nil {
		return e.phase.index
	}
	if e.lab != nil && e.lab.duck != nil {
		return e.lab.idx
	}
	return int(e.Key()) - 1
}
func (s *phaseState) connect(e *Enemy) {
	s.boss = e
	for _, r := range s.def.Events {
		if r.Form > 0 || r.On != "start" && r.On != "cross" && r.On != "break" && r.On != "arkhe" && r.On != "frame" {
			s.dynamic = true
		}
		for _, a := range r.Actions {
			if newPhaseOp(a.Op) {
				s.dynamic = true
			}
		}
	}
	if !s.dynamic {
		return
	}
	s.counters = map[string]float64{}
	c := e.Core
	key := fmt.Sprintf("phase.%d", e.Key())
	subscribe := func(name string, id event.Event) {
		if len(s.def.routes[name]) == 0 {
			return
		}
		c.Events.Subscribe(id, func(args ...any) {
			if !s.started || s.retired || s.switching {
				return
			}
			// Emit owns the argument buffer. Inspect only the fields for this
			// event before running a graph which may dispatch more events.
			if id == event.OnSummonBorn || id == event.OnSummonEnded {
				if !args[3].(bool) {
					return
				}
				if id == event.OnSummonEnded {
					switch args[4].(string) {
					case "depleted", "expired", "dismissed":
					default:
						return
					}
				}
			}
			s.fire(e, name, phaseHit{before: s.hp})
		}, key+"."+name)
	}
	subscribe("memoryBorn", event.OnSummonBorn)
	subscribe("memoryEnd", event.OnSummonEnded)
	subscribe("fall", event.OnActorFallen)
}
func (s *phaseState) eligible() []int {
	if s.boss == nil {
		return nil
	}
	p := s.boss.Core.Player
	size := len(p.Chars())
	out := make([]int, 0, size)
	for i := 0; i < size; i++ {
		index := (max(p.Active(), 0) + i) % size
		if !p.Fallen(index) && p.ByIndex(index).CurrentHP() > 0 {
			out = append(out, index)
		}
	}
	return out
}
func (s *phaseState) live() int {
	n := 0
	for _, e := range s.reserves {
		if e.IsAlive() {
			n++
		}
	}
	return n
}
func (s *phaseState) details(e *Enemy) map[string]any {
	d := map[string]any{"generation": s.generation, "slot": s.index + 1}
	if s.owner == nil {
		d["transitions"] = max(0, s.epoch-1)
		d["counters"] = maps.Clone(s.counters)
		d["taken"] = s.taken
		d["live"] = s.live()
		p := e.Core.Player
		marks := make([]int, len(p.Chars()))
		locks := make([]int, len(p.Chars()))
		for i := range marks {
			marks[i] = p.BurstPermitRemaining(i, int(e.Key()))
			locks[i] = p.ControlByRemaining(i, int(e.Key()))
		}
		d["permits"], d["controls"] = marks, locks
	} else {
		d["tag"] = s.tag
	}
	return d
}
func (s *phaseState) cleanup(e *Enemy) {
	if !s.dynamic {
		return
	}
	id := int(e.Key())
	p := e.Core.Player
	p.RevokeBurst(id)
	p.ReleaseControlBy(id)
	for _, ev := range []struct {
		k string
		t event.Event
	}{{"memoryBorn", event.OnSummonBorn}, {"memoryEnd", event.OnSummonEnded}, {"fall", event.OnActorFallen}} {
		if len(s.def.routes[ev.k]) > 0 {
			// The final hit can be delivered by a scoped native copy.
			_ = e.Core.Events.Scoped("", func() error {
				e.Core.Events.Unsubscribe(ev.t, fmt.Sprintf("phase.%d.%s", id, ev.k))
				return nil
			})
		}
	}
}
func (s *phaseState) onExit(e *Enemy, defeated bool) {
	if !s.dynamic && s.generation == 0 {
		return
	}
	e.Core.Events.Emit(event.OnPhaseRetired, e, s.index)
	if s.owner == nil || !defeated {
		return
	}
	parent := s.owner.phase
	if parent == nil || parent.retired || parent.switching {
		return
	}
	parent.fire(s.owner, "defeat", phaseHit{before: parent.hp, unit: s})
}
func (s *phaseState) advance(e *Enemy) {
	epoch := s.epoch
	s.fire(e, "clock", phaseHit{before: s.hp})
	if epoch != s.epoch || s.retired {
		return
	}
	if len(s.def.routes["unitClock"]) == 0 {
		return
	}
	for _, child := range s.reserves {
		if !child.IsAlive() {
			continue
		}
		s.fire(e, "unitClock", phaseHit{unit: child.phase, before: s.hp})
		if epoch != s.epoch || s.retired {
			return
		}
	}
}
func (s *phaseState) matches(e *Enemy, v PhaseEvent, h phaseHit) bool {
	if v.Move != "" && v.Move != h.move {
		return false
	}
	if v.Form > 0 && s.stage != v.Form {
		return false
	}
	if v.Tag != "" && (h.unit == nil || h.unit.tag != v.Tag) {
		return false
	}
	if v.On != "clock" && v.On != "unitClock" {
		return true
	}
	age := e.Core.F - s.entered
	if v.On == "unitClock" {
		if h.unit == nil || h.unit.retired {
			return false
		}
		age = e.Core.F - h.unit.entered
	}
	delta := age - int(v.At)
	return delta == 0 || delta > 0 && v.Every > 0 && delta%v.Every == 0
}
func (s *phaseState) changeForm(e *Enemy, a PhaseAction, code int) {
	if s.epoch > 0 && s.stage == code {
		return
	}
	if s.switching {
		e.Core.GraphErr = fmt.Errorf("敌人节点 %s 在形态收尾期间重复切换", a.Node)
		return
	}
	first := s.epoch == 0
	if !first {
		s.switching = true
		s.fire(e, "depart", phaseHit{before: s.hp})
		s.switching = false
		if s.retired || e.Core.GraphErr != nil {
			return
		}
	}
	e.Core.Player.RevokeBurst(int(e.Key()))
	s.epoch++
	s.stage = code
	s.entered = e.Core.F
	s.label = a.Name
	epoch := s.epoch
	s.note(e, a.Node, "进入"+a.Name, float64(code))
	if !first {
		s.fire(e, "change", phaseHit{before: s.hp})
	}
	if !s.retired && s.epoch == epoch {
		s.fire(e, "enter", phaseHit{before: s.hp})
	}
}

// The four reserve rows stay fixed. A new enemy replaces the dormant pointer
// with a new identity, reactions, modifiers, timers and health. Damage counters
// for the statistics row intentionally carry across generations.
func (s *phaseState) reinforce(e *Enemy, a PhaseAction, hp float64, count, limit int, x, y float64) {
	epoch := s.epoch
	for i, old := range s.reserves {
		if count <= 0 || s.live() >= limit || epoch != s.epoch || s.retired || e.Core.GraphErr != nil {
			return
		}
		if old.IsAlive() {
			continue
		}
		prev := old.phase
		r := New(e.Core, old.prof)
		u := &phaseState{def: s.def, owner: e, index: prev.index, source: a.Node, name: a.Name, stage: 1, entered: e.Core.F, label: "在场", hp: hp, maxHP: hp, started: true, total: prev.total, blocked: prev.blocked}
		u.generation = prev.generation + 1
		u.tag = a.Key
		r.phase = u
		if !e.Core.Combat.ReplaceEnemy(prev.index, old, r) {
			e.Core.GraphErr = fmt.Errorf("增援节点 %s 无法使用已占用的位置", a.Node)
			return
		}
		s.reserves[i] = r
		pos := e.Pos()
		pos.X += x * float64(1+i/2)
		if i%2 != 0 {
			pos.X = e.Pos().X - x*float64(1+i/2)
		}
		pos.Y += y
		e.Core.Combat.SetEnemyPos(u.index, info.Point{X: pos.X, Y: pos.Y})
		if !r.IsAlive() {
			continue
		}
		count--
		u.note(r, a.Node, "增援登场", hp)
		s.fire(e, "arrival", phaseHit{before: s.hp, unit: u})
	}
}
