package blueprint

import (
	"fmt"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

// A world pickup has a single lifetime. The combat gadget is a handle for
// other consumers. It cannot expire a second time on a separate countdown.
func (x *livingObject) publishPickup() {
	if x.pet == nil || !x.pet.scenePickup {
		return
	}
	c := x.graph.c
	p := gadget.NewPickup(c, x.pos, info.GadgetTypUnknown, x.pet.class, -1)
	p.Mirrored = true
	p.OnKill = func() { x.close("dismissed") }
	x.pet.pickup = p
	c.Combat.AddGadget(p)
}

func (x *livingObject) borrowedPickup() bool {
	return x != nil && x.pet != nil && x.pet.pickup != nil && !x.pet.pickup.Mirrored
}

// Native items only participate in this iteration. No slot, lifetime task,
// or duplicate summon event is created. The only write is consumption.
func (o *abilityOverride) includePickups(items []*livingObject, class int) []*livingObject {
	if o.c.Combat != nil {
		for _, g := range o.c.Combat.Gadgets() {
			p, ok := g.(*gadget.Pickup)
			if !ok || p.Mirrored || p.Class != class || !p.IsAlive() || p.Duration == 0 {
				continue
			}
			name := fmt.Sprintf("场景拾取物 %d", p.Key())
			until := o.c.F + p.Duration
			if p.Duration < 0 {
				until = o.c.F + maxActionFrames
			}
			items = append(items, &livingObject{graph: o, label: name, slot: objectSlot{actor: -1, key: name}, instance: -1 - int(p.Key()),
				born: p.Src(), until: until, pos: p.Pos(), pet: &companionState{class: class, shareClass: true, pickup: p, program: &CompanionSpec{}}})
		}
	}
	sort.Slice(items, func(i, j int) bool {
		x, y := items[i], items[j]
		if x.born != y.born {
			return x.born < y.born
		}
		// For simultaneous spawns, the combat key is shared by both origins.
		if x.pet.pickup != nil && y.pet.pickup != nil {
			return x.pet.pickup.Key() < y.pet.pickup.Key()
		}
		if (x.pet.pickup == nil) != (y.pet.pickup == nil) {
			return x.pet.pickup == nil
		}
		return x.instance < y.instance
	})
	return items
}
