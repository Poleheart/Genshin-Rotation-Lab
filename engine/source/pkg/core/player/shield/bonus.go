package shield

import "github.com/genshinsim/gcsim/pkg/core/glog"

//nolint:revive // stat name should be at the front for readibility so cannot just strip Shield in the front, will be changed as part of mod rewrite someday
type ShieldBonusModFunc func() (float64, bool)

type shieldBonusMod struct {
	Key    string
	Source string
	Amount ShieldBonusModFunc
	Expiry int
	Event  glog.Event
}

// TODO: this probably should be affected by hitlag as well
func (h *Handler) ShieldBonus() float64 {
	n := 0
	amt := 0.0
	for _, mod := range h.shieldBonusMods {
		if mod.Expiry > *h.f || mod.Expiry == -1 {
			a, done := mod.Amount()
			amt += a
			if !done {
				h.shieldBonusMods[n] = mod
				n++
			}
		}
	}
	h.shieldBonusMods = h.shieldBonusMods[:n]
	return amt
}

func (h *Handler) ShieldBonusModIsActive(key string) bool {
	ind := -1
	for i, v := range h.shieldBonusMods {
		if v.Key == key {
			ind = i
		}
	}
	// mod doesnt exist
	if ind == -1 {
		return false
	}
	// check expiry
	if h.shieldBonusMods[ind].Expiry < *h.f && h.shieldBonusMods[ind].Expiry > -1 {
		return false
	}
	return true
}

func (h *Handler) AddShieldBonusMod(key string, dur int, f ShieldBonusModFunc) {
	h.addShieldBonusMod(key, key, dur, f)
}

// The public name chooses the shared slot, the source identifies the only
// binding allowed to remove the current generation. A superseded binding may
// still expire, but cannot remove its successor.
func (h *Handler) ShareShieldBonus(key, source string, dur int, f ShieldBonusModFunc) {
	h.addShieldBonusMod("shared-shield/"+key, source, dur, f)
}
func (h *Handler) addShieldBonusMod(key, source string, dur int, f ShieldBonusModFunc) {
	mod := shieldBonusMod{
		Source: source,
		Key:    key,
		Expiry: *h.f + dur,
		Amount: f,
	}
	if dur < 0 {
		mod.Expiry = -1
	}
	ind := -1
	for i, v := range h.shieldBonusMods {
		if v.Key == mod.Key {
			ind = i
		}
	}

	// if does not exist, make new and add
	if ind == -1 {
		mod.Event = h.log.NewEvent("shield bonus added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
		mod.Event.SetEnded(mod.Expiry)
		h.shieldBonusMods = append(h.shieldBonusMods, mod)
		return
	}

	// otherwise check not expired
	if h.shieldBonusMods[ind].Expiry > *h.f || h.shieldBonusMods[ind].Expiry == -1 {
		h.log.NewEvent(
			"shield bonus refreshed", glog.LogStatusEvent, -1,
		).
			Write("overwrite", true).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)

		mod.Event = h.shieldBonusMods[ind].Event
	} else {
		// if expired overide the event
		mod.Event = h.log.NewEvent("shield bonus added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
	}
	mod.Event.SetEnded(mod.Expiry)
	h.shieldBonusMods[ind] = mod
}

// RemoveShieldBonusMod ends a binding immediately, even if no shield was hit.
func (h *Handler) RemoveShieldBonusMod(key string) {
	for i, v := range h.shieldBonusMods {
		if v.Source == key {
			v.Event.SetEnded(*h.f)
			copy(h.shieldBonusMods[i:], h.shieldBonusMods[i+1:])
			h.shieldBonusMods[len(h.shieldBonusMods)-1] = shieldBonusMod{}
			h.shieldBonusMods = h.shieldBonusMods[:len(h.shieldBonusMods)-1]
			return
		}
	}
}
