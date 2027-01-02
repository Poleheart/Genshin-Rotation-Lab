package blueprint

import (
	"fmt"
	"regexp"
	"strconv"
	"strings"

	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/catalog"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/shortcut"
	"google.golang.org/protobuf/proto"
)

// A native copy retains its factory. A blank avatar uses only generic combat
// primitives, with per-action executable graphs compiled by the desktop editor.
type Avatar struct {
	Traits                                     map[string]*CharacterSpec
	TraitSlots                                 []TraitSlot
	Promotion                                  [][]float64
	Growth, Body, Region                       string
	ID                                         string
	Name, Base, El, Type, Asc                  string
	Version, Revision, Stars, Charges, Normals int
	PoiseClass                                 character.PoiseClass `json:"poiseClass,omitempty"`
	EffectIdentity                             string               `json:"effectIdentity,omitempty"`
	ParticleDelay                              *int                 `json:"particleDelay,omitempty"`
	Energy, Stamina, BaseEM                    float64
	Curve                                      [][]float64
	Moves                                      map[string]Move
}
type Move struct {
	Pending                        bool `json:"pending,omitempty"`
	Name, Element                  string
	Frames, Hit, CD                int
	Ratio, Growth, Units, Recovery float64
	Graph                          *CharacterSpec
}

var actorPattern = regexp.MustCompile("^labactor[0-9a-f]{32}$")
var levels = []int{1, 20, 40, 50, 60, 70, 80, 90, 95, 100}
var actorElements = map[string]model.ElementType{
	"pyro": model.ElementType_Fire, "hydro": model.ElementType_Water, "cryo": model.ElementType_Ice,
	"electro": model.ElementType_Electric, "dendro": model.ElementType_Grass, "anemo": model.ElementType_Wind, "geo": model.ElementType_Rock,
}
var actorAsc = map[string]model.FightPropType{
	"hp%": model.FightPropType_FIGHT_PROP_HP_PERCENT, "atk%": model.FightPropType_FIGHT_PROP_ATTACK_PERCENT,
	"def%": model.FightPropType_FIGHT_PROP_DEFENSE_PERCENT, "er": model.FightPropType_FIGHT_PROP_CHARGE_EFFICIENCY,
	"em": model.FightPropType_FIGHT_PROP_ELEMENT_MASTERY, "cr": model.FightPropType_FIGHT_PROP_CRITICAL, "cd": model.FightPropType_FIGHT_PROP_CRITICAL_HURT,
	"heal":     model.FightPropType_FIGHT_PROP_HEAL_ADD,
	"pyro%":    model.FightPropType_FIGHT_PROP_FIRE_ADD_HURT,
	"cryo%":    model.FightPropType_FIGHT_PROP_ICE_ADD_HURT,
	"hydro%":   model.FightPropType_FIGHT_PROP_WATER_ADD_HURT,
	"electro%": model.FightPropType_FIGHT_PROP_ELEC_ADD_HURT,
	"dendro%":  model.FightPropType_FIGHT_PROP_GRASS_ADD_HURT,
	"geo%":     model.FightPropType_FIGHT_PROP_ROCK_ADD_HURT,
	"anemo%":   model.FightPropType_FIGHT_PROP_WIND_ADD_HURT,
	"phys%":    model.FightPropType_FIGHT_PROP_PHYSICAL_ADD_HURT,
}

// effectIdentity is a label for passive conditions, never a character factory.
// Early exported Traveler graphs only recorded the player's region and body.
func (a Avatar) effectKey() (keys.Char, error) {
	id := a.EffectIdentity
	if id == "self" {
		return keys.NoChar, nil
	}
	if id == "" && a.Region == "ASSOC_TYPE_MAINACTOR" && a.Type == "SWORD_ONE_HAND" {
		switch a.Body {
		case "BODY_BOY":
			id = "aether" + a.El
		case "BODY_GIRL":
			id = "lumine" + a.El
		}
	}
	if id == "" {
		return keys.NoChar, nil
	}
	k, err := keys.CharString(id)
	if err != nil || k == keys.NoChar || k >= keys.LabActor1 || k.String() != id || catalog.CharacterMap[k] == nil {
		return keys.NoChar, fmt.Errorf("未知的效果判定身份 %q", id)
	}
	return k, nil
}

