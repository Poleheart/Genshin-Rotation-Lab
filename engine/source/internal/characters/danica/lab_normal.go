// RotationLab extension. AGPL-3.0-or-later.
package danica

// Follow the counter actually read by Attack, including stance-specific steps.
func (c *char) LabNormalPreview() (int, int) {
	if c.anchored() && c.mode == cleaner {
		return max(c.NormalCounter, min(c.sweeps, 3)) + 1, c.NormalHitNum
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
