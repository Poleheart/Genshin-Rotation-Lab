// RotationLab extension. AGPL-3.0-or-later.
package wriothesley

import "github.com/genshinsim/gcsim/pkg/core/action"

// Follow the counter actually read by Attack, including stance-specific steps.
func (c *char) LabNormalPreview() (int, int) {
	if s := c.Core.Player.CurrentState(); c.Core.Player.Active() == c.Index() && (s == action.DashState || s == action.SkillState) {
		return c.savedNormalCounter + 1, c.NormalHitNum
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