func (a Avatar) weaponClass() model.WeaponType {
	return model.WeaponType(model.WeaponType_value["WEAPON_"+a.Type])
}
func (a Avatar) slots() []string {
	slots := []string{"charge", "skill", "burst", "low_plunge", "high_plunge"}
	for i := 1; i <= a.Normals; i++ {
		slots = append(slots, "attack"+strconv.Itoa(i))
	}
	for _, key := range []string{"dash", "aim", "walk", "jump"} {
		if _, ok := a.Moves[key]; ok {
			slots = append(slots, key)
		}
	}
	return slots
}
func validateAvatars(list []Avatar) error {
	if len(list) > 4 {
		return fmt.Errorf("最多同时注册四名角色")
	}
	seen := map[string]bool{}
	for _, a := range list {
		if !actorPattern.MatchString(a.ID) || a.Version != 1 || a.Revision < 1 || seen[a.ID] || a.Name == "" || actorElements[a.El] == 0 || a.weaponClass() == 0 {
			return fmt.Errorf("自定义角色 %s 编号、版本、元素或武器类型无效", a.Name)
		}
		seen[a.ID] = true
		if err := a.validateSlots(); err != nil {
			return fmt.Errorf("%s: %w", a.Name, err)
		}
		if a.PoiseClass != character.PoiseByWeapon && (a.Base != "" || a.PoiseClass != character.PoiseMelee && a.PoiseClass != character.PoiseRanged) {
			return fmt.Errorf("%s 韧性类型无效或原型角色不支持覆盖", a.Name)
		}
		if _, err := a.effectKey(); err != nil {
			return fmt.Errorf("%s: %w", a.Name, err)
		}
		if a.Base != "" && a.EffectIdentity != "" {
			return fmt.Errorf("%s 原型角色不可覆盖效果判定身份", a.Name)
		}
		if a.Base != "" {
			key, err := keys.CharString(a.Base)
			ref := catalog.CharacterMap[key]
			if err != nil || key >= keys.LabActor1 || ref == nil || core.NewCharFuncMap[key] == nil || ref.Element != actorElements[a.El] || ref.WeaponClass != a.weaponClass() {
				return fmt.Errorf("%s 缺少原型或类型不一致 %s", a.Name, a.Base)
			}
			continue
		}
		if a.ParticleDelay != nil && (*a.ParticleDelay < 0 || *a.ParticleDelay > maxActionFrames) {
			return fmt.Errorf("%s 微粒默认飞行帧数超出范围", a.Name)
		}
		_, ok := actorAsc[a.Asc]
		if !ok || len(a.Curve) != len(levels) || a.Stars < 4 || a.Stars > 5 || a.Charges < 1 || a.Charges > 9 || a.Energy < 0 || a.Energy > 200 || a.Stamina < 0 || a.Stamina > 240 || a.Normals < 1 || a.Normals > 6 {
			return fmt.Errorf("%s 基础属性无效", a.Name)
		}
		for i, row := range a.Curve {
			if len(row) != 4 || row[0] <= 0 || row[1] <= 0 || row[2] <= 0 || row[3] < 0 {
				return fmt.Errorf("%s 等级 %d 成长数据无效", a.Name, levels[i])
			}
			for _, v := range row {
				if v > 1e7 {
					return fmt.Errorf("%s 成长数值过大", a.Name)
				}
			}
		}
		if err := a.validateGrowth(); err != nil {
			return err
		}
		shared := map[string]Variable{}
		traitKeys := a.traitKeys()
		for key, trait := range a.Traits {
			if !contains(traitKeys, key) || trait == nil {
				return fmt.Errorf("无效天赋 %s", key)
			}
		}
		for _, key := range append(a.slots(), traitKeys...) {
			if contains(traitKeys, key) {
				if t := a.Traits[key]; t != nil {
					if t.Realm != nil {
						return fmt.Errorf("%s · 独占境界只能绑定元素爆发", key)
					}
					if t.Motion != nil || len(t.Timeline) != 0 {
						return fmt.Errorf("天赋无需动作控制 %s", key)
					}
					if err := validateCharacter(t); err != nil {
						return fmt.Errorf("%s %s: %w", a.Name, key, err)
					}
					for _, v := range t.Variables {
						if v.Shared {
							if old, ok := shared[v.ID]; ok && old != v || v.PerCast || v.Max < 1 || v.Max > 100000000 || v.Initial < 0 || v.Initial > v.Max {
								return fmt.Errorf("共享变量 %s 无效或声明不一致", v.ID)
							}
							shared[v.ID] = v
						}
					}
				}
				continue
			}
			m, ok := a.Moves[key]
			if !ok || m.Name == "" || m.Frames < 2 || m.Frames > 3600 || m.Hit < 0 || m.Hit >= m.Frames || m.CD < 0 || m.CD > 36000 || m.Recovery < 0 || m.Recovery > 200 || m.Units < 0 || m.Units > 4 || m.Ratio < 0 || m.Ratio > 1e6 || m.Growth < 0 || m.Growth > 1e6 || (actorElements[m.Element] == 0 && m.Element != "physical") {
				return fmt.Errorf("%s 动作 %s 参数无效", a.Name, key)
			}
			if (key == "dash" || key == "aim" || key == "walk" || key == "jump") && m.Graph == nil {
				return fmt.Errorf("%s · %s 缺少可选动作图", a.Name, key)
			}
			if m.Graph != nil {
				if m.Graph.Realm != nil && key != "burst" {
					return fmt.Errorf("%s · 独占境界只能绑定元素爆发", key)
				}
				if m.Graph.Motion != nil && m.Graph.Motion.Channel && key != "charge" {
					return fmt.Errorf("仅重击支持持续段数")
				}
				for _, v := range m.Graph.Variables {
					if !v.Shared {
						continue
					}
					if v.PerCast || v.Max < 1 || v.Max > 100000000 || v.Initial < 0 || v.Initial > v.Max || contains([]string{"decode", "fagio", "casting", "shots", "maxBeams"}, v.ID) {
						return fmt.Errorf("%s 共享变量 %s 范围或作用域无效", a.Name, v.ID)
					}
					if old, ok := shared[v.ID]; ok && old != v {
						return fmt.Errorf("%s 共享变量 %s 的初值、上限、精度或显示设置不一致", a.Name, v.ID)
					}
					shared[v.ID] = v
				}
				if motion := m.Graph.Motion; key != "charge" && key != "dash" && motion != nil && (motion.Inputs.has("stamina") || motion.Inputs.has("staminaNeed")) {
					return fmt.Errorf("%s %s 不能设置体力消耗", a.Name, key)
				}
				if key != "dash" && key != "walk" && key != "jump" && m.Graph.Motion != nil && m.Graph.Motion.Inputs.has("defaultMove") {
					return fmt.Errorf("%s %s 只有冲刺、行走和跳跃可以切回通用动作", a.Name, key)
				}
				if key != "dash" && m.Graph.Motion != nil && m.Graph.Motion.Inputs.has("dashCostDelay") {
					return fmt.Errorf("%s %s 不能设置冲刺体力扣除帧", a.Name, key)
				}
				if key != "dash" && m.Graph.Motion != nil && m.Graph.Motion.Inputs.has("ignoreDashCD") {
					return fmt.Errorf("%s %s 不能设置连续冲刺冷却", a.Name, key)
				}
				if motion := m.Graph.Motion; motion != nil {
					if key != "charge" && motion.Inputs.has("chargePass") {
						return fmt.Errorf("%s %s 仅重击可设置直接重击条件", a.Name, key)
					}
					if !strings.HasPrefix(key, "attack") && (motion.Inputs.has("normalAsSkill") || motion.Inputs.has("normalAsCharge")) {
						return fmt.Errorf("%s %s 仅普通攻击可改用重击或战技动作状态", a.Name, key)
					}
					if motion.Inputs.has("nextNormal") {
						if !strings.HasPrefix(key, "attack") {
							return fmt.Errorf("%s %s 仅普通攻击可设置下一段", a.Name, key)
						}
						if v := motion.Inputs["nextNormal"].Const; v != nil && *v > float64(a.Normals) {
							return fmt.Errorf("%s %s 下次普攻段超出已有 %d 段", a.Name, key, a.Normals)
						}
					}
					if key != "attack1" && (motion.Inputs.has("hintNormal") || motion.Inputs.has("hintCount")) {
						return fmt.Errorf("%s %s 连段提示仅从普通攻击第一段读取", a.Name, key)
					}
					if key != "attack1" && motion.Inputs.has("keepNormal") {
						return fmt.Errorf("%s %s 保留普攻段数条件仅从第一段读取", a.Name, key)
					}
					if motion.Inputs.has("minimumNormal") {
						if key != "attack1" {
							return fmt.Errorf("%s %s 本次普攻最低段仅从第一段读取", a.Name, key)
						}
						if v := motion.Inputs["minimumNormal"].Const; v != nil && *v > float64(a.Normals) {
							return fmt.Errorf("%s 最低普攻段超出已有 %d 段", a.Name, a.Normals)
						}
					}
					if key != "attack1" && (motion.Inputs.has("supportA") || motion.Inputs.has("supportB")) {
						return fmt.Errorf("协同攻击起始延迟仅从普通攻击第一段读取")
					}
					if key != "burst" && (motion.Inputs.has("burstReady") || motion.Inputs.has("burstFollowup") || motion.Inputs.has("burstAsPlunge") || motion.Inputs.has("energyCost")) {
						return fmt.Errorf("%s %s 不能设置爆发资源条件", a.Name, key)
					}
					if key != "skill" && motion.Inputs.has("skillToggle") {
						return fmt.Errorf("%s %s 仅战技可设置「仅切换形态」", a.Name, key)
					}
					if key != "skill" && (motion.Inputs.has("entrySkill") || motion.Inputs.has("swapSkill")) {
						return fmt.Errorf("%s %s 不能设置入场战技", a.Name, key)
					}
					if key != "skill" && motion.Inputs.has("initialCharges") {
						return fmt.Errorf("%s %s 不能设置战技初始次数", a.Name, key)
					}
					if key != "skill" && key != "burst" && motion.Inputs.has("cooldown") {
						return fmt.Errorf("%s %s 不能设置本次冷却", a.Name, key)
					}
				}
				if motion := m.Graph.Motion; key != "skill" && motion != nil && motion.Inputs.has("followup") {
					return fmt.Errorf("%s %s 不能设置战技接续条件", a.Name, key)
				}
				if err := validateCharacter(m.Graph); err != nil {
					return fmt.Errorf("%s %s: %w", a.Name, key, err)
				}
			}
		}
	}
	return nil
}

