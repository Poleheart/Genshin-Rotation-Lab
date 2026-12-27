// Combat metadata for the 7.3 release. Numeric base and promotion data:
// https://wiki.bittopup.com/zh-CN/genshin/characters/{10000149,10000147}
// https://wiki.bittopup.com/zh-CN/genshin/artifacts/{15049,15050}
package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
)

func init() {
	CharacterMap[keys.Anastasya] = &model.AvatarData{
		Id: 10000149, SubId: 14901, Key: "anastasya", Rarity: model.QualityType_QUALITY_ORANGE, Body: model.BodyType_BODY_LADY,
		Region: model.AssocType_ASSOC_TYPE_SNEZHNAYA_STAR, Element: model.ElementType_Ice, WeaponClass: model.WeaponType_WEAPON_BOW,
		Stats: &model.AvatarStatsData{BaseHp: 991.4528, BaseAtk: 27.7438, BaseDef: 60.60779,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S5, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S5, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S5,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 850.0811}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 51.9669}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 23.786062}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1454.0862}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 88.89075}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 40.686684}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.096}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2259.4263}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 138.12254}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 63.220848}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2863.4312}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 175.0464}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 80.121475}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3467.4363}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 211.97025}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 97.022095}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.288}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 4071.4412}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 248.8941}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 113.922714}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.384}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11491, Skill: 11492, Burst: 11495, BurstEnergyCost: 50}}
	CharacterMap[keys.Danica] = &model.AvatarData{
		Id: 10000147, SubId: 14701, Key: "danica", Rarity: model.QualityType_QUALITY_ORANGE, Body: model.BodyType_BODY_LADY,
		Region: model.AssocType_ASSOC_TYPE_SNEZHNAYA_STAR, Element: model.ElementType_Electric, WeaponClass: model.WeaponType_WEAPON_CLAYMORE,
		Stats: &model.AvatarStatsData{BaseHp: 1015.2858, BaseAtk: 26.2542, BaseDef: 60.4283,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S5, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S5, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S5,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 870.51575}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 51.813}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 22.508959}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1489.0402}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 88.6275}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 38.502167}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.072}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2313.7393}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 137.7135}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 59.826443}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.144}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2932.2637}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 174.528}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 75.81965}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.144}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3550.788}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 211.3425}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 91.81286}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.216}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 4169.3125}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 248.157}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 107.80606}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.288}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11471, Skill: 11472, Burst: 11475, BurstEnergyCost: 60}}
	ArtifactMap[keys.EpochalAdvent] = &model.ArtifactData{SetId: 15049, Key: "epochaladvent", ImageNames: &model.ArtifactImageData{Flower: "UI_RelicIcon_15049_4", Plume: "UI_RelicIcon_15049_2", Sands: "UI_RelicIcon_15049_5", Goblet: "UI_RelicIcon_15049_1", Circlet: "UI_RelicIcon_15049_3"}}
	ArtifactMap[keys.EmpyreanSojourn] = &model.ArtifactData{SetId: 15050, Key: "empyreansojourn", ImageNames: &model.ArtifactImageData{Flower: "UI_RelicIcon_15050_4", Plume: "UI_RelicIcon_15050_2", Sands: "UI_RelicIcon_15050_5", Goblet: "UI_RelicIcon_15050_1", Circlet: "UI_RelicIcon_15050_3"}}
}
