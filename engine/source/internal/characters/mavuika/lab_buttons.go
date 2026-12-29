// RotationLab extension. AGPL-3.0-or-later.
package mavuika

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	out.Resource, out.Value, out.Limit, out.BurstCost = "战意", c.fightingSpirit, maxFightingSpirit, 100
}