func installAvatars(list []Avatar) error {
	for i, a := range list {
		k := keys.LabActor1 + keys.Char(i)
		if _, exists := shortcut.CharNameToKey[a.ID]; exists || core.NewCharFuncMap[k] != nil {
			return fmt.Errorf("角色编号冲突 %s", a.ID)
		}
	}
	for i, a := range list {
		key := keys.BindLabActor(i, a.ID)
		shortcut.CharNameToKey[a.ID] = key
		if a.Base != "" {
			parent, _ := keys.CharString(a.Base)
			data := proto.Clone(catalog.CharacterMap[parent]).(*model.AvatarData)
			data.Key = a.ID
			catalog.CharacterMap[key] = data
			factory := core.NewCharFuncMap[parent]
			core.RegisterCharFunc(key, func(c *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
				w.EffectIdentity = parent
				w.HookScope = "copy/" + a.ID + "/"
				return c.Events.Scoped(w.HookScope, func() error { return factory(c, w, p) })
			})
			continue
		}
		catalog.CharacterMap[key] = a.data(i)
		core.RegisterCharFunc(key, a.spawn)
	}
	return nil
}

// Level growth and ascension are independent. Level 20/20 and 20/40
// share base values but receive different promotion bonuses.
func (a Avatar) data(slot int) *model.AvatarData {
	curve := func(col int) model.GrowCurveType {
		if a.Growth == "four" || a.Growth == "five" {
			// applyGrowth uses the shared standard curves for all three stats.
			return 0
		}
		k := model.GrowCurveType(-100 - slot*3 - col)
		values := make([]float64, 100)
		for i := 1; i < len(levels); i++ {
			lo, hi := levels[i-1], levels[i]
			for lv := lo; lv <= hi; lv++ {
				x := a.Curve[i-1][col]
				values[lv-1] = x + (a.Curve[i][col]-x)*float64(lv-lo)/float64(hi-lo)
			}
		}
		catalog.GrowCurve[k] = values
		return k
	}
	st := &model.AvatarStatsData{ElementMastery: a.BaseEM, BaseHp: 1, BaseAtk: 1, BaseDef: 1, HpCurve: curve(0), AtkCurve: curve(1), DefCruve: curve(2)}
	for i, cap := range levels[1:8] {
		bonus := a.Curve[i+1][3]
		if a.Asc != "em" {
			bonus /= 100
		}
		st.PromoData = append(st.PromoData, &model.PromotionData{MaxLevel: uint32(cap), AddProps: []*model.PromotionAddProp{{PropType: actorAsc[a.Asc], Value: bonus}}})
	}
	data := &model.AvatarData{Id: uint32(900000001 + slot), Key: a.ID, Rarity: model.QualityType(a.Stars), Body: model.BodyType_BODY_BOY, Element: actorElements[a.El], WeaponClass: a.weaponClass(), Stats: st}
	a.applyGrowth(data)
	return data
}

