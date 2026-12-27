package character

import "github.com/genshinsim/gcsim/pkg/modifier"

// A public name normally means "first application wins". A sharing source
// may replace a previous sharing source, but cannot evict a private status.
type sharedClaim interface {
	LabStatusClaim
	LabSupersede() bool
}

func (c *CharWrapper) replaceLabClaim(key string) bool {
	old := c.labClaims[key]
	if old == nil || old.LabRemaining() == 0 {
		return true
	}
	share, ok := old.(sharedClaim)
	if !ok || !share.LabSupersede() {
		return false
	}
	// Removal callbacks may have installed a successor.
	return c.labClaimTime(key) == 0
}

func (c *CharWrapper) ReplaceSharedStatus(key string) bool {
	if i, ok := modifier.FindCheckExpiry(&c.mods, key, *c.f); ok {
		typed, ok := c.mods[i].(interface{ SharesSlot() bool })
		if !ok || !typed.SharesSlot() {
			return false
		}
		c.deleteMod(key)
	}
	return c.replaceLabClaim(key)
}

// RefreshSharedStatus preserves the first grant's magnitude, owner and clock.
// Setting a new duration is not permission to overwrite a private status.
func (c *CharWrapper) RefreshSharedStatus(key string, duration int) bool {
	if key == "" || duration <= 0 {
		return false
	}
	if i, ok := modifier.FindCheckExpiry(&c.mods, key, *c.f); ok {
		m := c.mods[i]
		typed, ok := m.(interface{ SharesSlot() bool })
		if !ok || !typed.SharesSlot() || m.Expiry() < 0 {
			return false
		}
		m.Extend(m.Key(), c.log, c.Index(), duration-(m.Expiry()-*c.f))
		return true
	}
	current, ok := c.labClaims[key].(interface{ LabRefresh(int) bool })
	return ok && current.LabRefresh(duration)
}
