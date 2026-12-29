// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// The counters belong to the encounter slot. Old hazards and a revived
// body can both settle on one frame, so they must share the accumulator.
// They are independent of the combat log and of the spatial recorder.
type behaviorCounters struct {
	frame                                                           int
	hits, attacks, evaded, missed, interrupted, collisions, hazards int
	lost, shield, lossNow, shieldNow                                float64
}

func (a *behaviorCounters) record(f int, state string, r *info.HostileReceipt) {
	if f != a.frame {
		a.frame = f
		a.lossNow = 0
		a.shieldNow = 0
	}
	switch state {
	case "起手":
		a.attacks++
	case "规避":
		a.evaded++
	case "落空":
		a.missed++
	case "中断":
		a.interrupted++
	case "成员碰撞":
		a.collisions++
	case "区域生成":
		a.hazards++
	case "区域结束":
		a.hazards = max(0, a.hazards-1)
	case "命中", "仅判定", "护盾吸收":
		a.hits++
		fallthrough
	case "反应伤害", "生命流失":
		if r != nil {
			a.lost += r.Lost
			a.lossNow += r.Lost
			a.shield += r.Absorbed
			a.shieldNow += r.Absorbed
		}
	}
}

// Columns 0..18 are reserved for old targets and optional scene metadata.
// 19 is a compact numeric observation used by live, charts and -lab-eval.
// No mutation on read — optimisation usually samples only a few frames.
func (e *Enemy) LabFrame() []any {
	row := e.targetFrame()
	b := e.behavior
	if b == nil || b.counters == nil {
		return row
	}
	a, f, x := b.counters, e.Core.F, b.intent
	round := func(v float64) float64 { return math.Round(v*10000) / 10000 }
	pos := e.Pos()
	var loss, shield float64
	if f == a.frame {
		loss, shield = a.lossNow, a.shieldNow
	}
	aim, locked, active, winddown := 0, 0, 0, 0
	switch x.State {
	case "瞄准":
		aim = 1
	case "已锁定":
		locked = 1
	case "收招":
		winddown = 1
	default:
		if x.Part > 0 && f >= x.Strike && f < x.End {
			active = 1
		}
	}
	var untilLock, untilHit, window int
	if x.Part > 0 {
		untilLock = max(0, x.Lock-f)
		untilHit = max(0, x.Strike-f)
		window = max(0, x.End-max(f, x.Strike))
	}
	for len(row) < 19 {
		row = append(row, nil)
	}
	return append(row, []any{
		round(pos.X), round(pos.Y), round(pos.Distance(e.Core.Combat.Player().Pos())),
		aim, locked, active, winddown, x.Part, untilLock, untilHit, window, round(x.X), round(x.Y),
		a.attacks, a.hits, a.missed, a.evaded, a.interrupted, a.collisions, a.hazards,
		round(loss), round(shield), round(a.lost), round(a.shield),
	})
}
