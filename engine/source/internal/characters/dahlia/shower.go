package dahlia

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

const (
	showerDuration = 600 // estimated frames, independent of hitlag
	showerTrigger  = 1.5
	showerTick     = 6
)

// A jump in the rotation stands for a party member stepping on the shower.
func (c *char) watchShower() {
	c.Core.Events.Subscribe(event.OnCastOrigin, func(args ...any) {
		if args[1].(action.Action) != action.ActionJump || c.Core.F >= c.showerUntil {
			return
		}
		if c.Core.Combat.Player().Pos().Distance(c.showerAt) > showerTrigger {
			return
		}
		c.showerUntil = 0
		c.Core.Player.ActiveChar().AddStatus(player.JumpAssistPrefix+"dahlia", 2, false)
	}, "dahlia-shower")
}

func (c *char) placeShower(ai info.AttackInfo, bounce bool, aim int) {
	c.showerSerial++
	id := c.showerSerial
	pl := c.Core.Combat.Player()
	switch {
	case aim > 0:
		c.showerAt = info.CalcOffsetPoint(pl.Pos(), info.Point{Y: float64(aim) / 100}, pl.Direction())
	case bounce:
		c.showerAt = pl.Pos()
	default:
		c.showerAt = c.Core.Combat.PrimaryTarget().Pos()
	}
	c.showerUntil = c.Core.F + showerDuration
	if bounce {
		return
	}

	var sample func()
	sample = func() {
		if id != c.showerSerial || c.Core.F >= c.showerUntil {
			return
		}
		zone := combat.NewCircleHit(c.Core.Combat.Player(), c.showerAt, nil, showerTrigger)
		if len(c.Core.Combat.EnemiesWithinArea(zone, nil)) == 0 {
			c.Core.Tasks.Add(sample, showerTick)
			return
		}
		c.showerUntil = 0
		explosion := combat.NewCircleHit(c.Core.Combat.Player(), c.showerAt, nil, 3)
		c.Core.QueueAttack(ai, explosion, 0, 0, c.particleCB)
	}
	sample()
}
