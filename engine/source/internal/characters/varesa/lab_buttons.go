// RotationLab extension. AGPL-3.0-or-later.
package varesa

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	if c.StatusIsActive(apexState) {
		out.BurstCost, out.BurstCD = kablamCost, 0
	}
}
