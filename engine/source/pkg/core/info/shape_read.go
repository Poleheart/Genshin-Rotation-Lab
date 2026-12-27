// RotationLab extension. AGPL-3.0-or-later.
package info

// Sector describes the volume used by the intersection routines. A zero
// angle without radial segments is the engine's other spelling of 360°.
func (c *Circle) Sector() (direction Point, degrees float64) {
	if c.segments == nil {
		return c.dir, 360
	}
	return c.dir, c.fanAngle
}

// Axes starts at the midpoint of the near edge returned by Pos().
func (r *Rectangle) Axes() (direction Point, width, length float64) {
	return r.dir, r.w, r.h
}
