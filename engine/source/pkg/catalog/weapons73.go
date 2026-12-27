package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
	"google.golang.org/protobuf/proto"
)

// The matching weapons share class, rarity, attack curve, secondary
// curve and ascension increments. Only the substat and identity change.
// https://wiki.bittopup.com/zh-CN/genshin/weapons/{15517,12517,12438}
func init() {
	for _, x := range []struct {
		key, from keys.Weapon
		id        uint32
		icon      string
		prop      model.FightPropType
		stat      float64
	}{
		{keys.Silverdawn, keys.SkywardHarp, 15517, "Bow_Ullr", model.FightPropType_FIGHT_PROP_CRITICAL_HURT, .096},
		{keys.TorrentsOfSpring, keys.SongOfBrokenPines, 12517, "Claymore_Anchor", model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, .036},
		{keys.BlazingLionfang, keys.KatsuragikiriNagamasa, 12438, "Claymore_NatlanEventVennessa", model.FightPropType_FIGHT_PROP_CHARGE_EFFICIENCY, .10},
	} {
		w := proto.Clone(WeaponMap[x.from]).(*model.WeaponData)
		w.Id, w.Key, w.ImageName = x.id, x.key.String(), "UI_EquipIcon_"+x.icon+"_Awaken"
		w.BaseStats.BaseProps[1].PropType = x.prop
		w.BaseStats.BaseProps[1].InitialValue = x.stat
		WeaponMap[x.key] = w
	}
}
