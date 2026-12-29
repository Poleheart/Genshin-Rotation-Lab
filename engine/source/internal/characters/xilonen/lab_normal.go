// RotationLab extension. AGPL-3.0-or-later.
package xilonen

// Use the actual replacement of the attack button while this state lasts.
func (c *char) LabNormalPreview() (int, int) {
	if !c.canUseNightsoul() && c.nightsoulState.HasBlessing() {
		return 1, normalHitNum
	}
	return c.NormalCounter + 1, c.NormalHitNum
}
