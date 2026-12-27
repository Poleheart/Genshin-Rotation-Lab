package shortcut

import "github.com/genshinsim/gcsim/pkg/core/keys"

func init() {
	for _, key := range []keys.Weapon{keys.LabBlueprint} {
		WeaponNameToKey[key.String()] = key
	}
	for _, key := range []keys.Set{keys.LabBlueprintSet} {
		SetNameToKey[key.String()] = key
	}
}
