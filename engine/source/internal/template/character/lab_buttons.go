// RotationLab extension. AGPL-3.0-or-later.
package character

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (c *Character) LabButtons(out *info.ButtonState) {
	out.MaxCharges = 1 + c.additionalCDCharge[action.ActionSkill]
}

func (c *Character) LabAlternateSkill(out *info.ButtonState) {
	a := action.ActionSpecialSkill
	out.Charges = c.Charges(a)
	out.MaxCharges = 1 + c.additionalCDCharge[a]
	out.NextCharge = max(0, c.Cooldown(a))
}
