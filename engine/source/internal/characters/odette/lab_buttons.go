// RotationLab extension. AGPL-3.0-or-later.
package odette

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	if c.useSpecialSkill() {
		c.Character.LabAlternateSkill(out)
	}
}
