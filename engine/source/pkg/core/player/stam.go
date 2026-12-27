package player

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/glog"
)

type StamPercentModFunc func(action.Action) (float64, bool)

type stamPercentMod struct {
	Key    string
	Group  string
	Actor  int
	Amount StamPercentModFunc
	Expiry int
	Event  glog.Event
}

func (h *Handler) StamPercentMod(a action.Action) float64 {
	return h.stamPercentFor(h.Active(), a)
}

func (h *Handler) stamPercentFor(actor int, a action.Action) float64 {
	n := 0
	amt := 0.0
	// Only grouped reductions compete. Evaluate them after checking the
	// recipient and action, so a benched or expired modifier cannot win.
	var groups map[string]float64
	for _, mod := range h.stamPercentMods {
		if mod.Expiry > *h.F || mod.Expiry == -1 {
			if mod.Actor >= 0 && mod.Actor != actor {
				h.stamPercentMods[n] = mod
				n++
				continue
			}
			x, done := mod.Amount(a)
			if mod.Group != "" && x != 0 {
				if groups == nil {
					groups = make(map[string]float64)
				}
				if old, ok := groups[mod.Group]; !ok || x < old {
					groups[mod.Group] = x
					amt += x - old
				}
			} else {
				amt += x
			}
			if !done {
				h.stamPercentMods[n] = mod
				n++
			}
		}
	}
	h.stamPercentMods = h.stamPercentMods[:n]
	return amt
}

func (h *Handler) StamPercentModIsActive(key string) bool {
	ind := -1
	for i, v := range h.stamPercentMods {
		if v.Key == key {
			ind = i
		}
	}
	// mod doesnt exist
	if ind == -1 {
		return false
	}
	// check expiry
	if h.stamPercentMods[ind].Expiry <= *h.F && h.stamPercentMods[ind].Expiry > -1 {
		return false
	}
	return true
}

// TODO: not sure if this is affected by hitlag?
func (h *Handler) AddStamPercentMod(key string, dur int, f StamPercentModFunc) {
	h.AddGroupedStamPercentMod(-1, key, key, dur, f)
}

// A negative receiver keeps legacy team-wide behavior. Actor-specific entries
// survive swapping out, but never reduce the next character's cost.
func (h *Handler) AddActorStamPercentMod(actor int, key string, dur int, f StamPercentModFunc) {
	h.AddGroupedStamPercentMod(actor, key, "", dur, f)
}

// AddGroupedStamPercentMod retains an individual lifetime key. Contributions
// in the same nonempty group use the lowest applicable nonzero cost change.
// Native party effects identify their group by the existing refresh key.
func (h *Handler) AddGroupedStamPercentMod(actor int, key, group string, dur int, f StamPercentModFunc) {
	mod := stamPercentMod{
		Group:  group,
		Actor:  actor,
		Key:    key,
		Expiry: *h.F + dur,
		Amount: f,
	}
	if dur < 0 {
		mod.Expiry = -1
	}
	ind := -1
	for i, v := range h.stamPercentMods {
		if v.Key == mod.Key {
			ind = i
		}
	}

	// if does not exist, make new and add
	if ind == -1 {
		mod.Event = h.Log.NewEvent("stam mod added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
		mod.Event.SetEnded(mod.Expiry)
		h.stamPercentMods = append(h.stamPercentMods, mod)
		return
	}

	// otherwise check not expired
	if h.stamPercentMods[ind].Expiry > *h.F || h.stamPercentMods[ind].Expiry == -1 {
		h.Log.NewEvent(
			"stam mod refreshed", glog.LogStatusEvent, -1,
		).
			Write("overwrite", true).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)

		mod.Event = h.stamPercentMods[ind].Event
	} else {
		// if expired overide the event
		mod.Event = h.Log.NewEvent("stam mod added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
	}
	mod.Event.SetEnded(mod.Expiry)
	h.stamPercentMods[ind] = mod
}

func (h *Handler) RemoveStamPercentMod(key string) {
	for i, mod := range h.stamPercentMods {
		if mod.Key == key {
			mod.Event.SetEnded(*h.F)
			copy(h.stamPercentMods[i:], h.stamPercentMods[i+1:])
			h.stamPercentMods[len(h.stamPercentMods)-1] = stamPercentMod{}
			h.stamPercentMods = h.stamPercentMods[:len(h.stamPercentMods)-1]
			return
		}
	}
}
