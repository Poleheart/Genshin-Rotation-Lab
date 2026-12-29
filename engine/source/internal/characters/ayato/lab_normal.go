// RotationLab extension. AGPL-3.0-or-later.
package ayato

// Follow the counter actually read by Attack, including stance-specific steps.
func (c *char) LabNormalPreview() (int, int) {
	if c.StatusIsActive(skillBuffKey) {
		return c.NormalCounter + 1, c.shunsuikenCounter
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