type customActor struct {
	bus *resourceBus
	*tmpl.Character
	def              Avatar
	startArgs        map[string]int
	graphs           map[string]*abilityOverride
	labSlots         []string
	resources        map[string]*sharedCell
	samplingFollowup bool
	samplingSupport  bool
	blockSource      action.Action
	blockNext        [action.EndActionType]bool
}

// MobileChannel reads the compiled charge, not the display name of a replica.
// Early replicas predate party effect identities.
func (a *customActor) MobileChannel() bool {
	if g := a.def.Moves["charge"].Graph; g != nil {
		for _, rule := range g.Rules {
			for _, step := range rule.Do {
				if shot := step.Launch; shot != nil && shot.Damage.Beam && shot.ICD == "beam" {
					return true
				}
			}
		}
	}
	return false
}

func (a Avatar) spawn(c *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	k, err := a.effectKey()
	if err != nil {
		return err
	}
	w.PoiseClass = a.PoiseClass
	w.EffectIdentity = k
	actor := &customActor{Character: tmpl.NewWithWrapper(c, w), def: a, startArgs: p.Params, graphs: map[string]*abilityOverride{}}
	w.Character = actor
	if a.ParticleDelay != nil {
		w.ParticleDelay = *a.ParticleDelay
	}
	actor.EnergyMax = a.Energy
	actor.NormalHitNum = a.Normals
	actor.SkillCon, actor.BurstCon = 0, 0 // constellations are explicitly bound; no implicit talent boosts
	actor.SetNumCharges(action.ActionSkill, a.Charges)
	actor.declareTeamTraits()
	return nil
}
func (a *customActor) LabActorResources() map[string]float64 {
	if len(a.resources) == 0 && len(a.graphs) == 0 && a.NightsoulPool == nil {
		return nil
	}
	values := make(map[string]float64, len(a.resources))
	if ns := a.NightsoulPool; ns != nil {
		values["夜魂值"] = ns.Points()
		values["夜魂值上限"] = ns.Limit()
		values["夜魂加持"] = num(ns.HasBlessing())
	}
	for k, p := range a.resources {
		if !p.hidden {
			values["资源 · "+k] = p.value
		}
	}
	// Only the set and order of move slots are static. Read the live clocks
	// on every frame, including transitions during a command.
	if a.labSlots == nil {
		a.labSlots = a.def.slots()
	}
	for _, slot := range a.labSlots {
		if o := a.graphs[slot]; o != nil && o.clock != nil && !o.clock.finished {
			c := o.clock
			values["施放经过帧"] = float64(o.c.F - c.created)
			values["播放头"] = float64(c.cursor)
			for _, e := range c.active {
				values["状态 · "+e.Name] = float64(c.cursor - e.Frame + 1)
			}
		}
	}
	if a.bus != nil {
		for _, g := range a.bus.graphs {
			for _, r := range g.spec.Reads {
				if r.Targets == nil && r.Label == "" {
					values[r.Name] = g.eval(r.Value)
				}
			}
		}
	}
	if len(values) == 0 {
		return nil
	}
	return values
}

