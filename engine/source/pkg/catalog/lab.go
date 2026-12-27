// RotationLab limited combat models, base stats from genshin-db. AGPL-3.0-or-later.
package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
)

func init() {
	CharacterMap[keys.Lohen] = &model.AvatarData{
		Id: 10000129, SubId: 12901, Key: "lohen", Rarity: model.QualityType_QUALITY_ORANGE, Body: model.BodyType_BODY_BOY,
		Region: model.AssocType_ASSOC_TYPE_MONDSTADT, Element: model.ElementType_Ice, WeaponClass: model.WeaponType_WEAPON_POLE,
		Stats: &model.AvatarStatsData{BaseHp: 1000.986, BaseAtk: 26.8128, BaseDef: 61.0266,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S5, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S5, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S5,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 858.255}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 22.987871}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 52.326}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1468.0677}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 39.32136}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 89.505}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.096}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2281.1514}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 61.099342}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 139.077}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2890.964}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 77.43283}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 176.256}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3500.7769}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 93.76632}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 213.435}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.288}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 4110.59}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 110.09981}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 250.614}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.384}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11291, Skill: 11292, Burst: 11295, BurstEnergyCost: 60}}
	CharacterMap[keys.Mitya] = &model.AvatarData{
		Id: 10000136, SubId: 13601, Key: "mitya", Rarity: model.QualityType_QUALITY_ORANGE, Body: model.BodyType_BODY_BOY,
		Region: model.AssocType_ASSOC_TYPE_SNEZHNAYA_STAR, Element: model.ElementType_Electric, WeaponClass: model.WeaponType_WEAPON_CATALYST,
		Stats: &model.AvatarStatsData{BaseHp: 905.654, BaseAtk: 20.482, BaseDef: 61.6249,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S5, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S5, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S5,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 776.5164}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 17.56018}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 52.839}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1328.2517}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 30.03715}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 90.3825}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.096}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2063.899}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 46.67311}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 140.4405}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2615.6343}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 59.15008}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 177.984}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.192}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3167.3696}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 71.62705}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 215.5275}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.288}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3719.105}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 84.10402}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 253.071}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL_HURT, Value: 0.384}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11361, Skill: 11362, Burst: 11365, BurstEnergyCost: 60}}
	CharacterMap[keys.Valeriy] = &model.AvatarData{
		Id: 10000137, SubId: 13701, Key: "valeriy", Rarity: model.QualityType_QUALITY_PURPLE, Body: model.BodyType_BODY_MALE,
		Region: model.AssocType_ASSOC_TYPE_SNEZHNAYA, Element: model.ElementType_Electric, WeaponClass: model.WeaponType_WEAPON_SWORD_ONE_HAND,
		Stats: &model.AvatarStatsData{BaseHp: 838.8477, BaseAtk: 21.3696, BaseDef: 58.94175,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S4, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S4, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S4,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 626.6622}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 15.96456}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 44.0325}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1071.9221}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 27.3078}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 75.31875}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.06}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1665.6022}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 42.43212}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 117.03375}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.12}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2110.862}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 53.77536}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 148.32}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.12}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2556.122}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 65.1186}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 179.60625}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.18}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3001.382}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 76.46184}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 210.8925}, {PropType: model.FightPropType_FIGHT_PROP_ATTACK_PERCENT, Value: 0.24}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11371, Skill: 11372, Burst: 11375, BurstEnergyCost: 60}}
	CharacterMap[keys.Vesna] = &model.AvatarData{
		Id: 10000143, SubId: 14301, Key: "vesna", Rarity: model.QualityType_QUALITY_ORANGE, Body: model.BodyType_BODY_GIRL,
		Region: model.AssocType_ASSOC_TYPE_SNEZHNAYA_STAR, Element: model.ElementType_Wind, WeaponClass: model.WeaponType_WEAPON_SWORD_ONE_HAND,
		Stats: &model.AvatarStatsData{BaseHp: 1032.4456, BaseAtk: 27.5576, BaseDef: 56.8385,
			HpCurve: model.GrowCurveType_GROW_CURVE_HP_S5, AtkCurve: model.GrowCurveType_GROW_CURVE_ATTACK_S5, DefCruve: model.GrowCurveType_GROW_CURVE_HP_S5,
			PromoData: []*model.PromotionData{
				{MaxLevel: 20, AddProps: []*model.PromotionAddProp{}},
				{MaxLevel: 40, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 885.2287}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 23.626425}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 48.735}}},
				{MaxLevel: 50, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 1514.207}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 40.41362}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 83.3625}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL, Value: 0.048}}},
				{MaxLevel: 60, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2352.8447}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 62.796547}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 129.5325}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL, Value: 0.096}}},
				{MaxLevel: 70, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 2981.823}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 79.58374}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 164.16}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL, Value: 0.096}}},
				{MaxLevel: 80, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 3610.8013}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 96.37094}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 198.7875}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL, Value: 0.144}}},
				{MaxLevel: 90, AddProps: []*model.PromotionAddProp{{PropType: model.FightPropType_FIGHT_PROP_BASE_HP, Value: 4239.78}, {PropType: model.FightPropType_FIGHT_PROP_BASE_ATTACK, Value: 113.158134}, {PropType: model.FightPropType_FIGHT_PROP_BASE_DEFENSE, Value: 233.415}, {PropType: model.FightPropType_FIGHT_PROP_CRITICAL, Value: 0.192}}},
			}}, SkillDetails: &model.AvatarSkillsData{Attack: 11431, Skill: 11432, Burst: 11435, BurstEnergyCost: 60}}
}
