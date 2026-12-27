package combat

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var gadgetLimits []int

func init() {
	gadgetLimits = make([]int, info.EndGadgetTyp)
	gadgetLimits[info.GadgetTypDendroCore] = 5
	gadgetLimits[info.GadgetTypTest] = 2
	gadgetLimits[info.GadgetTypLeaLotus] = 1
	gadgetLimits[info.GadgetTypYueguiThrowing] = 2
	gadgetLimits[info.GadgetTypYueguiJumping] = 3
	gadgetLimits[info.GadgetTypSourcewaterDropletHydroTrav] = 12
	gadgetLimits[info.GadgetTypSourcewaterDropletNeuv] = 12
	gadgetLimits[info.GadgetTypSourcewaterDropletSigewinne] = 12
	gadgetLimits[info.GadgetTypCrystallizeShard] = 3
}

func (h *Handler) RemoveGadget(key info.TargetKey) {
	h.ReplaceGadget(key, nil)
}

func (h *Handler) AddGadget(t info.Gadget) {
	// Per-plan caps never mutate the shared table, including concurrent samples.
	limit := gadgetLimits[t.GadgetTyp()]
	switch t.GadgetTyp() {
	case info.GadgetTypDendroCore:
		limit = h.Elements.Count("core", "limit", limit)
	case info.GadgetTypCrystallizeShard:
		limit = h.Elements.Count("crystal", "limit", limit)
	}
	if limit > 0 {
		// should kill oldest one if > limit
		f := math.MaxInt
		oldest := -1
		count := 0
		for i, v := range h.gadgets {
			if v == nil || v.GadgetTyp() != t.GadgetTyp() {
				continue
			}
			count++
			if v.Src() < f {
				f = v.Src()
				oldest = i
			}
		}
		if count == limit {
			h.gadgets[oldest].Kill()
		}
	}
	h.gadgets = append(h.gadgets, t)
	t.SetKey(h.nextkey())
	if h.Events == nil || !t.GadgetTyp().TargetableByAbilities() {
		return
	}
	// A body can still be receiving its initial aura, attack snapshot and
	// timers. Deliver this frame after the creator finishes its actions.
	ready := func() {
		if t.IsAlive() {
			h.Events.Emit(event.OnAbilityTargetAdded, t)
		}
	}
	if h.Tasks != nil {
		h.Tasks.Add(ready, 0)
	} else {
		ready()
	}
}

func (h *Handler) ReplaceGadget(key info.TargetKey, t info.Gadget) {
	// do nothing if not found
	for i, v := range h.gadgets {
		if v != nil && v.Key() == key {
			h.gadgets[i] = t
		}
	}
}

func (h *Handler) Gadget(i int) info.Gadget {
	return h.gadgets[i]
}

func (h *Handler) Gadgets() []info.Gadget {
	return h.gadgets
}

func (h *Handler) GadgetCount() int {
	count := 0
	for _, v := range h.gadgets {
		if v != nil {
			count++
		}
	}

	return count
}
