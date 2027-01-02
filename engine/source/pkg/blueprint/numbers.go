package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"maps"
	"math"
)

// A shared cell is also the identity used to route change notifications.
// Existing integer variables still truncate the delta before addition.
type sharedCell struct {
	team    *core.Core
	slot    string
	value   float64
	real    bool
	hidden  bool
	private bool
}

func (cell *sharedCell) read() float64 {
	if cell.team != nil && cell.team.HasTeamField(cell.slot, cell.real) {
		if v, ok := cell.team.LabTeamSlot(cell.slot); ok {
			return v
		}
	}
	return cell.value
}

func (o *abilityOverride) number(name string) float64 {
	if cell := o.shared[name]; cell != nil {
		return cell.read()
	}
	return float64(o.readVar(name))
}

func (o *abilityOverride) storeNumber(name string, value float64, delta bool) {
	if math.IsNaN(value) || math.IsInf(value, 0) {
		return
	}
	cell := o.shared[name]
	if cell == nil {
		v := int(value)
		if delta {
			v += o.readVar(name)
		}
		o.set(name, v)
		return
	}
	upper := float64(o.maxVar[name])
	lower := 0.
	if cell.real {
		lower = -upper
	} else {
		value = math.Trunc(value)
	}
	old := cell.read()
	if delta {
		value += old
	}
	if upper > 0 {
		value = min(upper, value)
	}
	value = max(lower, value)
	cell.value = value
	if cell.team != nil && cell.team.HasTeamField(cell.slot, cell.real) {
		cell.team.SetLabTeamSlot(cell.slot, value)
	}
	o.recordNumber(name, old, value, origin{}, "")
	if name == "元虚 · 显化次数" && value > old && o.c != nil && o.c.Combat != nil && o.c.Combat.Scene != nil {
		o.observeManifestation(o.c.Combat.Scene, int(value))
	}
	o.changed(name, old, value)
}

// The map changes once per invocation. Entries for persistent and shared
// resources stay live. Earlier projectiles, timers and cues retain the old
// invocation's entries, including writes made after they were scheduled.
func (o *abilityOverride) beginVariables() {
	var next map[string]*sharedCell
	for _, v := range o.spec.Variables {
		if !v.PerCast {
			continue
		}
		if next == nil {
			next = maps.Clone(o.shared)
			if next == nil {
				next = make(map[string]*sharedCell)
			}
		}
		old := o.number(v.ID)
		next[v.ID] = &sharedCell{value: float64(v.Initial), real: v.Real, private: true}
		o.recordNumber(v.ID, old, float64(v.Initial), v.Addr, "施放重置")
	}
	if next != nil {
		o.shared = next
	}
}
