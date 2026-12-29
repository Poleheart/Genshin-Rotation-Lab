// RotationLab extension. AGPL-3.0-or-later.
package skirk

import "github.com/genshinsim/gcsim/pkg/core/info"

func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	out.Resource, out.Value, out.Limit, out.BurstCost = "蛇之狡谋", c.serpentsSubtlety, maxSerpentsSubtlety, 50
	if c.StatusIsActive(skillKey) {
		out.BurstCost = 0
		out.SkillBlock = "七相一闪中"
	}
}
