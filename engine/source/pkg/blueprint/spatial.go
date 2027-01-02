// RotationLab extension. AGPL-3.0-or-later.
package blueprint

import (
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// LabSpatial observes the committed world. In particular it must not call
// sampleArea or selectObjects again: their inputs can include random draws.
func (b *signalBus) LabSpatial(t *spatial.Tape) {
	for _, x := range b.world.slots {
		if x.cycle != nil || x.releaseGate != nil || x.group != "" || !x.alive() {
			continue
		}
		id := spatial.ObjectID(x.instance)
		p := spatial.Pose{X: x.pos.X, Y: x.pos.Y}
		kind := "summon"
		name := x.label
		if f := x.field; f != nil {
			if f.observed == nil {
				continue
			} // off-field actor has no location
			p = *f.observed
			kind = "field"
			for _, m := range f.members {
				if !m.present {
					continue
				}
				switch q := m.q; {
				case q.h != nil:
					p.Members = append(p.Members, "a"+strconv.Itoa(q.h.Index()))
				case q.t != nil:
					p.Members = append(p.Members, spatial.TargetID(q.t.Key()))
				case q.u != nil:
					p.Members = append(p.Members, t.ConstructID(q.u.unit))
				}
			}
		} else if pet := x.pet; pet != nil {
			if pet.body != nil {
				id = spatial.TargetID(pet.body.Key())
				p = spatial.Body(pet.body)
			} else if pet.pickup != nil {
				kind = "pickup"
				id = spatial.TargetID(pet.pickup.Key())
				p = spatial.Body(pet.pickup)
			}
			if pet.searchRadius > 0 {
				// Reuse the range already sampled by the graph at creation.
				// Never evaluate a selection, a random draw or hit callbacks here.
				p.Area = &spatial.Shape{Kind: "circle", X: p.X, Y: p.Y, Radius: pet.searchRadius}
			}
		}
		// With a zero offset a registered construct is the host itself.
		// Offset registrations are separate real positions.
		if c := x.construct; c != nil && c.pos == x.pos && x.field == nil && id == spatial.ObjectID(x.instance) {
			kind = "construct"
			id = t.ConstructID(c)
			p.DX, p.DY = c.direction.X, c.direction.Y
		}
		if name == "" {
			name = x.slot.key
		}
		t.Add(id, kind, name, x.slot.actor, p)
		if kind == "field" && x.slot.key == "外景之域" && x.graph != nil {
			x.graph.observeEnigmas(t, x.instance)
		}
	}
}
