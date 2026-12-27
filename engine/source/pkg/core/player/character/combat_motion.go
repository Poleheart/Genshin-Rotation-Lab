package character

import "github.com/genshinsim/gcsim/pkg/core/attributes"

// MovementScale converts an unmodified combat displacement to metres.
// Timings, teleports and explicit measured distances are not speed-scaled.
func (c *CharWrapper) MovementScale() float64 {
	return max(0, 1+c.Stat(attributes.MoveSpeed))
}
