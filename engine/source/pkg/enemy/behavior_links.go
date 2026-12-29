// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"math"

	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Only the original encounter adapter knows about these mechanics. Hand
// authored profiles use phase events and conditions instead of preset ids.
func (b *behaviorState) strength(e *Enemy) float64 {
	scale := 1.
	if x := e.lab; x != nil {
		switch x.Rule {
		case "pulse":
			if x.hp < x.HP*.4 {
				scale = 1.5
			}
		case "gravity":
			if x.active {
				scale = 1 + .15*float64(x.stage)
			}
		case "trio":
			if b.slot != 2 {
				if other, ok := e.Core.Combat.Enemy(2).(*Enemy); ok && other.lab != nil && other.lab.dead {
					scale = 3
				}
			}
		case "rotor":
			if x.active && x.g > x.Gate*.889 {
				scale = 1.35
			}
		}
	}
	return scale
}

func (b *behaviorState) element(e *Enemy, m *BehaviorMove) a.Element {
	if x := e.lab; x != nil && m.Element == a.Physical {
		switch x.Rule {
		case "dragon", "copper":
			if x.immune != a.NoElement {
				return x.immune
			}
		case "rings":
			if x.active {
				return []a.Element{a.Electro, a.Pyro, a.Hydro}[min(x.stage, 2)]
			}
		}
	}
	return m.Element
}

func (b *behaviorState) onAvoid(e *Enemy, reason string) {
	if x := e.lab; x != nil && x.active && x.Rule == "dodge" && reason == "闪避" {
		x.g = 0
		x.note(e, "精准闪避 · 获得反击机会")
		x.end(e, true)
	}
}

func (b *behaviorState) signal(e *Enemy, x *behaviorCast, state string, r *info.HostileReceipt) {
	var event string
	switch state {
	case "起手":
		event = "moveStart"
	case "锁定":
		event = "moveLock"
	case "规避":
		event = "moveEvade"
	case "落空":
		event = "moveMiss"
	case "中断":
		event = "moveCancel"
	case "收招完成":
		event = "moveEnd"
	case "仅判定", "护盾吸收", "命中":
		event = "moveHit"
	default:
		return
	}
	b.remember(e.Core.F, x, event, r)
	hit := phaseHit{before: e.HP(), move: x.m.Node}
	if r != nil {
		hit.lost, hit.absorbed = r.Lost, r.Absorbed
	}
	if event == "moveHit" || event == "moveEvade" || event == "moveMiss" {
		b.lastResult = event
		b.lastElement = info.HostileElement{}
		if r != nil && r.Element != nil {
			b.lastElement = *r.Element
		}
		b.lastLost, b.lastBlocked = hit.lost, hit.absorbed
	}
	if stage := e.phase; stage != nil && !stage.retired && e.IsAlive() {
		prior := b.callback
		b.callback = x
		if u := stage.body; u != nil {
			u.scene.fire(event, "", sceneFact{body: u, move: hit.move, before: hit.before, lost: hit.lost, absorbed: hit.absorbed})
		} else {
			stage.fire(e, event, hit)
		}
		b.callback = prior
	}
	if a := e.lab; a != nil && a.active && event == "moveHit" && r != nil && r.Amount > 0 {
		switch a.Rule {
		case "reflect":
			if r.Absorbed > 0 && e.Pos().Distance(e.Core.Combat.Player().Pos()) <= 5 && e.Core.F-a.last >= 30 {
				a.g--
				a.last = e.Core.F
				a.note(e, "近身护盾反弹")
				if a.g <= 0 {
					a.end(e, true)
				}
			}
		case "hunt":
			if x.part == 1 && x.m.Gate == "mechanism" && x.m.DebtPct == 0 {
				a.hp = math.Min(a.HP, a.hp+.1*a.HP)
				e.Core.Player.ActiveChar().ModifyHPDebtByRatio(.15)
				a.note(e, "猎杀命中 · 回复并施加生命之契")
			}
		}
	}
}

// Event attacks do not replace an unrelated wind-up. Retaliation checks the
// actual distance at contact, even when triggered by a ranged attack.
func (b *behaviorState) reaction(e *Enemy, title string, element a.Element, radius, power float64, unavoidable bool) {
	if b.disabled(e) != "" {
		return
	}
	m := BehaviorMove{Node: b.profile.Node, Name: title, Shape: "circle", Reach: radius, Element: element, Power: power, Active: 1, Hits: 1, Undodgeable: unavoidable}
	x := behaviorCast{start: e.Core.F, part: 1, m: &m, origin: e.Pos(), aim: e.Core.Combat.Player().Pos(), dir: b.dir}
	pattern := info.AttackPattern{Shape: info.NewCircle(e.Pos(), radius, b.dir, 360)}
	if ok, _ := e.Core.Combat.Player().AttackWillLand(pattern); !ok {
		b.note(e, &x, "落空", "判定范围外", nil)
		return
	}
	if reason := b.party.avoid(e.Core.Player.Active(), e.Core.F); reason != "" && !unavoidable {
		b.note(e, &x, "规避", reason, nil)
		return
	}
	old := b.intent
	b.impact(e, &x, pattern)
	b.intent = old
}

func (b *behaviorState) failed(e *Enemy, rule string) {
	switch rule {
	case "void":
		b.reaction(e, "护罩未破 · 爆发", a.Physical, 26, 5, false)
	case "seed":
		b.reaction(e, "岩居之种 · 轰袭", a.Geo, 16, 2.5, false)
	case "cannon":
		b.reaction(e, "汲聚械 · 放电", a.Electro, 20, 2, false)
	case "timed":
		b.reaction(e, "冰元素喷罐引爆", a.Cryo, 6, 1.5, false)
	case "torch":
		b.reaction(e, "曜石风暴", a.Cryo, 22, 2, false)
	case "rock":
		b.reaction(e, "熔裂突刺引爆", a.Pyro, 7, 1.7, false)
	case "ghost":
		b.reaction(e, "吸收荒野幽徒", a.Electro, 10, 1.5, false)
	case "electro":
		b.reaction(e, "霆斥 · 蓄力完成", a.Electro, 22, 4, false)
	case "giant":
		b.reaction(e, "超能爆击", a.Electro, 12, 2.5, false)
	}
}