func (o *abilityOverride) LabActorResources() map[string]float64 {
	if a, ok := o.Character.(*customActor); ok {
		return a.LabActorResources()
	}
	return nil
}

func (a *customActor) Init() error {
	a.resources = map[string]*sharedCell{}
	bus := &resourceBus{}
	a.bus = bus
	// Iterate in a stable order even if several graphs subscribe to the same event.
	traitKeys := a.def.traitKeys()
	for _, slot := range append(a.def.slots(), traitKeys...) {
		m := a.def.Moves[slot]
		if contains(traitKeys, slot) {
			if !a.enabled(slot) {
				continue
			}
			m = Move{Name: slot, Graph: a.def.Traits[slot]}
		}
		if m.Graph == nil {
			continue
		}
		o := &abilityOverride{actor: a, Character: a, c: a.Core, owner: a.CharWrapper, spec: m.Graph, name: m.Name, ability: slot,
			impact: &impactState{applications: make(map[seriesKey]auraSeries)}}
		o.reset()
		o.bus = bus
		o.bindEndpoint()
		bus.graphs = append(bus.graphs, o)
		if o.shared == nil {
			o.shared = make(map[string]*sharedCell)
		}
		for _, v := range o.spec.Variables {
			if !v.Shared {
				continue
			}
			if a.resources[v.ID] == nil {
				a.resources[v.ID] = &sharedCell{value: float64(v.Initial), real: v.Real, hidden: v.Hidden}
			}
			o.shared[v.ID] = a.resources[v.ID]
		}
		o.bindInterrupts()
		a.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
			if args[0].(int) == a.Index() {
				o.lifecycle("swap")
			}
		}, fmt.Sprintf("avatar-swap-%d-%s", a.Index(), slot))
		a.graphs[slot] = o
	}
	for _, o := range bus.graphs {
		o.lifecycle("init")
		o.startGlobal()
	}
	a.initialCharges()
	a.bindActorEvents()
	return nil
}

// Cost previews can run several times before a move commits. Keep the
// previous cast's parameters intact and never enter the command graph.
func (a *customActor) motionInput(slot, port string, p map[string]int, fallback, limit float64) float64 {
	if o := a.graphs[slot]; o != nil && o.spec.Motion != nil && o.spec.Motion.Inputs.has(port) {
		previous := o.inputs
		o.inputs = p
		defer func() { o.inputs = previous }()
		v := sampledInputs{p: o.port, node: o.spec.Motion.Node, inputs: o.spec.Motion.Inputs}
		return v.get(port, fallback, 0, limit, false)
	}
	return fallback
}

// A hold can require a minimum stamina reserve while spending nothing
// until the input is held. The player applies discounts exactly as it
// does for other actors, after resolving these base amounts.
func (a *customActor) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	cost := a.ActionStam(k, p)
	spec := action.StaminaSpec{Consume: cost, Requirement: cost, Timing: action.StaminaConsumeOnExec}
	if k == action.ActionDash {
		spec.Timing = action.StaminaConsumeByAbility
	}
	if k == action.ActionCharge || k == action.ActionDash && !a.defaultMove("dash", p) {
		spec.Requirement = max(cost, a.motionInput(k.String(), "staminaNeed", p, cost, 240))
	}
	return spec
}
func (a *customActor) ActionStam(k action.Action, p map[string]int) float64 {
	switch k {
	case action.ActionCharge:
		return a.motionInput("charge", "stamina", p, a.def.Stamina, 240)
	case action.ActionDash:
		if a.defaultMove("dash", p) {
			return a.Character.ActionStam(k, p)
		}
		return a.motionInput("dash", "stamina", p, a.Character.ActionStam(k, p), 240)
	}
	return a.Character.ActionStam(k, p)
}

// No custom movement slot means the standard body- and airborne-aware
// movement is used. A wired input can select that path at action entry.
func (a *customActor) defaultMove(slot string, p map[string]int) bool {
	o := a.graphs[slot]
	if o == nil {
		return true
	}
	if m := o.spec.Motion; m != nil && m.Inputs.has("defaultMove") {
		prev := o.inputs
		o.inputs = p
		defer func() { o.inputs = prev }()
		v := sampledInputs{p: o.port, node: m.Node, inputs: m.Inputs}
		return v.flag("defaultMove", false)
	}
	return false
}

