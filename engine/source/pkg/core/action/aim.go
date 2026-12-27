// Optional, per-cast aiming state. Clock values are relative to the actual
// start of the action, not the input request or an animation render tick.
package action

type AimWindow struct {
	Origin, Turn         float64 // world bearing and maximum deflection to either side
	Start, Full, Release int
	Radius, Angle        float64 // visual sector, independent of enemy selection
}

// Reach grows linearly from the first displayed frame. The final direction
// and reach are sampled on release, before the delayed impact.
func (a *AimWindow) Reach(frame int) float64 {
	if a == nil || frame < a.Start || frame > a.Release || a.Radius <= 0 {
		return 0
	}
	span := max(1, a.Full-a.Start+1)
	return a.Radius * float64(min(span, frame-a.Start+1)) / float64(span)
}
