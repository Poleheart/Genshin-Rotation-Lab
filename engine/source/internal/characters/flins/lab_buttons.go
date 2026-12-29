// RotationLab extension. AGPL-3.0-or-later.
package flins

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	if c.StatusIsActive(skillKey) {
		out.MaxCharges = 1
		out.NextCharge = max(0, c.StatusDuration(spearStormCDKey))
		out.Charges = 1
		if out.NextCharge > 0 {
			out.Charges = 0
		}
	}
	if c.StatModIsActive(thunderousSymphonyKey) {
		out.BurstCost, out.BurstCD = 30, 0
	}
}
