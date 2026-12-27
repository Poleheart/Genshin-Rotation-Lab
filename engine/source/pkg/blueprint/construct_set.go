package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/construct"
)

// Constructs are positional references, not damageable targets. A replacement
// may reuse a native key, so retain identity by the concrete construct, and
// never hand an old graph ID to another instance.
type constructRef struct {
	unit   construct.Construct
	serial int
	bus    *signalBus
}

func (r *constructRef) present() bool {
	if r == nil || r.bus == nil || r.bus.c.Constructs == nil {
		return false
	}
	live, _ := r.bus.c.Constructs.ConstructsByType(r.unit.Type())
	for _, v := range live {
		if v == r.unit {
			return true
		}
	}
	return false
}

func (b *signalBus) structures() []object {
	if b.c.Constructs == nil {
		return nil
	}
	_, all := b.c.Constructs.ConstructsByType(construct.GeoConstructInvalid)
	found := make([]object, 0, len(all))
	retained := make([]*constructRef, 0, len(all))
	for _, v := range all {
		var ref *constructRef
		for _, old := range b.structuresLive {
			if old.unit == v {
				ref = old
				break
			}
		}
		if ref == nil {
			b.structureSerial++
			ref = &constructRef{unit: v, serial: b.structureSerial, bus: b}
		}
		retained = append(retained, ref)
		found = append(found, object{u: ref})
	}
	b.structuresLive = retained
	return found
}
