// RotationLab extension. AGPL-3.0-or-later.
package raiden

func (c *char) LabResolve() float64 { return c.stacks }

func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "isshin":
		return c.StatusDuration(BurstKey), nil
	case "spent":
		return c.stacksConsumed, nil
	case "restores":
		return c.restoreCount, nil
	case "reductions":
		return c.c6Count, nil
	}
	return c.Character.Condition(fields)
}
