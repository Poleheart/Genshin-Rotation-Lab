package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
	"google.golang.org/protobuf/proto"
)

// Both use the 44.3358 / ATTACK_304 curve and the same six ascension
// increments as Tome. Clone first so neither changes the original weapon.
func init() {
	for _, data := range []struct {
		k    keys.Weapon
		id   uint32
		icon string
	}{
		{keys.WhirlingHymn, 14524, "Bludnye"}, {keys.StarsealedEdict, 14525, "Chernaya"},
	} {
		w := proto.Clone(WeaponMap[keys.TomeOfTheEternalFlow]).(*model.WeaponData)
		w.Id = data.id
		w.Key = data.k.String()
		w.ImageName = "UI_EquipIcon_Catalyst_" + data.icon + "_Awaken"
		if data.k == keys.WhirlingHymn {
			w.BaseStats.BaseProps[1].PropType = model.FightPropType_FIGHT_PROP_HP_PERCENT
			w.BaseStats.BaseProps[1].InitialValue = 0.144
		}
		WeaponMap[data.k] = w
	}
}
