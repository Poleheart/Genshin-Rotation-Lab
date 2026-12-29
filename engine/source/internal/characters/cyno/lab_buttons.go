// RotationLab extension. AGPL-3.0-or-later.
package cyno

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	if c.StatusIsActive(burstKey) {
		c.Character.LabAlternateSkill(out)
	}
}
