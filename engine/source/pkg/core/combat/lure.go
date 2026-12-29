// RotationLab extension. AGPL-3.0-or-later.
package combat

import "github.com/genshinsim/gcsim/pkg/core/info"

// LureRegistry holds stationary skills which have no combat body. Physical
// gadgets and Geo constructs retain their own authoritative registration.
// No task, collision, damage target, RNG or dependency on the spatial tape.
type LureRegistry struct {
	Enabled bool
	fixed   []Lure
	serial  int
}
type Lure struct {
	Name                   string
	Pos                    info.Point
	Owner, Key, Start, End int // [Start,End)
}

// A replacement does not retire its predecessor until it materialises.
func (r *LureRegistry) Register(owner int, name string, pos info.Point, now, delay, duration int) {
	if !r.Enabled || duration < 1 {
		return
	}
	start := now + delay
	next := r.fixed[:0]
	for _, v := range r.fixed {
		if v.Owner == owner && v.Name == name {
			v.End = min(v.End, start)
		}
		if v.End > now && v.End > v.Start {
			next = append(next, v)
		}
	}
	r.serial++
	r.fixed = append(next, Lure{name, pos, owner, r.serial, start, start + duration})
}

func (r *LureRegistry) Visit(f int, fn func(Lure)) {
	for _, v := range r.fixed {
		if f >= v.Start && f < v.End {
			fn(v)
		}
	}
}
