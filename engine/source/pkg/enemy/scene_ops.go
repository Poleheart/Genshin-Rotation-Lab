package enemy

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"math"
	"slices"
)

func (b *sceneState) selectBodies(ref string, f sceneFact) []*sceneBody {
	switch ref {
	case "all":
		return b.units
	case "self":
		if f.body != nil {
			return []*sceneBody{f.body}
		}
	case "others":
		var out []*sceneBody
		for _, t := range b.units {
			if f.body != t {
				out = append(out, t)
			}
		}
		return out
	default:
		if i, ok := b.slots[ref]; ok {
			return []*sceneBody{b.units[i]}
		}
		if l := b.links[ref]; l != nil {
			out := make([]*sceneBody, 0, len(l.Members))
			for _, id := range l.Members {
				out = append(out, b.units[b.slots[id]])
			}
			return out
		}
	}
	return nil
}
func bit(v bool) float64 {
	if v {
		return 1
	}
	return 0
}

func (b *sceneState) eval(v *PhaseValue, f sceneFact) float64 {
	if v.A != nil {
		a, t := b.eval(v.A, f), b.eval(v.B, f)
		if !phaseBound(a, -math.MaxFloat64, math.MaxFloat64) || !phaseBound(t, -math.MaxFloat64, math.MaxFloat64) {
			return math.NaN()
		}
		switch v.Op {
		case "add":
			return a + t
		case "subtract":
			return a - t
		case "multiply":
			return a * t
		case "divide":
			if t == 0 {
				return 0
			}
			return a / t
		case "min":
			return min(a, t)
		case "max":
			return max(a, t)
		case "eq":
			return bit(a == t)
		case "neq":
			return bit(a != t)
		case "lt":
			return bit(a < t)
		case "gt":
			return bit(a > t)
		case "gte":
			return bit(a >= t)
		case "lte":
			return bit(a <= t)
		}
	}
	switch v.Op {
	case "literal":
		return v.Value
	case "counter":
		return b.counters[v.Key]
	case "frame":
		return float64(b.c.F)
	case "stage":
		return float64(b.stage)
	case "stageAge":
		return float64(b.c.F - b.entered)
	case "wave":
		return float64(b.wave)
	case "distance", "taunted", "focusDistance", "homeDistance", "facingError", "moveAge", "movePart", "moveLost", "moveAbsorbed", "moveConnected", "moveDodged", "moveMissed", "moveAura", "moveReacted", "moveAmplify", "moveExtra", "moveFreeze", "moveICD", "enemyX", "enemyY", "targetX", "targetY", "targetHP", "targetMaxHP", "targetSlot":
		if f.body == nil {
			return math.NaN()
		}
		return f.body.s.eval(v, phaseHit{}, b.c.F)
	case "applied":
		return f.applied
	case "before":
		return f.before
	case "lost":
		return f.lost
	case "absorbed":
		return f.absorbed
	case "shaved":
		return f.shaved
	case "manual":
		return bit(f.manual)
	case "reacted":
		return bit(f.reacted)
	case "wasFrozen":
		return bit(f.frozen)
	case "sourceSlot":
		if f.body != nil {
			return float64(f.body.s.index + 1)
		}
		return 0
	case "open":
		return bit(b.links[v.Ref].open)
	case "uses":
		return float64(b.links[v.Ref].uses)
	}
	targets := b.selectBodies(v.Ref, f)
	switch v.Op {
	case "live", "broken", "cleared", "count":
		n := 0
		for _, u := range targets {
			if v.Op == "count" || v.Op == "live" && u.e.IsAlive() || v.Op == "broken" && u.down || v.Op == "cleared" && u.wardLost {
				n++
			}
		}
		return float64(n)
	}
	if len(targets) != 1 {
		return math.NaN()
	}
	u := targets[0]
	switch v.Op {
	case "hp":
		return u.s.hp
	case "maxHP":
		return u.s.maxHP
	case "shield":
		return u.protector().s.shield
	case "index":
		return float64(u.s.index + 1)
	case "generation":
		return float64(u.s.generation)
	case "height":
		return u.unit.Height
	case "instance":
		return float64(u.e.Key())
	case "resist":
		return u.res
	case "unitAge":
		if !u.e.IsAlive() {
			return 0
		}
		return float64(b.c.F - u.s.entered)
	case "aura":
		if !u.e.IsAlive() {
			return 0
		}
		return float64(u.e.GetAuraDurability(info.ReactionModKey(slices.Index(info.ModifierString, v.Key)))) / 25
	}
	return math.NaN()
}

func (b *sceneState) fire(on, tag string, f sceneFact) {
	if b.c.GraphErr != nil {
		return
	}
	if b.chargedAt != b.c.F {
		b.chargedAt = b.c.F
		b.cost = 0
	}
	if b.depth >= 24 {
		b.fail(on, "嵌套超过 24 层，请检查反复登场或击破的事件")
		return
	}
	b.depth++
	defer func() { b.depth-- }()
	for _, ev := range b.d.routes[on] {
		if ev.Tag != tag || ev.Move != "" && ev.Move != f.move {
			continue
		}
		switch on {
		case "use":
			if f.link != ev.Ref {
				continue
			}
		case "due":
			if f.body == nil && ev.Ref != "" || f.body != nil && ev.Ref != f.body.unit.ID {
				continue
			}
		default:
			if ev.Ref != "" && !slices.Contains(b.selectBodies(ev.Ref, f), f.body) {
				continue
			}
		}
		for _, a := range ev.Actions {
			b.cost++
			if b.cost > 16384 {
				b.fail(a.Node, "同帧执行超过安全上限")
				return
			}
			if b.c.GraphErr != nil || !b.act(a, f) {
				break
			}
		}
	}
}

