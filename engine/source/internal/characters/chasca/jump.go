package chasca

import "github.com/genshinsim/gcsim/pkg/core/action"

func (c *char) Jump(p map[string]int) (action.Info, error) {
	if c.nightsoulState.HasBlessing() {
		return c.nightsoulState.Rise(p, skillCancelFrames, &c.nightsoulSrc, c.reduceNightsoulPoints), nil
	}
	return c.Character.Jump(p)
}
