// RotationLab extension. AGPL-3.0-or-later.
package core

import "math"

type teamField struct {
	flag  string
	actor bool
	real  bool
}

func (c *Core) shareField(name, flag string, actor, real bool) {
	if c.teamSlots == nil {
		c.teamSlots = make(map[string]teamField)
	}
	c.teamSlots[name] = teamField{flag, actor, real}
}

// Native character slots are zero-based. Blueprints reserve zero for an
// empty object, so the public representation is one-based.
func (c *Core) ShareTeamSlot(name, flag string) { c.shareField(name, flag, true, false) }

// Only explicitly exported numeric fields are visible to a team variable.
func (c *Core) ShareTeamValue(name, flag string, real bool) { c.shareField(name, flag, false, real) }
func (c *Core) HasTeamField(name string, real bool) bool {
	f, ok := c.teamSlots[name]
	return ok && f.real == real
}

func (c *Core) LabTeamSlot(name string) (float64, bool) {
	f, ok := c.teamSlots[name]
	if !ok {
		return 0, false
	}
	v := c.Flags.Custom[f.flag]
	if f.actor {
		v++
	}
	return v, true
}
func (c *Core) SetLabTeamSlot(name string, value float64) {
	f, ok := c.teamSlots[name]
	if !ok || math.IsNaN(value) || math.IsInf(value, 0) || (!f.real && value != math.Trunc(value)) {
		return
	}
	if f.actor {
		if value < 0 || value > 4 {
			return
		}
		value--
	}
	c.Flags.Custom[f.flag] = value
}
