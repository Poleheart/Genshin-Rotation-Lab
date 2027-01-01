package blueprint

import "github.com/genshinsim/gcsim/pkg/core/info"

// Keep the graph formula and native collision checks on the same clock.
func orbitContact(x, y, target, orbit, reach, bearing, first, second, third, fourth, start, integerSpeed float64) float64 {
	return info.OrbitContact(x, y, target, orbit, reach, bearing, first, second, third, fourth, start, integerSpeed)
}
