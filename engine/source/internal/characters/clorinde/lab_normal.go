// RotationLab extension. AGPL-3.0-or-later.
package clorinde

// Follow the counter actually read by Attack, including stance-specific steps.
func (c *char) LabNormalPreview() (int, int) {
	if c.StatusIsActive(skillStateKey) {
		return c.normalSCounter + 1, skillHitNum
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
