package shortcut

import "github.com/genshinsim/gcsim/pkg/core/keys"

func init() {
	for _, key := range []keys.Weapon{keys.Silverdawn, keys.TorrentsOfSpring, keys.BlazingLionfang} {
		WeaponNameToKey[key.String()] = key
	}
}
