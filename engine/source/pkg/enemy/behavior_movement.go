// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Keep inclusive attack distances reachable after many fractional steps.
const walkTolerance = 1e-9

// Truncate a locked charge at the first exit from its leash. Projecting
// each successive point back onto the circle would bend the charge sideways
// and make the advertised straight path disagree with collision checks.
func (b *behaviorState) chargeReach(origin, dir info.Point, reach float64) float64 {
	r := b.profile.Leash
	if r == 0 || origin.Add(dir.Scale(reach)).Distance(b.home) <= r {
		return reach
	}
	from := origin.Sub(b.home)
	along := from.Dot(dir)
	exit := math.Sqrt(max(0., along*along+r*r-from.MagnitudeSquared())) - along
	return min(reach, max(0., exit))
}

// The leash limits the actor, not the range of its attacks. A target just
// beyond the preferred walking distance can still be struck from the edge.
func (p *BehaviorProfile) inPursuitRange(dist, homeDist float64) bool {
	if dist > p.Sight+walkTolerance {
		return false
	}
	if p.Leash == 0 || homeDist <= p.Leash+p.Far+walkTolerance {
		return true
	}
	for i := range p.Moves {
		if p.canReach(&p.Moves[i], homeDist) {
			return true
		}
	}
	return false
}

// Test for overlap between the move's range and the distances reachable
// inside the leash. No movement can make a home-only cast reach farther.
func (p *BehaviorProfile) canReach(m *BehaviorMove, homeDist float64) bool {
	if m.Home {
		return homeDist >= m.Min-walkTolerance && homeDist <= min(m.Max, p.Sight)+walkTolerance
	}
	if m.Min > p.Sight {
		return false
	}
	return p.Leash == 0 || homeDist-p.Leash <= m.Max+walkTolerance && homeDist+p.Leash >= m.Min-walkTolerance
}

// Keep the normal stride toward the preferred band while that band is
// compatible with a ready attack. Clamp the goal when the band falls outside
// its range. The next tick reads the real target and gates again.
func (b *behaviorState) reposition(e *Enemy, target info.Point, dist, homeDist float64, m *BehaviorMove) {
	p := b.profile
	want := min(max(dist, p.Near), p.Far)
	if m != nil {
		want = min(max(want, m.Min), m.Max)
	}
	if p.Leash > 0 {
		want = min(max(want, homeDist-p.Leash), homeDist+p.Leash)
	}
	if p.Speed == 0 || math.Abs(want-dist) <= walkTolerance {
		b.idle("观察")
		b.explainWait(e, nil)
		return
	}
	if want < dist {
		b.idle("接近")
	} else {
		b.idle("拉开距离")
	}
	b.explainWait(e, m)
	b.step(e, b.walkGoal(e.Pos(), target, want, homeDist), p.Speed/60)
}

// The nearest firing point is on the ray through the actor. If that point
// lies beyond the leash, use the nearer intersection of the firing circle
// and leash instead. Projecting a backward step onto the same spot at the
// boundary would leave the actor trying to retreat in place indefinitely.
func (b *behaviorState) walkGoal(pos, target info.Point, want, homeDist float64) info.Point {
	away := b.dir.Scale(-1)
	if pos != target {
		away = info.CalcDirection(target, pos)
	}
	end := target.Add(away.Scale(want))
	r := b.profile.Leash
	if r == 0 || homeDist <= walkTolerance || end.Distance(b.home) <= r+walkTolerance {
		return end
	}
	axis := info.CalcDirection(target, b.home)
	along := (want*want + homeDist*homeDist - r*r) / (2 * homeDist)
	side := math.Sqrt(max(0, want*want-along*along))
	if axis.Cross(away) < 0 {
		side = -side
	}
	return target.Add(axis.Scale(along)).Add(axis.Perp().Scale(side))
}
