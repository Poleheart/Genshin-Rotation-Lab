package kachina

import (
	"github.com/genshinsim/gcsim/internal/template/polearm"
	"github.com/genshinsim/gcsim/pkg/core/action"
)

func (c *char) LowPlungeAttack(p map[string]int) (action.Info, error) {
	return polearm.LowPlunge(c.Core, c.CharWrapper, p, 0, !(c.mounted && c.nightsoulState.HasBlessing()))
}
