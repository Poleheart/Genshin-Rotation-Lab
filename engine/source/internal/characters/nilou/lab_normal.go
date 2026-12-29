// RotationLab extension. AGPL-3.0-or-later.
package nilou

// Use the actual replacement of the attack button while this state lasts.
func (c *char) LabNormalPreview() (int, int) {
	if c.StatusIsActive(pirouetteStatus) || c.StatusIsActive(lunarPrayerStatus) {
		return c.Tag(skillStep) + 1, 3
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
