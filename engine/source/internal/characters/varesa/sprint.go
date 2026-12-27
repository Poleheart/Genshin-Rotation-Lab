package varesa

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/action"
)

func held(p map[string]int) bool { return p["hold"] > 0 || p["sprint_frames"] > 0 }

// Twenty points last roughly three seconds on level ground. Use ninetieths
// here to apply the first constellation before rounding the final frame.
func (c *char) sprintRate() float64 {
	if c.Base.Cons >= 1 {
		return 7
	}
	return 10
}

func (c *char) sprintLength(p map[string]int) int {
	if !held(p) {
		return 0
	}
	ready := min(40, c.nightsoulState.Points()+20)
	frames := int(math.Ceil((ready*90 - 1e-6) / c.sprintRate()))
	if limit := p["sprint_frames"]; limit > 0 {
		frames = min(frames, limit)
	}
	return frames
}

// The free use belongs to Fiery Passion's tap skill only. Transitioning to
// traversal ends that state, but leaves unused points for a later plunge.
func (c *char) startSprint(length int) {
	if c.nightsoulState.HasBlessing() {
		c.clearNightsoul()
	}
	c.sprinting = true
	c.nightsoulState.EnterBlessing(c.nightsoulState.Points())
	var next func()
	next = func() {
		if !c.sprinting {
			return
		}
		cost := c.sprintRate() / 90
		if c.nightsoulState.Points() < cost+1e-8 {
			cost = c.nightsoulState.Points()
		}
		c.nightsoulState.ConsumePoints(cost)
		length--
		if length <= 0 || c.nightsoulState.Points() <= 0 {
			c.sprinting = false
			c.nightsoulState.ExitBlessing()
			return
		}
		c.QueueCharTask(next, 1)
	}
	c.QueueCharTask(next, 1)
}

func (c *char) initRushPoise() {
	pl := c.Core.Player
	pl.AddConditionalPoise(c.Index(), "varesa-onrush", .8, func() bool { return c.sprinting })
	pl.AddConditionalPoise(c.Index(), "varesa-follow", .85, func() bool {
		return !c.sprinting && (c.StatusIsActive(skillStatus) || c.StatusIsActive(apexState))
	})
	pl.AddConditionalPoise(c.Index(), "varesa-charge", 1, func() bool {
		return pl.Active() == c.Index() && pl.CurrentState() == action.ChargeAttackState
	})
	if c.Base.Cons >= 2 {
		pl.AddConditionalPoise(c.Index(), "varesa-c2-apex", 1, func() bool { return c.StatusIsActive(apexState) })
	}
}