func (b *sceneState) act(a PhaseAction, f sceneFact) bool {
	var v float64
	if a.Value != nil {
		v = b.eval(a.Value, f)
	}
	limit := func(lo, hi float64, integer bool) bool {
		if !phaseBound(v, lo, hi) || integer && math.Trunc(v) != v {
			b.fail(a.Node, fmt.Sprintf("得到越界数值 %g", v))
			return false
		}
		return true
	}
	if !limit(-phaseLimit, phaseLimit, false) {
		return false
	}
	main := b.units[0]
	switch a.Op {
	case "require":
		return v != 0
	case "wave":
		b.wave++
		for _, u := range b.units {
			u.down = false
			u.wardLost = false
		}
		main.note(a.Node, "开始新一轮", float64(b.wave))
	case "stage":
		if !limit(1, phaseLimit, true) {
			return false
		}
		b.stage = int(v)
		b.entered = b.c.F
		b.label = a.Name
		for _, u := range b.units {
			if u.e.IsAlive() {
				u.s.label = a.Name
				u.s.stage = b.stage
			}
		}
		main.note(a.Node, "进入"+a.Name, v)
	case "set", "add":
		if a.Op == "add" {
			v += b.counters[a.Key]
		}
		if !limit(-phaseLimit, phaseLimit, false) {
			return false
		}
		b.counters[a.Key] = v
		main.note(a.Node, "计数 · "+a.Key, v)
	case "timer", "cancel":
		var u *sceneBody
		id := a.Key
		if a.Ref != "" {
			u = b.selectBodies(a.Ref, f)[0]
			if !u.e.IsAlive() {
				return true
			}
			id = fmt.Sprintf("%s · %d", id, u.s.index+1)
		}
		b.clocks = slices.DeleteFunc(b.clocks, func(t sceneTimer) bool { return t.key == a.Key && t.body == u })
		if a.Op == "timer" {
			if !limit(1, 3600000, true) {
				return false
			}
			b.clocks = append(b.clocks, sceneTimer{id: id, key: a.Key, at: b.c.F + int(v), body: u})
		}
	case "open", "close":
		l := b.links[a.Ref]
		if a.Op == "close" {
			l.open = false
			return true
		}
		if l.open {
			return true
		}
		l.keys = nil
		for _, u := range b.selectBodies(a.Ref, f) {
			if !u.e.IsAlive() {
				return true
			}
			l.keys = append(l.keys, int(u.e.Key()))
		}
		l.open = true
		l.epoch++
		main.note(a.Node, "可交互 · "+l.Name, float64(l.epoch))
	default:
		// Snapshot references at the start of this operation. A recursive
		// callback may replace a later member. Never retarget the new instance.
		targets := slices.Clone(b.selectBodies(a.Ref, f))
		for _, u := range targets {
			if b.c.GraphErr != nil {
				return false
			}
			if b.units[u.s.index] != u {
				continue
			}
			if a.Op == "appear" {
				if !limit(.000001, 100, false) {
					return false
				}
				b.appear(u, a.Node, v)
				continue
			}
			if !u.e.IsAlive() {
				continue
			}
			switch a.Op {
			case "share":
				owner := b.units[b.slots[a.Key]]
				if owner == u {
					continue
				}
				if owner.e.IsAlive() && owner.s.shield > 0 && u.s.shield == 0 {
					u.shared = owner
					u.note(a.Node, "共享护盾 · "+owner.unit.Name, owner.s.shield)
				}
			case "resist", "attackUp":
				if !limit(-500, 1000, false) {
					return false
				}
				if a.Op == "resist" {
					u.res = v
					u.note(a.Node, "全抗性修正（百分点）", v)
				} else {
					u.atk = v
					u.note(a.Node, "攻击力修正（%）", v)
				}
			case "floor":
				if !limit(0, u.s.maxHP, false) {
					return false
				}
				u.floor = v
			case "healPct", "harmPct":
				if !limit(0, 100, false) {
					return false
				}
				amount := u.s.maxHP * v / 100
				if a.Op == "healPct" {
					actual := min(amount, u.s.maxHP-u.s.hp)
					u.s.hp += actual
					u.healed += actual
					u.note(a.Node, "恢复生命值", actual)
				} else {
					actual := max(0, min(amount, u.s.hp-u.floor))
					u.s.hp -= actual
					u.feedback += actual
					u.note(a.Node, "机制扣血", actual)
					if u.s.hp <= 0 {
						u.end(a.Node, true)
						b.c.Events.Emit(event.OnTargetDied, u.e, &info.AttackEvent{})
					}
				}
			case "ward":
				if !limit(0, phaseLimit, false) {
					return false
				}
				u.setWard(a.Key, v, a.Node, a.Ward)
				u.note(a.Node, "设置"+wardName(a.Key), v)
			case "clearWard":
				old := u.s.shield
				u.setWard("", 0, a.Node, nil)
				u.note(a.Node, "撤销护盾", old)
			case "recall", "retire":
				u.end(a.Node, a.Op == "retire")
			default:
				b.fail(a.Node, "缺少可执行操作")
				return false
			}
		}
	}
	return true
}
