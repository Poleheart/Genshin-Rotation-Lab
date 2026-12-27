package shortcut

import "github.com/genshinsim/gcsim/pkg/core/keys"

func init() {
	for _, key := range []keys.Weapon{keys.WhirlingHymn, keys.StarsealedEdict} {
		WeaponNameToKey[key.String()] = key
	}
}
