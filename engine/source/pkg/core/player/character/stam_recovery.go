package character

// Holds only suppress natural regeneration while the owner is on the field.
// They never rewrite the last actual expense or block a direct stamina grant.
func (c *CharWrapper) HoldStaminaRecovery(source string, hold bool) {
	if !hold {
		delete(c.stamRecoveryHolds, source)
		return
	}
	if c.stamRecoveryHolds == nil {
		c.stamRecoveryHolds = make(map[string]struct{})
	}
	c.stamRecoveryHolds[source] = struct{}{}
}

func (c *CharWrapper) StaminaRecoveryHeld() bool {
	return len(c.stamRecoveryHolds) > 0
}