func (a *customActor) Jump(p map[string]int) (action.Info, error) {
	if a.defaultMove("jump", p) {
		return a.Character.Jump(p)
	}
	return a.perform(p, "jump", action.JumpState, attacks.AttackTagNone, a.TalentLvlAttack()), nil
}
func (a *customActor) Dash(p map[string]int) (action.Info, error) {
	if a.defaultMove("dash", p) {
		return a.Character.Dash(p)
	}
	if a.motionInput("dash", "ignoreDashCD", p, 0, 1) == 0 {
		a.ApplyDashCD()
	}
	// A cost-free form can end during the dash. Do not schedule an
	// ordinary debit just because stamina costs return before its end.
	if a.ActionStam(action.ActionDash, p) > 0 {
		o := a.graphs["dash"]
		if o.spec.Motion == nil || !o.spec.Motion.Inputs.has("dashCostDelay") {
			a.QueueDashStaminaConsumption(p)
		} else {
			pay := func() {
				if amount := a.Core.Player.AbilStaminaSpec(a.Index(), action.ActionDash, p).Consume; amount > 0 {
					a.Core.Player.UseStam(amount, action.ActionDash)
				}
			}
			if delay := o.motionFrame(p, "dashCostDelay", 0, 3600); delay > 0 {
				a.Core.Tasks.Add(pay, delay)
			} else if a.Core.GraphErr == nil {
				pay()
			}
		}
	}
	return a.perform(p, "dash", action.DashState, attacks.AttackTagNone, a.TalentLvlAttack()), nil
}
func (a *customActor) Aimed(p map[string]int) (action.Info, error) {
	if a.graphs["aim"] == nil {
		return a.Character.Aimed(p)
	}
	return a.perform(p, "aim", action.AimState, attacks.AttackTagExtra, a.TalentLvlAttack()), nil
}
func (a *customActor) pendingMove(slot string) error {
	m := a.def.Moves[slot]
	if m.Pending && m.Graph == nil {
		return fmt.Errorf("「%s」的动作「%s」尚未搭建，请先在角色工坊挂载技能图或设置基础动作参数", a.def.Name, m.Name)
	}
	return nil
}
func (a *customActor) advanceCombo(next int) {
	if next > 0 {
		a.NormalCounter = next - 1
		return
	}
	a.AdvanceNormalIndex()
}

// Sample at reset time, even on a non-attack action or on idle timeout.
// The first normal is the single owner of combo-wide policies.
func (a *customActor) ResetNormalCounter() {
	o := a.graphs["attack1"]
	if o != nil && o.port != nil && o.motionFrame(nil, "keepNormal", 0, 1) != 0 {
		return
	}
	a.Character.ResetNormalCounter()
}

// Resolve the optional floor after any preceding hit has finished. Reading
// readiness or editing the graph must never advance the actual combo.
func (a *customActor) normalIndex(p map[string]int) int {
	o := a.graphs["attack1"]
	if o == nil || o.port == nil {
		return a.NormalCounter
	}
	return max(a.NormalCounter, o.motionFrame(p, "minimumNormal", 0, a.def.Normals)-1)
}

func (a *customActor) Attack(p map[string]int) (action.Info, error) {
	index := a.normalIndex(p)
	if err := a.pendingMove("attack" + strconv.Itoa(index+1)); err != nil {
		return action.Info{}, err
	}
	a.NormalCounter = index
	a.notify("preAttack", p)
	if a.LabOrigin != nil && !a.normalHints().has("hintNormal") && a.LabOrigin.Swing.Max >= a.NormalCounter+1 {
		a.LabOrigin.Swing.Index = a.NormalCounter + 1
	}
	return a.perform(p, "attack"+strconv.Itoa(a.NormalCounter+1), action.NormalAttackState, attacks.AttackTagNormal, a.TalentLvlAttack()), nil
}
func (a *customActor) Walk(p map[string]int) (action.Info, error) {
	if p[info.ParamReturnOrigin] == 1 || a.defaultMove("walk", p) {
		return a.Character.Walk(p)
	}
	return a.perform(p, "walk", action.WalkState, attacks.AttackTagNone, a.TalentLvlAttack()), nil
}
func (a *customActor) ChargeAttack(p map[string]int) (action.Info, error) {
	if err := a.pendingMove("charge"); err != nil {
		return action.Info{}, err
	}
	a.notify("preCharge", p)
	o := a.graphs["charge"]
	if o != nil && o.spec.Motion != nil && o.spec.Motion.Channel {
		act, err := o.channel(p)
		if err == nil {
			o.armBreak(&act)
		}
		return act, err
	}
	act := a.perform(p, "charge", action.ChargeAttackState, attacks.AttackTagExtra, a.TalentLvlAttack())
	if o != nil {
		o.armBreak(&act)
	}
	return act, nil
}
func (a *customActor) LowPlungeAttack(p map[string]int) (action.Info, error) {
	if err := a.pendingMove("low_plunge"); err != nil {
		return action.Info{}, err
	}
	if o := a.graphs["low_plunge"]; o != nil && o.spec.Motion != nil && o.spec.Motion.RequireAir {
		defer a.Core.Player.SetAirborne(player.Grounded)
		if a.Core.Player.Airborne() != player.AirborneXianyun && o.motionFrame(p, "airPass", 0, 1) == 0 {
			return action.Info{}, fmt.Errorf("下落攻击需要先腾空")
		}
	}
	return a.perform(p, "low_plunge", action.PlungeAttackState, attacks.AttackTagPlunge, a.TalentLvlAttack()), nil
}
func (a *customActor) HighPlungeAttack(p map[string]int) (action.Info, error) {
	if err := a.pendingMove("high_plunge"); err != nil {
		return action.Info{}, err
	}
	if o := a.graphs["high_plunge"]; o != nil && o.spec.Motion != nil && o.spec.Motion.RequireAir {
		defer a.Core.Player.SetAirborne(player.Grounded)
		if a.Core.Player.Airborne() != player.AirborneXianyun && o.motionFrame(p, "airPass", 0, 1) == 0 {
			return action.Info{}, fmt.Errorf("下落攻击需要先腾空")
		}
	}
	return a.perform(p, "high_plunge", action.PlungeAttackState, attacks.AttackTagPlunge, a.TalentLvlAttack()), nil
}

