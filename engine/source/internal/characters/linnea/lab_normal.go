// RotationLab extension. AGPL-3.0-or-later.
package linnea

// Use the actual replacement of the attack button while this state lasts.
func (c *char) LabNormalPreview() (int, int) {
	if c.StatusDuration(skillRecastKey) > 0 {
		return c.recastCount + 1, 4
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
