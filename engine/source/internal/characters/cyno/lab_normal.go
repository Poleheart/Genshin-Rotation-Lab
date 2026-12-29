// RotationLab extension. AGPL-3.0-or-later.
package cyno

// Follow the counter actually read by Attack, including stance-specific steps.
func (c *char) LabNormalPreview() (int, int) {
	if c.StatusIsActive(burstKey) {
		return c.normalBCounter + 1, burstHitNum
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
