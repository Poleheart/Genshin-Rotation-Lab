package info

import "math"

// OrbitContact reports the first discrete angle on or after start where a
// moving disk crosses a target disk. Local +X starts the clockwise sweep.
// Four independent quadrant durations allow non-uniform rotation. An invalid
// orbit or a miss returns -1, including exact external tangencies.
func OrbitContact(x, y, target, orbit, reach, bearing, first, second, third, fourth, start, integerSpeed float64) float64 {
	for _, v := range [...]float64{x, y, target, orbit, reach, bearing, first, second, third, fourth, start, integerSpeed} {
		if math.IsNaN(v) || math.IsInf(v, 0) {
			return -1
		}
	}
	quarters := [4]float64{first, second, third, fourth}
	for _, t := range quarters {
		if t < 1 || t > 36000 || math.Trunc(t) != t {
			return -1
		}
	}
	if start < 0 || start > 1e9 || target < 0 || reach <= 0 || orbit <= 0 {
		return -1
	}
	start = math.Ceil(start)
	d := math.Hypot(x, y)
	r := target + reach
	// External tangency is a miss. Comparing d with the sum avoids one
	// subtraction rounding inward at the outer edge (e.g. 7.6 - 4).
	eps := 1e-12 * max(orbit, r)
	if d >= orbit+r-eps || d <= orbit-r+eps {
		return -1
	}
	if d+orbit <= r || d == 0 {
		return start
	}
	half := math.Acos(max(-1, min(1, (orbit*orbit+d*d-r*r)/(2*orbit*d)))) * 180 / math.Pi
	direction := math.Atan2(y, x)*180/math.Pi - bearing
	frame := func(a float64) float64 {
		a = math.Mod(math.Mod(a, 360)+360, 360)
		q := min(3, int(a/90))
		part := 3 - q
		prefix := 0.
		for _, n := range quarters[:part] {
			prefix += n
		}
		// The shared axis belongs to the ending quadrant, so subsequent
		// quadrants begin on the preceding inclusive boundary.
		if prefix > 0 {
			prefix--
		}
		speed := 90 / quarters[part]
		if integerSpeed != 0 && speed >= 1 {
			speed = math.Trunc(speed)
		}
		return prefix + math.Round(quarters[part]-(a-float64(q)*90)/speed)
	}
	a, b := frame(direction+half), frame(direction-half)
	period := first + second + third + fourth
	// The shared quadrant endpoints and integer speeds can reverse two
	// very close angles. Only a sweep crossing the +X seam can wrap.
	center := math.Mod(math.Mod(direction, 360)+360, 360)
	wraps := center+half >= 360 || center-half < 0
	if a > b && !wraps {
		a = frame(center)
		b = a
	}
	cur := math.Mod(start, period)
	if a <= b && cur >= a && cur <= b || a > b && (cur >= a || cur <= b) {
		return start
	}
	return start + math.Mod(a-cur+period, period)
}
