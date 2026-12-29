// RotationLab extension. AGPL-3.0-or-later.
package freminet

// Use the actual replacement of the attack button while this state lasts.
func (c *char) LabNormalPreview() (int, int) {
	if c.skillStacks >= 4 && c.StatusIsActive(persTimeKey) {
		return 1, 1
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
