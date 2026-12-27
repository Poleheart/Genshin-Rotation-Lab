// Package vacuum provides the native reference for horizontal pull fields.
// Distance and field strength are authored as ordinary arithmetic in blueprints.
package vacuum

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"math"
)

type Field struct {
	Radius, Inner, Strength, Attenuation float64
	Reversed, StormEye                   bool
}

// Step uses the pulling vacuum field displacement equation. It stops at the
// inner radius and never overshoots it, even for small targets near the rim.
// https://www.hoyodex.com/wiki/genshin-impact/pushing-vacuum-field
func (p Field) Step(d float64, weight int) float64 {
	if weight <= 0 || p.Strength <= 0 || d <= p.Inner || d > p.Radius || p.Radius <= 0 {
		return 0
	}
	u := d / p.Radius
	if p.Reversed {
		u = 1 - u
	}
	m := float64(max(50, weight-14))
	return min(d-p.Inner, math.Exp(-.5*p.Attenuation*u)*5000*p.Strength/(m*m*60))
}

// UpTo applies a constant field to objects at or under the given weight.
// Zero means no upper bound. Fixed objects are always ignored by Start.
func (p Field) UpTo(limit int) func(int, int) Field {
	return func(_, weight int) Field {
		if limit > 0 && weight > limit {
			return Field{}
		}
		return p
	}
}

func Fixed(p info.Point) func(int) info.Point { return func(int) info.Point { return p } }

// Start advances on the world clock. Both the anchor and the selection are
// evaluated anew on each tick so entry, exit and changing force work in flight.
func Start(c *core.Core, first, count int, center func(int) info.Point, force func(int, int) Field) {
	if count <= 0 {
		return
	}
	i := 0
	var tick func()
	tick = func() {
		i++
		origin := center(i)
		apply := func(t info.Target) {
			w := combat.PullWeight(t)
			if w <= 0 || !t.IsAlive() {
				return
			}
			shape := force(i, w)
			if shape.StormEye && combat.VortexWeight(t) == 0 {
				return
			}
			length := shape.Step(origin.Distance(t.Pos()), w)
			if length > 0 {
				c.Combat.PullToward(t, origin, length)
			}
		}
		for _, t := range c.Combat.Enemies() {
			apply(t)
		}
		for _, t := range c.Combat.Gadgets() {
			apply(t)
		}
		if i < count {
			c.Tasks.Add(tick, 1)
		}
	}
	if first > 0 {
		c.Tasks.Add(tick, first)
	} else {
		tick()
	}
}
