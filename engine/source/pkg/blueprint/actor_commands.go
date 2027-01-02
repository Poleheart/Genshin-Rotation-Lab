package blueprint

import (
	"fmt"
	"math"
	"slices"
	"strings"

	"github.com/genshinsim/gcsim/internal/template/crystallize"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

type Command struct {
	Targets                          *Objects
	Contributors                     *Objects `json:"contributors,omitempty"`
	Op, Key, Stat, Tag, Who, Element string
	Duration, ICD                    int
	Extra, Hitlag                    bool
	ShieldElement                    string
	FollowActive                     bool
	CastShield                       bool
	WaitRecovery                     bool `json:"waitRecovery,omitempty"`
	PublicKey                        bool `json:"publicKey,omitempty"`
}

// Stable menu indices, shared by the command and modifier inputs. Append
// after the existing values to preserve graphs that supply an ordinal.
var commandFilters = []string{
	"any", "normal", "charge", "skill", "burst", "plunge", "stellar", "stellarconduct", "stellarswirl", "beam",
	"lunarbloom", "directlunarcharged", "directlunarcrystallize", "hold", "lunarcharged", "lunarcrystallize",
	"bloom", "bountiful", "hyperbloom", "burgeon", "electrocharged", "overload", "burning", "superconduct", "aggravate",
	"untyped", "slash", "pierce", "nightsoul", "attackModified", "amped", "catalyzed", "swirl", "reactionstellarswirl",
	"swirlcryo", "swirlpyro", "swirlhydro", "swirlelectro",
	"hitphysical", "hitpyro", "hithydro", "hitcryo", "hitelectro", "hitdendro", "hitanemo", "hitgeo", "plungeImpact", "vaporize", "melt", "noImpulse",
}

var lockActions = []string{"attack", "charge", "skill", "burst", "dash", "jump", "swap", "walk", "aim", "high_plunge", "low_plunge"}
var infusionModes = []string{"any", "normal", "charge", "plunge", "normalCharge", "normalPlunge", "chargePlunge"}
var infusionTags = map[string][]attacks.AttackTag{
	"any":    {attacks.AttackTagNormal, attacks.AttackTagExtra, attacks.AttackTagPlunge},
	"normal": {attacks.AttackTagNormal}, "charge": {attacks.AttackTagExtra}, "plunge": {attacks.AttackTagPlunge},
	"normalCharge": {attacks.AttackTagNormal, attacks.AttackTagExtra},
	"normalPlunge": {attacks.AttackTagNormal, attacks.AttackTagPlunge},
	"chargePlunge": {attacks.AttackTagExtra, attacks.AttackTagPlunge},
}

func validateCommand(c *Command) error {
	if c == nil || c.Duration < 0 || c.Duration > 36000 || c.ICD < 0 || c.ICD > 36000 || !contains([]string{"", "self", "team", "active"}, c.Who) {
		return fmt.Errorf("无效指令、目标或时长")
	}
	if c.Targets != nil {
		if err := c.Targets.check(0); err != nil {
			return err
		}
	}
	if c.Op != "harmony" && c.Contributors != nil {
		return fmt.Errorf("仅月笼谐奏可指定贡献者")
	}
	switch c.Op {
	case "harmony":
		if c.Targets == nil || c.Contributors == nil {
			return fmt.Errorf("月笼谐奏需要指明敌人和贡献角色")
		}
		return c.Contributors.check(0)
	case "petrify":
		if c.Targets == nil {
			return fmt.Errorf("石化需要敌人集合")
		}
	case "resist", "defense", "enemyAtk", "removeEnemy", "markEnemy", "enemyCount":
		if c.Key == "" || c.Targets == nil || c.Op == "resist" && c.Element != "physical" && actorElements[c.Element] == 0 {
			return fmt.Errorf("敌人修正需要有效的元素、键与目标集合")
		}
	case "talent":
		if !contains([]string{"attack", "skill", "burst", "team.attack", "team.skill", "team.burst"}, c.Key) {
			return fmt.Errorf("无效的战斗天赋")
		}
	case "stat", "react", "attack", "base", "elevation":
		if (c.Op == "stat" || c.Op == "attack") && statFor(c.Stat) < 0 {
			return fmt.Errorf("无效属性 %s", c.Stat)
		}
		if c.Tag != "" && !contains(commandFilters, c.Tag) {
			return fmt.Errorf("无效伤害类型 %s", c.Tag)
		}
	case "extraHitChance":
		if c.Targets != nil || !contains(bonusReactions, c.Key) {
			return fmt.Errorf("额外命中概率仅适用于月感电、月结晶")
		}
	case "flag":
		if !isTraitFlag(c.Key) && !contains([]string{"stellarconduct", "stellarswirl", "arkhe", "moonsign", "hexerei", "lunarbloom", "lunarcharged", "lunarcrystallize", "manualPolestar"}, c.Key) {
			return fmt.Errorf("无效反应")
		}
	case "polestar":
		if c.Duration < 1 || c.Targets != nil {
			return fmt.Errorf("极星辉域以场上角色为中心，持续帧应为 1 至 36000")
		}
	case "stellarRule":
		if c.Targets != nil || !contains([]string{"pulseBonus", "vortexLevel", "swirlMultiplier"}, c.Key) {
			return fmt.Errorf("星反应参数无效")
		}
	case "dismissShield", "setShieldLife", "boostShield":
		if c.Op == "setShieldLife" && c.Duration < 1 {
			return fmt.Errorf("护盾剩余帧应为 1 至 36000")
		}
		if strings.TrimSpace(c.Key) == "" || c.Targets != nil || strings.ContainsAny(c.Key, "\r\n") {
			return fmt.Errorf("需要填写自身生成的护盾名")
		}
	case "releaseClaim":
		if strings.TrimSpace(c.Key) == "" {
			return fmt.Errorf("解除同名占用需要公开的名称")
		}
	case "memberMark", "jumpAssist":
		if !validMemberMark(c.Key) {
			return fmt.Errorf("请填写单行队员标记名")
		}
	case "status", "extend", "cancelTask":
		if c.Key == "" || c.Key == "polestar" || c.Key == "swirl" {
			return fmt.Errorf("私有状态或任务名称无效")
		}
	case "particle":
		if c.Element != "none" && actorElements[c.Element] == 0 || c.ICD > 0 && c.Key == "" {
			return fmt.Errorf("产球元素或冷却名称无效")
		}
	case "reduce", "extendCD", "reset", "useCD":
		if c.Key != "skill" && c.Key != "burst" && c.Key != "special_skill" {
			return fmt.Errorf("请选择战技、独立战技或爆发")
		}
	case "restrictHeal":
		if strings.TrimSpace(c.Key) == "" || strings.ContainsAny(c.Key+c.Tag, "\r\n") {
			return fmt.Errorf("限制治疗需要单行限制名和可选的自身治疗来源")
		}
	case "endHealToDebt":
		if strings.TrimSpace(c.Key) == "" {
			return fmt.Errorf("解除治疗转化需要指定名称")
		}
	case "healToDebt":
		if c.Duration < 1 || strings.TrimSpace(c.Key) == "" {
			return fmt.Errorf("治疗转为生命之契需要指定名称与正持续帧")
		}
	case "infuse":
		if c.Duration < 1 || strings.TrimSpace(c.Key) == "" || !slices.Contains(attackElements[:7], c.Element) || len(infusionTags[c.Tag]) == 0 {
			return fmt.Errorf("武器附魔需要元素、适用攻击、附魔键与正持续帧")
		}
	case "convertVortex":
		if c.Targets == nil {
			return fmt.Errorf("请选择星辉风旋集合")
		}
	case "radianceTime":
		if c.Targets != nil || c.Duration < 1 {
			return fmt.Errorf("辉映时长加成需要正持续帧，作用于全队")
		}
	case "takeShard":
		if c.Targets == nil {
			return fmt.Errorf("请选择结晶晶片集合")
		}
	case "bountifulCore", "convertCore", "takeCore", "detonateCore", "setCoreLife":
		if c.Targets == nil || (c.Op == "bountifulCore" || c.Op == "convertCore" || c.Op == "setCoreLife") && c.Duration < 1 {
			return fmt.Errorf("请选择草原核集合，转化或调整剩余帧时需要正持续帧")
		}
	case "actionLock":
		if c.Targets != nil || strings.TrimSpace(c.Key) == "" || !contains(lockActions, c.Tag) || action.StringToAction(c.Tag) == action.InvalidAction {
			return fmt.Errorf("动作限制需要有效的动作与限制名，仅影响持有者")
		}
	case "actionLabel":
		if c.Targets != nil || strings.TrimSpace(c.Key) == "" || strings.ContainsAny(c.Key+c.Stat, "\r\n") {
			return fmt.Errorf("动作阶段标记需要单行阶段名且不接收目标集合")
		}
	case "stamHold", "stamRelease":
		if strings.TrimSpace(c.Key) == "" || c.Targets != nil || c.Who != "" && c.Who != "self" {
			return fmt.Errorf("体力恢复限制需要名称，仅影响持有者在场时的自然恢复")
		}
	case "setNormal", "nightPulse":
		if c.Targets != nil || c.Who != "" && c.Who != "self" {
			return fmt.Errorf("普攻段数与夜魂迸发不能指定接收集合")
		}
	case "nightLimit", "nightBegin", "nightEnd", "nightGive", "nightSpend", "nightClear":
		if c.Targets != nil || c.Who != "" && c.Who != "self" {
			return fmt.Errorf("夜魂值与加持对持有者生效")
		}
	case "swapWait":
		if c.Targets != nil {
			return fmt.Errorf("换人等待由队伍共用，不接收目标集合")
		}
	case "resizeAction":
		if c.Targets != nil || c.ICD > maxActionFrames {
			return fmt.Errorf("调整动作仅适用本次施放，排队帧不能超过 %d", maxActionFrames)
		}
	case "consumeDew", "addDew", "addMoonDew", "setMoonDew", "dewRate":
		if c.Targets != nil {
			return fmt.Errorf("草露资源由全队共享，不接收目标集合")
		}
		if c.Op == "dewRate" && strings.TrimSpace(c.Key) == "" {
			return fmt.Errorf("草露生成效率需要独立名称")
		}
	case "stamina", "spendStamina":
		if c.Targets != nil {
			return fmt.Errorf("体力由全队共用，不接收目标集合")
		}
	case "selfReact":
		if c.Targets != nil || !contains(selfElements, c.Element) {
			return fmt.Errorf("自身反应只作用于场上角色，触发元素限冰、火、水、雷和草")
		}
	case "selfSwirl":
		if c.Targets != nil {
			return fmt.Errorf("自身扩散只作用于场上角色")
		}
	case "touch":
		if c.Element != "physical" && actorElements[c.Element] == 0 {
			return fmt.Errorf("零伤害受击需要指定元素或物理类型")
		}
	case "selfAura":
		if c.Duration < 1 || !contains(selfElements, c.Element) {
			return fmt.Errorf("角色附着需要冰、火、水、雷或草元素和正持续帧")
		}
	case "shield":
		if c.ShieldElement != "" && !contains(shieldElements, c.ShieldElement) {
			return fmt.Errorf("护盾元素无效")
		}
		if c.Duration <= 0 {
			return fmt.Errorf("护盾持续帧应大于 0")
		}
	case "phase", "revive", "heal", "healBonus", "healScaled", "healPercent", "drain", "debt", "energy":
	default:
		return fmt.Errorf("未知指令 %q", c.Op)
	}
	return nil
}

// The engine indexes talent tables from zero. The editor exposes displayed ranks.
func (o *abilityOverride) talentIndex(slot string) int {
	switch slot {
	case "skill":
		return o.owner.TalentLvlSkill()
	case "burst":
		return o.owner.TalentLvlBurst()
	default:
		return o.owner.TalentLvlAttack()
	}
}
func (o *abilityOverride) actorValue(k string) float64 {
	if name, ok := strings.CutPrefix(k, "hasInfusion."); ok {
		return num(name != "" && o.c.Player.WeaponInfuseIsActive(o.owner.Index(), o.statusKey(name)))
	}
	if k == "selfAuraCount" {
		if body, ok := o.c.Combat.Player().(interface{ AuraCount() int }); ok {
			return float64(body.AuraCount())
		}
		return 0
	}
	if name, ok := strings.CutPrefix(k, "worldStatus."); ok {
		if name == "" || o.c.Status == nil {
			return 0
		}
		return float64(o.c.Status.Duration(name))
	}
	if name, ok := strings.CutPrefix(k, "shieldLeft."); ok {
		_, left := o.shieldState(name, false)
		return float64(left)
	}
	if name, ok := strings.CutPrefix(k, "shieldHP."); ok {
		return o.namedShield(name, false)
	}
	if name, ok := strings.CutPrefix(k, "priorAction."); ok {
		kind := action.StringToAction(name)
		if kind != action.InvalidAction && o.c.Player.LastAction.Type == kind {
			return 1
		}
		return 0
	}
	if o.actor != nil {
		if arg, ok := strings.CutPrefix(k, "startArg."); ok {
			return float64(o.actor.startArgs[arg])
		}
		if arg, ok := strings.CutPrefix(k, "hasStartArg."); ok {
			_, set := o.actor.startArgs[arg]
			return num(set)
		}
	}
	if arg, ok := strings.CutPrefix(k, "priorArg."); ok {
		return float64(o.c.Player.LastAction.Param[arg])
	}
	w := o.owner
	switch k {
	case "nightActive", "nightLimit", "nightPoints":
		return readNightsoul(w, k)
	case "rankAttack":
		return float64(o.talentIndex("attack") + 1)
	case "rankSkill":
		return float64(o.talentIndex("skill") + 1)
	case "rankBurst":
		return float64(o.talentIndex("burst") + 1)
	case "normalIndex":
		return float64(w.NormalCounter)
	case "ownerDashing":
		return num(o.c.Player.Active() == w.Index() && o.c.Player.CurrentState() == action.DashState)
	case "ownerCastingBurst":
		return num(o.c.Player.Active() == w.Index() && o.c.Player.CurrentState() == action.BurstState)
	case "ownerCastingSkill":
		return num(o.c.Player.Active() == w.Index() && o.c.Player.CurrentState() == action.SkillState)
	case "normalState":
		if o.c.Player.CurrentState() == action.NormalAttackState {
			return 1
		}
		return 0
	case "burstState":
		if o.c.Player.CurrentState() == action.BurstState {
			return 1
		}
		return 0
	case "atk":
		return w.TotalAtk()
	case "baseAtk":
		return w.NonExtraStat(attributes.BaseATK)
	case "nonExtraAtk":
		return w.SelectStat(true, attributes.BaseATK, attributes.ATKP, attributes.ATK).TotalATK()
	case "def":
		return w.TotalDef(false)
	case "hp":
		return w.MaxHP()
	case "em":
		return w.Stat(attributes.EM)
	case "asc":
		return float64(w.Base.Ascension)
	case "swapDelay":
		return float64(o.c.Player.Delays.Swap)
	case "swapCD":
		return float64(max(0, o.c.Player.SwapCD))
	case "skillCD":
		return float64(w.Cooldown(action.ActionSkill))
	case "burstCD":
		return float64(w.Cooldown(action.ActionBurst))
	case "specialCharges":
		return float64(w.Charges(action.ActionSpecialSkill))
	case "specialCD":
		return float64(w.Cooldown(action.ActionSpecialSkill))
	case "skillCharges":
		return float64(w.Charges(action.ActionSkill))
	case "entrySkill", "entryManual", "swapTarget":
		// Colon-prefixed context keys cannot be authored as action parameters.
		return float64(o.inputs[":"+k])
	case "actionAge":
		if o.vars["casting"] != 0 && o.clock == nil {
			return float64(max(0, o.c.F-o.end+o.length-1))
		}
		return 0
	case "verdantDew":
		return float64(o.c.Player.VerdantDew())
	case "moonridgeDew":
		return float64(o.c.Player.MoonridgeDew())
	case "dew":
		return float64(o.c.Player.Dew())
	case "dewProgress":
		progress, _ := o.c.Player.DewProgress()
		return progress
	case "dewFrames":
		_, remain := o.c.Player.DewProgress()
		return float64(remain)
	case "moonsign":
		return float64(o.c.Player.GetMoonsignLevel())
	case "chargeStaminaFactor":
		return max(0, 1+o.c.Player.StamPercentMod(action.ActionCharge))
	case "dashStaminaFactor":
		return max(0, 1+o.c.Player.StamPercentMod(action.ActionDash))
	case "stamina":
		return o.c.Player.Stam
	case "energy":
		return w.Energy
	case "radiance":
		if w.StatusIsActive(reactable.PolestarFieldKey) {
			return 1
		}
		if w.StatusIsActive(reactable.RadianceSwirlKey) {
			return 2
		}
	case "eventValue":
		if o.hook != nil {
			return o.hook.damage
		}
	case "reaction":
		if o.hook != nil && o.hook.attack != nil {
			switch o.hook.attack.Info.AttackTag {
			case attacks.AttackTagDirectStellarConduct:
				return 1
			case attacks.AttackTagDirectStellarSwirl:
				return 2
			case attacks.AttackTagReactionStellarSwirl:
				return 3
			}
		}
	default:
		if strings.HasPrefix(k, "selfAura.") {
			return selfUnits(o.c.Combat.Player(), o.c.Player.Active(), strings.TrimPrefix(k, "selfAura."))
		}
		if strings.HasPrefix(k, "aura.") {
			t := o.c.Combat.PrimaryTarget()
			if o.hook != nil && o.hook.target != nil {
				t = o.hook.target
			}
			if x, ok := t.(info.TargetWithAura); ok && x.AuraContains(abilityElement(k[5:])) {
				return 1
			}
		}
	}
	return 0
}
func (o *abilityOverride) command(a CharAction, src int) {
	c := a.Command
	if o.port != nil && o.port.bus.aid != nil {
		defer o.port.issueAid()()
	}
	key := o.statusKey(c.Key)
	v := func() float64 { return o.eval(a.Amount) }
	w := o.owner
	switch c.Op {
	case "convertVortex":
		for _, q := range o.port.selectObjects(c.Targets) {
			if t, ok := q.t.(info.Gadget); ok && t.GadgetTyp() == info.GadgetTypStellarVortex && o.port.bus.currentTarget(q) {
				t.SetGadgetTyp(info.GadgetTypWanderingVortex)
			}
		}
	case "radianceTime":
		amount := v()
		if !(amount >= 0 && amount <= 36000 && amount == float64(int(amount))) {
			bus(o.c).fail("节点 %s 辉映延长帧数应为 0 至 36000 以内的整数", a.Node)
			return
		}
		o.c.ExtendRadiance(fmt.Sprintf("actor-%d-%s-%s", w.Index(), o.ability, a.Node), int(amount), c.Duration)
	case "polestar":
		radius := v()
		if !(radius > 0 && radius <= 100) {
			bus(o.c).fail("节点 %s 极星辉域半径应大于 0 且不超过 100 米", a.Node)
			return
		}
		reactable.ProjectPolestar(o.c, w.Index(), radius, c.Duration, c.FollowActive)
	case "stellarRule":
		value := v()
		if !(value >= 0 && value <= 10) || c.Key != "swirlMultiplier" && value != float64(int(value)) || c.Key == "vortexLevel" && value > 1 {
			bus(o.c).fail("节点 %s 星反应值应在 0 至 10 以内，层数为整数，旋涡开关为 0 或 1", a.Node)
			return
		}
		var key string
		switch c.Key {
		case "pulseBonus":
			key = reactable.PolestarPulseBonusKey
		case "vortexLevel":
			key = reactable.StellarVortexLevelKey
		case "swirlMultiplier":
			key = reactable.StellarSwirlMultiplierKey
		}
		o.c.Flags.Custom[key] = max(o.c.Flags.Custom[key], value)
	case "selfSwirl":
		o.selfSwirl(a, v())
	case "selfReact":
		o.selfReaction(a, src, v())
	case "boostShield":
		o.boostShield(c.Key, v())
	case "setShieldLife":
		o.setShieldLife(c.Key, c.Duration)
	case "dismissShield":
		o.namedShield(c.Key, true)
	case "setNormal":
		n := v()
		if n < 1 || n > float64(w.NormalHitNum) || float64(int(n)) != n {
			bus(o.c).fail("节点 %s 指定的普通攻击段数应为 1 至 %d 的整数", a.Node, w.NormalHitNum)
			return
		}
		w.NormalCounter = int(n) - 1
	case "stamHold", "stamRelease":
		w.HoldStaminaRecovery(key, c.Op == "stamHold")
	case "nightPulse":
		o.additionalNightPulse(a.Node)
	case "nightLimit", "nightBegin", "nightEnd", "nightGive", "nightSpend", "nightClear":
		o.applyNightsoul(c.Op, v())
	case "extraHitChance":
		setReactionChance(o.c.Flags.Custom, c.Key, v())
	case "flag":
		switch c.Key {
		case "lunarbloom":
			o.c.Flags.Custom[reactable.LunarBloomEnableKey] = 1
		case "lunarcharged":
			o.c.Flags.Custom[reactable.LunarChargeEnableKey] = 1
		case "lunarcrystallize":
			o.c.Flags.Custom[reactable.LunarCrystallizeEnableKey] = 1
		}
		declareTeamFlag(w, c.Key)
		if c.Key == "stellarconduct" {
			o.c.Flags.Custom[reactable.StellarConductEnableKey] = 1
		}
		if c.Key == "manualPolestar" {
			o.c.Flags.Custom[reactable.PolestarManualKey] = 1
		}
		if c.Key == "stellarswirl" {
			o.c.Flags.Custom[reactable.StellarSwirlEnableKey] = 1
		}
	case "talent":
		if slot, shared := strings.CutPrefix(c.Key, "team."); shared {
			amount := int(v())
			for _, member := range o.c.Player.Chars() {
				member.GrantTeamTalent(slot, amount)
			}
		} else if o.actor != nil {
			w.SetPersonalTalent(c.Key, int(v()))
		}
	case "extend":
		if c.Duration > 0 && w.StatusIsActive(key) {
			w.ExtendStatus(key, c.Duration)
			o.port.emit("refresh", c.Key, object{h: w}, map[string]float64{"duration": float64(w.StatusDuration(key))})
		}
	case "status":
		o.setStatus(key, c)
	case "cancelTask":
		for i, t := range o.owned {
			if t.key == c.Key {
				o.owned = append(o.owned[:i], o.owned[i+1:]...)
				break
			}
		}
	case "particle":
		if c.ICD > 0 && w.StatusIsActive(key) {
			return
		}
		if c.ICD > 0 {
			w.AddStatus(key, c.ICD, c.Hitlag)
		}
		delay := c.Duration
		if delay == 0 {
			delay = w.ParticleDelay
		}
		element := abilityElement(c.Element)
		if c.Element == "none" {
			element = attributes.NoElement
		}
		o.c.QueueParticle(w.Base.Key.String(), max(0, min(v(), 100)), element, delay)
	case "phase":
		if o.active && src == o.src && o.spec.Motion != nil && o.spec.Motion.Channel {
			// A stage change queues its entry only. The authored guards decide
			// which of the previous stage's operations may still run.
			o.enterMode(c.Key == "second", src, c.Duration)
		}
	case "defense", "resist", "enemyAtk", "removeEnemy", "markEnemy", "petrify", "enemyCount":
		modKey := "effect-" + key
		if c.PublicKey {
			modKey = "effect-public-" + c.Key
		}
		amount := v()
		if c.Op == "enemyCount" && (!(amount >= 0 && amount <= 1e9) || float64(int(amount)) != amount) {
			bus(o.c).fail("节点 %s 敌人计数需要 0 至 10 亿的整数", a.Node)
			return
		}
		d := c.Duration
		if d == 0 {
			d = -1
		}
		b := modifier.NewBase(modKey, d)
		if c.Hitlag && d > 0 {
			b = modifier.NewBaseWithHitlag(modKey, d)
		}
		for _, q := range o.port.selectObjects(c.Targets) {
			// Per-target counters also work on targetable bodies. They
			// share the tag store used by the property reader, not enemy
			// modifiers or statuses. A new body starts with its own tags.
			if c.Op == "enemyCount" {
				if q.t == nil || (q.t.Type() != info.TargettableEnemy && q.t.Type() != info.TargettableGadget) {
					continue
				}
				k := enemyCountKey(w.Index(), c.Key)
				if amount == 0 {
					q.t.RemoveTag(k)
				} else {
					q.t.SetTag(k, int(amount))
				}
				continue
			}
			e, ok := q.t.(*enemy.Enemy)
			if !ok {
				continue
			}
			switch c.Op {
			case "petrify":
				e.Petrify(c.Duration, c.Hitlag)
			case "markEnemy":
				if c.Duration == 0 {
					e.DeleteStatus(c.Key)
				} else {
					e.AddStatus(c.Key, c.Duration, c.Hitlag)
				}
			case "resist":
				e.AddResistMod(info.ResistMod{Base: b, Ele: abilityElement(c.Element), Value: amount})
			case "enemyAtk":
				e.AddEnemyATKMod(info.EnemyATKMod{Base: b, Value: amount})
			case "defense":
				e.AddDefMod(info.DefMod{Base: b, Value: amount})
			default:
				e.DeleteStatus(modKey)
			}
		}
	case "useCD":
		act := action.StringToAction(c.Key)
		// A follow-up can display a fresh charge over an empty base
		// queue. SetCD spends a real charge, never the displayed one.
		available := w.Charges(act)
		if o.actor != nil {
			available = o.actor.Character.Charges(act)
		}
		if available > 0 {
			w.SetCD(act, min(36000, max(1, int(v()))))
		}
	case "harmony":
		var participants [info.MaxChars]bool
		available := false
		for _, q := range o.port.selectObjects(c.Contributors) {
			if q.h == nil || q.h.Index() < 0 || q.h.Index() >= len(participants) {
				continue
			}
			participants[q.h.Index()] = true
			available = true
		}
		if !available {
			return
		}
		for _, q := range o.port.selectObjects(c.Targets) {
			if _, ok := q.t.(info.Enemy); !ok {
				continue
			}
			origin := info.AttackEvent{Info: info.AttackInfo{ActorIndex: o.owner.Index(), Element: attributes.Geo, AttackTag: attacks.AttackTagDirectLunarCrystallize}, SourceFrame: o.c.F}
			o.c.Events.Emit(event.OnMoondriftHarmony, q.t, &origin)
			if o.c.GraphErr != nil {
				return
			}
			reactable.DoLCrAttackWithContrib(participants, q.t, o.c, o.owner.Index())
		}
	case "takeShard":
		for _, q := range o.port.selectObjects(c.Targets) {
			if shard, ok := q.t.(*crystallize.Shard); ok && shard.Ready() && o.port.bus.currentTarget(q) {
				shard.AddShieldKillShard()
			}
		}
	case "bountifulCore", "convertCore", "takeCore", "detonateCore", "setCoreLife":
		o.coreCommand(a, c)
	case "actionLock":
		w.SetNamedActionGate(action.StringToAction(c.Tag), o.statusKey("动作限制 · "+c.Key+" · "+c.Tag), c.Key, c.Duration, c.Hitlag, c.WaitRecovery)
	case "actionLabel":
		if o.actor != nil && src == o.src && o.vars["casting"] != 0 && o.c.Log != nil && !o.finishing {
			o.c.Log.NewEvent("blueprint action label", glog.LogCharacterEvent, w.Index()).
				Write("input_frame", o.end-o.length+1).Write("phase", c.Key).Write("short", c.Stat).Write("slot", o.ability)
		}
	case "swapWait":
		n := v()
		if !validObjectFrame(n, 0) || n > 3600 {
			bus(o.c).fail("节点 %s 换人等待应为 0 至 3600 的整数帧", a.Node)
			return
		}
		if c.Extra {
			o.c.Player.SwapCD = int(n)
		} else {
			o.c.Player.SwapCD = max(o.c.Player.SwapCD, int(n))
		}
	case "resizeAction":
		o.resizeAction(src, v(), c.ICD, a.Node)
	case "addDew", "addMoonDew", "setMoonDew", "consumeDew":
		n := v()
		upper := 3
		if c.Op == "consumeDew" {
			upper = 6
		}
		if n < 0 || n > float64(upper) || n != float64(int(n)) {
			bus(o.c).fail("节点 %s 草露数量应为 0 至 %d 的整数", a.Node, upper)
			return
		}
		switch c.Op {
		case "addDew":
			for range int(n) {
				o.c.Player.AddVerdantDew()
			}
		case "addMoonDew":
			for range int(n) {
				o.c.Player.AddMoonridgeDew()
			}
		case "setMoonDew":
			o.c.Player.SetMoonridgeDew(int(n))
		case "consumeDew":
			o.c.Player.ConsumeDew(int(n))
		}
	case "dewRate":
		duration := c.Duration
		if duration == 0 {
			duration = -1
		}
		// This modifier is sampled by the shared player clock, after the action
		// handler. Keep the same named source on refresh and guard reentry.
		reading := false
		o.c.Player.AddVerdantDewRateMod(key, duration, func() (float64, bool) {
			if o.effects != nil && o.effects.detached {
				return 0, true
			}
			if reading {
				return 0, false
			}
			reading = true
			defer func() { reading = false }()
			return min(10, max(0, v())), false
		})
	case "spendStamina":
		cost := v()
		if cost < 0 || cost > 240 {
			bus(o.c).fail("节点 %s 消耗体力应在 0 至 240 点之间", a.Node)
			return
		}
		if cost > 0 && cost <= o.c.Player.Stam {
			act := action.ActionCharge
			if c.Hitlag {
				act = action.ActionWait
			} else if c.Extra {
				act = action.ActionDash
			}
			o.c.Player.UseStam(cost, act)
		}
	case "stamina":
		o.c.Player.RestoreStam(max(0, min(240, v())))
	case "memberMark", "jumpAssist", "restrictHeal", "healToDebt", "endHealToDebt", "infuse", "releaseClaim", "energy", "shield", "revive", "heal", "healScaled", "healPercent", "drain", "debt", "touch", "selfAura", "reset", "reduce", "extendCD":
		selected := o.port.selectObjects(c.Targets)
		value := v()
		source := o.name
		if strings.TrimSpace(c.Key) != "" {
			source = c.Key
		}
		if c.Op == "shield" && c.FollowActive && c.Targets == nil {
			o.giveShield(a, c, -1, value)
			return
		}
		var bonus float64
		if c.Op == "healScaled" || c.Op == "healPercent" {
			if e, ok := a.Inputs["given"]; ok {
				bonus = o.eval(e)
			} else {
				bonus = w.Stat(attributes.Heal)
			}
		}
		if (c.Op == "healPercent" || c.Op == "healScaled" || c.Op == "heal") && c.Targets == nil && c.Who == "team" {
			hi := info.HealInfo{Caller: w.Index(), Target: -1, Type: info.HealTypeAbsolute, Message: source, Src: max(0, value), Bonus: bonus, BypassDebtConversion: c.Extra}
			if c.Op == "healPercent" {
				hi.Type = info.HealTypePercent
			}
			o.c.Player.Heal(hi)
			return
		}
		received := false
		for _, u := range o.c.Player.Chars() {
			if c.Targets != nil {
				if !member(selected, object{h: u}) {
					continue
				}
			} else if c.Who == "active" && u.Index() != o.c.Player.Active() || c.Who != "team" && c.Who != "active" && u != w {
				continue
			}
			switch c.Op {
			case "shield":
				o.giveShield(a, c, u.Index(), value)
			case "memberMark", "jumpAssist":
				if o.port == nil {
					bus(o.c).fail("节点 %s 缺少队员标记来源", a.Node)
					return
				}
				mark := o.port.memberMarkKey(u.Index(), c.Key)
				if c.Op == "jumpAssist" {
					mark = player.JumpAssistPrefix + mark
				}
				o.setMemberStatus(u, mark, c)
			case "releaseClaim":
				u.ReplaceSharedStatus(c.Key)
			case "restrictHeal":
				u.RestrictHealing("heal-restriction-"+key, c.Tag, c.Duration, c.Hitlag)
			case "endHealToDebt":
				u.DeleteStatus("heal-conversion-" + key)
			case "healToDebt":
				if !(value > 0 && value <= 1) {
					bus(o.c).fail("节点 %s 的治疗转化比例应大于 0 且不超过 1", a.Node)
					return
				}
				u.AddHealConversion("heal-conversion-"+key, value, c.Duration, c.Hitlag, c.Extra)
			case "infuse":
				o.c.Player.AddWeaponInfuse(u.Index(), key, abilityElement(c.Element), c.Duration, !c.Extra, infusionTags[c.Tag]...)
			case "energy":
				u.AddEnergy(source, value)
			case "revive":
				o.c.Player.Revive(w.Index(), u.Index(), value)
			case "debt":
				u.ModifyHPDebtByAmount(value)
			case "touch":
				o.c.PlayerContact(u.Index(), info.AttackInfo{ActorIndex: w.Index(), Abil: source, Element: abilityElement(c.Element)})
			case "selfAura":
				o.applySelfAura(a, u.Index(), value)
				received = true
			case "drain":
				if c.Extra && value > 0 && u.CurrentHP() > 0 {
					o.fixedPlayerHit(u, source, value)
				} else if x := min(value, u.CurrentHP()); x > 0 {
					o.c.Player.Drain(info.DrainInfo{ActorIndex: u.Index(), Abil: source, Amount: x})
				}
			case "heal", "healScaled", "healPercent":
				hi := info.HealInfo{Caller: w.Index(), Target: u.Index(), Type: info.HealTypeAbsolute, Message: source, Src: max(0, value)}
				hi.BypassDebtConversion = c.Extra
				hi.Bonus = bonus
				if c.Op == "healPercent" {
					hi.Type = info.HealTypePercent
				}
				o.c.Player.Heal(hi)
			case "reduce", "extendCD":
				// A negative reduction adds time to the running charge without
				// consuming another charge or changing a ready ability.
				frames := int(max(0, value))
				if c.Op == "extendCD" {
					frames = -frames
				}
				if frames != 0 {
					u.ReduceActionCooldown(action.StringToAction(c.Key), frames)
				}
			case "reset":
				u.ResetActionCooldown(action.StringToAction(c.Key))
			}
		}
		if c.Op == "selfAura" && !received {
			if t := o.tape(); t != nil {
				line := o.at(a.Addr, "skip", "接收集合内没有角色")
				line.Node, line.Port = a.Node, "objects"
				t.Put(line)
			}
		}
	case "stat", "attack", "react", "base", "elevation", "healBonus":
		o.attachContribution(a, c, v)
	}
}

func acceptsTag(k string, ai info.AttackInfo) bool {
	switch k {
	case "", "any":
		return true
	case "hitphysical", "hitpyro", "hithydro", "hitcryo", "hitelectro", "hitdendro", "hitanemo", "hitgeo":
		return ai.Element == abilityElement(k[len("hit"):])
	case "attackModified":
		return !ai.SourceIsSim && ai.AttackTag.AcceptsAttackMods()
	case "bountiful":
		return ai.AttackTag == attacks.AttackTagBountifulCore || ai.AttackTag == attacks.AttackTagBloom && ai.ICDTag == attacks.ICDTagBountifulCoreDamage
	case "aggravate":
		return ai.Catalyzed && ai.CatalyzedType == info.ReactionTypeAggravate
	case "vaporize":
		return ai.Amped && ai.AmpType == info.ReactionTypeVaporize
	case "melt":
		return ai.Amped && ai.AmpType == info.ReactionTypeMelt
	case "noImpulse":
		return ai.NoImpulse
	case "amped":
		return ai.Amped
	case "catalyzed":
		return ai.Catalyzed
	case "swirlcryo":
		return ai.AttackTag == attacks.AttackTagSwirlCryo
	case "swirlpyro":
		return ai.AttackTag == attacks.AttackTagSwirlPyro
	case "swirlhydro":
		return ai.AttackTag == attacks.AttackTagSwirlHydro
	case "swirlelectro":
		return ai.AttackTag == attacks.AttackTagSwirlElectro
	case "swirl":
		switch ai.AttackTag {
		case attacks.AttackTagSwirlPyro, attacks.AttackTagSwirlElectro, attacks.AttackTagSwirlHydro, attacks.AttackTagSwirlCryo:
			return true
		}
		return false
	case "beam":
		return slices.Contains(ai.AdditionalTags, attacks.AttackTagSandroneBeam)
	case "stellar":
		return ai.AttackTag.IsStellar()
	case "stellarswirl":
		return ai.AttackTag == attacks.AttackTagDirectStellarSwirl
	case "slash":
		return ai.StrikeType == attacks.StrikeTypeSlash
	case "pierce":
		return ai.StrikeType == attacks.StrikeTypePierce
	case "plungeImpact":
		return ai.IsPlungeImpact()
	case "nightsoul":
		return slices.Contains(ai.AdditionalTags, attacks.AttackTagNightsoul)
	case "plunge", "weapon", "nonStat", "untyped":
		return ai.AttackTag == abilityTag(k)
	default:
		return ai.AttackTag == tagFor(k)
	}
}

func (o *abilityOverride) attachContribution(a CharAction, c *Command, read func() float64) {
	source := fmt.Sprintf("actor-%d-%s-%s", o.owner.Index(), o.ability, a.Node)
	// A timed contribution outlives the invocation that installed it. Keep
	// that invocation's private cells live, just as projectiles and timers
	// do. Shared cells are pointers and still see subsequent writes. A
	// permanent contribution installed at initialization follows current casts.
	cells := o.shared
	// Bound re-entry when a user reads the same stat they are contributing.
	evaluating := false
	amount := func() float64 {
		if evaluating {
			return 0
		}
		prior := o.shared
		evaluating = true
		if c.Duration > 0 {
			o.shared = cells
		}
		defer func() { o.shared = prior; evaluating = false }()
		return read()
	}
	selected := o.port.selectObjects(c.Targets)
	valid := func(index int) bool {
		if o.effects != nil && o.effects.detached {
			return false
		}
		if c.Targets != nil {
			return member(selected, o.port.bus.actor(index))
		}
		return c.Who == "team" || c.Who == "active" && o.c.Player.Active() == index || c.Who != "team" && c.Who != "active" && index == o.owner.Index()
	}
	// These expressions are sampled later. Read the attack being modified,
	// not the init event, or a different pending attack that invoked this one.
	sample := func(atk *info.AttackEvent, t info.Target) float64 {
		p := o.port
		old := p.msg
		defer func() { p.msg = old }()
		p.msg = &message{frame: o.c.F, owner: p.bus.actor(o.owner.Index()), source: p.bus.actor(atk.Info.ActorIndex), target: object{t: t}, attack: atk}
		return amount()
	}
	if c.Op == "base" || c.Op == "elevation" {
		at := o.c.F
		apply := func(special bool) event.Hook {
			return func(args ...any) {
				var atk *info.AttackEvent
				for _, raw := range args {
					if x, ok := raw.(*info.AttackEvent); ok {
						atk = x
						break
					}
				}
				if atk == nil || c.Duration > 0 && o.c.F-at >= c.Duration {
					return
				}
				ai := &atk.Info
				if !valid(ai.ActorIndex) || !acceptsTag(c.Tag, *ai) {
					return
				}
				if special != (ai.AttackTag.IsStellarReact() || ai.AttackTag.IsLunarReact()) {
					return
				}
				if c.Op == "base" {
					ai.BaseDmgBonus += sample(atk, nil)
				} else {
					ai.Elevation += sample(atk, nil)
				}
			}
		}
		evt := event.OnEnemyHit
		if c.Op == "elevation" {
			evt = event.OnApplyAttack
		}
		o.c.Events.Subscribe(evt, apply(false), source)
		o.c.Events.Subscribe(event.OnSpecialReactionAttack, apply(true), source+"-reaction")
		return
	}
	d := c.Duration
	if d == 0 {
		d = -1
	}
	b := modifier.NewBase(source, d)
	if c.Hitlag && d > 0 {
		b = modifier.NewBaseWithHitlag(source, d)
	}
	stat := statFor(c.Stat)
	for _, u := range o.c.Player.Chars() {
		if c.Targets != nil {
			if !valid(u.Index()) {
				continue
			}
		} else if c.Who != "team" && c.Who != "active" && u != o.owner {
			continue
		}
		if valid(u.Index()) {
			o.port.bus.help(o.owner.Index(), u.Index(), aidStat, 0, c.Key)
		}
		switch c.Op {
		case "healBonus":
			u.AddHealBonusMod(character.HealBonusMod{Base: b, Amount: func() float64 {
				if !valid(u.Index()) {
					return 0
				}
				return amount()
			}})
		case "stat":
			// The expression may depend on time, targets or a resource. Always
			// evaluate it. Reuse just the immutable vector for identical reads.
			var last []float64
			u.AddStatMod(character.StatMod{Base: b, Extra: c.Extra, AffectedStat: stat, Amount: func() []float64 {
				if !valid(u.Index()) {
					return nil
				}
				v := amount()
				if last == nil || math.Float64bits(last[stat]) != math.Float64bits(v) {
					last = make([]float64, attributes.EndStatType)
					last[stat] = v
				}
				return last
			}})
		case "attack":
			u.AddAttackMod(character.AttackMod{Base: b, Amount: func(atk *info.AttackEvent, t info.Target) []float64 {
				if atk == nil || !acceptsTag(c.Tag, atk.Info) {
					return nil
				}
				if !valid(u.Index()) {
					return nil
				}
				v := make([]float64, attributes.EndStatType)
				v[stat] = sample(atk, t)
				return v
			}})
		case "react":
			u.AddReactBonusMod(character.ReactBonusMod{Base: b, Amount: func(ai info.AttackInfo) float64 {
				if !valid(u.Index()) || !acceptsTag(c.Tag, ai) {
					return 0
				}
				return sample(&info.AttackEvent{Info: ai}, nil)
			}})
		}
	}
}