// SwapSkill is a pure preview, called again on commit. Only a manual
// portrait input can enter this branch. The target is one-based to match
// object IDs and zero when no portrait is being previewed.
func (a *customActor) SwapSkill(target int) (map[string]int, bool) {
	o := a.graphs["skill"]
	if target < 0 || target >= len(a.Core.Player.Chars()) || target == a.Index() || o == nil || o.port == nil || o.spec.Motion == nil || !o.spec.Motion.Inputs.has("swapSkill") {
		return nil, false
	}
	p := map[string]int{":swapTarget": target + 1}
	if o.motionFrame(p, "swapSkill", 0, 1) == 0 || a.Core.GraphErr != nil {
		return nil, false
	}
	return p, true
}

// EntrySkill is sampled exactly once by the player after a completed swap.
// It uses the skill graph as an independent entry animation. It neither
// consumes the normal skill charge nor modifies the manual skill cooldown.
func (a *customActor) EntrySkill(manual bool) func() action.Info {
	o := a.graphs["skill"]
	if o == nil || o.spec.Motion == nil || o.port == nil || !o.spec.Motion.Inputs.has("entrySkill") {
		return nil
	}
	p := map[string]int{":entrySkill": 1}
	if manual {
		p[":entryManual"] = 1
	}
	if o.motionFrame(p, "entrySkill", 0, 1) == 0 || a.Core.GraphErr != nil {
		return nil
	}
	return func() action.Info {
		return a.perform(p, "skill", action.SkillState, attacks.AttackTagElementalArt, a.TalentLvlSkill())
	}
}

func (a *customActor) LabSkillToggle(p map[string]int) bool {
	return a.graphs["skill"].motionFrame(p, "skillToggle", 0, 1) == 1
}

