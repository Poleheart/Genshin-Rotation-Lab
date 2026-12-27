package core

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// MovePlayerBySkill controls the displacement of the active character only.
// Warps set a position without reporting travel. Explicit walking, script
// positioning, distance parameters and enemy movement have their own paths.
func (c *Core) MovePlayerBySkill(to info.Point, reportDistance bool) {
	if c.Flags.DisableSkillMovement {
		return
	}
	from := c.Combat.Player().Pos()
	if from == to {
		return
	}
	c.Player.RememberSkillMove(c.Combat, from, to)
	c.Combat.SetPlayerPos(to)
	if reportDistance {
		c.Events.Emit(event.OnMovement, from.Distance(to))
	}
}
