// RotationLab extension. AGPL-3.0-or-later.
package anastasya

import (
	"github.com/genshinsim/gcsim/pkg/core/info"
	"math/bits"
)

// The default tap resolves a C6 follow-up first. On a normal release only
// previously sealed teammates count; a smaller team cannot produce three.
func (c *char) LabButtons(out *info.ButtonState) {
	c.Character.LabButtons(out)
	if !c.special() {
		return
	}
	out.SkillName, out.NextCharge = "裁灭", 0
	out.Charges, out.MaxCharges = 0, 0
	if c.flag(c.releaseUntil) && c.available != 0 && c.verdict < 3 {
		out.Charges = min(3-c.verdict, bits.OnesCount8(c.available))
		out.MaxCharges = out.Charges + c.verdict
	}
	if c.c6Glory && c.flag(c.c6SelfEnd) {
		out.SkillName = "额外裁灭"
		out.Charges++
		out.MaxCharges++
	}
}