func (a *customActor) Skill(p map[string]int) (action.Info, error) {
	if p[":entrySkill"] != 0 || p[":entryManual"] != 0 {
		return action.Info{}, fmt.Errorf("入场上下文不能作为动作参数设置")
	}
	if err := a.pendingMove("skill"); err != nil {
		return action.Info{}, err
	}
	follow, _ := a.skillFollowup(p)
	if p[":skillToggle"] == 0 {
		for _, slot := range a.def.slots() {
			if o := a.graphs[slot]; o != nil {
				o.onSkill()
			}
		}
		a.notify("preSkill", p)
	}
	if cd := a.def.Moves["skill"].CD; a.hasParallelCD() || !follow && a.Character.Charges(action.ActionSkill) > 0 {
		a.actionCooldown("skill", action.ActionSkill, cd, p)
	}
	return a.perform(p, "skill", action.SkillState, attacks.AttackTagElementalArt, a.TalentLvlSkill()), nil
}
func (a *customActor) Burst(p map[string]int) (action.Info, error) {
	if err := a.pendingMove("burst"); err != nil {
		return action.Info{}, err
	}
	cost, follow, valid := a.burstPayment(p)
	if !valid {
		return action.Info{}, fmt.Errorf("元素爆发消耗或接续条件无效")
	}
	a.notify("preBurst", p)
	delay := 0
	if o := a.graphs["burst"]; o != nil && o.spec.Motion != nil {
		delay = o.motionFrame(p, "energyAt", o.spec.Motion.EnergyDelay, 3600)
	}
	if o := a.graphs["burst"]; o == nil || o.spec.Realm == nil || o.spec.Realm.Resource == "" {
		a.ConsumeEnergyPartial(delay, cost)
	}
	if cd := a.def.Moves["burst"].CD; !follow && a.Charges(action.ActionBurst) > 0 {
		a.actionCooldown("burst", action.ActionBurst, cd, p)
	}
	return a.perform(p, "burst", action.BurstState, attacks.AttackTagElementalBurst, a.TalentLvlBurst()), nil
}
func (a *customActor) perform(p map[string]int, slot string, state action.AnimationState, tag attacks.AttackTag, level int) action.Info {
	m := a.def.Moves[slot]
	a.blockNext = [action.EndActionType]bool{}
	next := 0
	if state == action.NormalAttackState {
		// Use the value sampled at entry. A later hit, another actor or a
		// reset of the normal chain cannot retroactively change this branch.
		defer func() { a.advanceCombo(next) }()
	}
	result := action.Info{State: state, Frames: func(action.Action) int { return m.Frames }, AnimationLength: m.Frames, CanQueueAfter: m.Hit}
	if m.Recovery > 0 {
		a.AddEnergy(m.Name, m.Recovery)
	}
	if o := a.graphs[slot]; o != nil {
		settings := o.sampleMotion(&m, p)
		if state == action.NormalAttackState && a.LabOrigin != nil {
			defer o.beginNormalRelay(settings != nil && settings.normalAsSkill)()
		}
		result.AnimationLength = m.Frames
		result.OnRemoved = o.beginMove(m, p)
		if settings != nil {
			if len(settings.blocked) > 0 {
				a.blockSource = action.StringToAction(slot)
				if state == action.NormalAttackState {
					a.blockSource = action.ActionAttack
				}
				for _, k := range settings.blocked {
					a.blockNext[k] = true
				}
			}
			next = settings.nextNormal
			if (settings.normalAsSkill || settings.actionState == action.SkillState) && state == action.NormalAttackState && next == 0 {
				next = a.NormalCounter + 1
			}
			a.setMotion(&result, settings, m.Frames)
			o.liveRecovery(&result, settings, m.Frames)
		}
		if clock := o.clock; clock != nil {
			result.Frames = clock.frames
			result.AnimationLength = clock.total
			result.CanQueueAfter = clock.queue
		}
		return result
	}
	ai := info.AttackInfo{ActorIndex: a.Index(), Abil: m.Name, AttackTag: tag, Element: abilityElement(m.Element),
		Mult: (m.Ratio + float64(level)*m.Growth) / 100, Durability: info.Durability(25 * m.Units)}
	if m.Element == "physical" {
		ai.Durability = 0
	}
	if tag == attacks.AttackTagNormal {
		ai.ICDTag = attacks.ICDTagNormalAttack
		ai.ICDGroup = attacks.ICDGroupDefault
	}
	a.Core.QueueAttack(ai, combat.NewCircleHit(a.Core.Combat.Player(), a.Core.Combat.PrimaryTarget(), nil, 1), m.Hit, m.Hit)
	return result
}

func (o *abilityOverride) beginMove(m Move, p map[string]int) func(action.AnimationState) {
	if o.vars["casting"] != 0 {
		if o.impact != nil && o.c.Flags.LogDebug && o.impact.labRequest > 0 && o.c.LabRequest > 0 {
			// Same move recast replaces its script, not a user cancellation.
			o.c.LabRecasts = append(o.c.LabRecasts, o.impact.labRequest)
		}
		o.finish(true)
	}
	o.frames = false
	if _, ok := p["frames"]; ok {
		o.frames = true
	}
	o.src++
	o.generation++
	if o.port != nil && o.port.bus.aid != nil {
		o.port.ticket = o.port.bus.aid.active[o.owner.Index()]
	}
	if o.tape() != nil {
		o.castInputs(p)
	}
	o.beginVariables()
	o.localWrite("casting", 1, o.spec.Addr, "施放开始")
	o.localWrite("shots", 0, o.spec.Addr, "施放开始")
	src := o.src
	o.first, o.end, o.length = o.c.F+m.Hit, o.c.F+m.Frames-1, m.Frames
	o.impact = &impactState{applications: o.impact.applications, cast: o.impact.cast}
	o.impact.begin()
	o.impact.labRequest = o.c.LabRequest
	o.impact.labNormal = o.owner.LabOrigin
	clock := o.prepareClock(m, p)
	o.enterRealm()
	o.lifecycle("begin")
	o.scheduleCues()
	if clock != nil {
		o.end = o.c.F + clock.limit - 1
	}
	o.startTimeline(src)
	if o.src != src {
		return func(action.AnimationState) {}
	}
	start := func() {
		if o.src == src {
			o.active = true
			o.enterMode(false, src, 0)
		}
	}
	if m.Hit == 0 {
		start()
	} else {
		o.c.Tasks.Add(start, m.Hit)
	}
	finish := func() {
		if o.src == src {
			o.finish(o.c.F <= o.end)
		}
	}
	if clock == nil {
		o.c.Tasks.Add(func() {
			if o.c.F > o.end {
				finish()
			}
		}, m.Frames)
	}
	return func(action.AnimationState) { finish() }
}
