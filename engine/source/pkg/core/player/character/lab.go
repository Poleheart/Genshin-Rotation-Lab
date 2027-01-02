// RotationLab extension. AGPL-3.0-or-later.
package character

// LabMods returns registered, unexpired effects. Conditions can still apply.
func (c *CharWrapper) LabMods() map[string]int {
	return c.LabModsInto(nil)
}

// LabModsInto reuses a private scratch map. Never pass an earlier frame's
// published modifiers, as delayed observers may still retain them.
func (c *CharWrapper) LabModsInto(v map[string]int) map[string]int {
	if v == nil {
		v = make(map[string]int, len(c.mods))
	} else {
		clear(v)
	}
	for _, m := range c.mods {
		end := m.Expiry()
		if end == -1 || end > *c.f {
			v[m.Key()] = end
		}
	}
	return v
}

// Called only when a debug frame includes a changed effect dictionary.
// A fresh copy keeps earlier frames stable after refresh, removal or recast.
func (c *CharWrapper) LabModTitles(mods map[string]int) map[string]string {
	var labels map[string]string
	for _, m := range c.mods {
		if _, visible := mods[m.Key()]; !visible {
			continue
		}
		named, ok := m.(interface{ LabCaption() string })
		if !ok || named.LabCaption() == "" {
			continue
		}
		if labels == nil {
			labels = make(map[string]string)
		}
		labels[m.Key()] = named.LabCaption()
	}
	return labels
}

// LabStatusClaim exposes the lifetime of a blueprint effect under an optional
// public name. The modifier itself retains its instance key. The receiver,
// rather than the effect source, owns this index.
type LabStatusClaim interface {
	LabRemaining() int
}

func (c *CharWrapper) ClaimLabStatus(key string, claim LabStatusClaim) {
	if c.labClaims == nil {
		c.labClaims = make(map[string]LabStatusClaim)
	}
	c.labClaims[key] = claim
}
func (c *CharWrapper) ReleaseLabStatus(key string, claim LabStatusClaim) {
	if c.labClaims[key] == claim {
		delete(c.labClaims, key)
	}
}
func (c *CharWrapper) labClaimTime(key string) int {
	if active := c.labClaims[key]; active != nil {
		return active.LabRemaining()
	}
	return 0
}
