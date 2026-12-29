package blueprint

import (
	"fmt"
	"maps"
	"slices"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/model"
)

var legacyTraits = []string{"innate", "a1", "a4", "c1", "c2", "c3", "c4", "c5", "c6"}

func (a *customActor) enabled(s string) bool {
	if a.def.TraitSlots != nil {
		for _, def := range a.def.TraitSlots {
			if def.ID == s {
				return def.active(a.Base.Ascension, a.Base.Cons)
			}
		}
		return false
	}
	switch s {
	case "innate":
		return true
	case "a1":
		return a.Base.Ascension >= 1
	case "a4":
		return a.Base.Ascension >= 4
	default:
		return len(s) == 2 && s[0] == 'c' && a.Base.Cons >= int(s[1]-'0')
	}
}

func (a Avatar) validateGrowth() error {
	if a.BaseEM < 0 || a.BaseEM > 100000 {
		return fmt.Errorf("基础元素精通超出范围")
	}
	if a.Body != "" {
		if _, ok := model.BodyType_value[a.Body]; !ok {
			return fmt.Errorf("角色体型无效")
		}
	}
	if a.Region != "" {
		if _, ok := model.AssocType_value[a.Region]; !ok {
			return fmt.Errorf("角色地区无效")
		}
	}
	if a.Growth == "" && len(a.Promotion) == 0 {
		return nil
	}
	if (a.Growth != "five" && a.Growth != "four") || len(a.Promotion) != 7 {
		return fmt.Errorf("成长曲线或突破表缺失")
	}
	for _, r := range a.Promotion {
		if len(r) != 3 {
			return fmt.Errorf("突破表需要生命、攻击、防御")
		}
		for _, v := range r {
			if v < 0 || v > 1e7 {
				return fmt.Errorf("突破加成超出范围")
			}
		}
	}
	return nil
}
func (a Avatar) applyGrowth(data *model.AvatarData) {
	if a.Region != "" {
		data.Region = model.AssocType(model.AssocType_value[a.Region])
	}
	if a.Body != "" {
		data.Body = model.BodyType(model.BodyType_value[a.Body])
	}
	if a.Growth != "five" && a.Growth != "four" {
		return
	}
	st := data.Stats
	st.BaseHp, st.BaseAtk, st.BaseDef = a.Curve[0][0], a.Curve[0][1], a.Curve[0][2]
	if a.Growth == "four" {
		st.HpCurve, st.AtkCurve = model.GrowCurveType_GROW_CURVE_HP_S4, model.GrowCurveType_GROW_CURVE_ATTACK_S4
	} else {
		st.HpCurve, st.AtkCurve = model.GrowCurveType_GROW_CURVE_HP_S5, model.GrowCurveType_GROW_CURVE_ATTACK_S5
	}
	st.DefCruve = st.HpCurve
	base := []model.FightPropType{model.FightPropType_FIGHT_PROP_BASE_HP, model.FightPropType_FIGHT_PROP_BASE_ATTACK, model.FightPropType_FIGHT_PROP_BASE_DEFENSE}
	for i, row := range a.Promotion {
		for j, bonus := range row {
			p := st.PromoData[i]
			p.AddProps = append(p.AddProps, &model.PromotionAddProp{PropType: base[j], Value: bonus})
		}
	}
}

type MotionSpec struct {
	aim                                  *action.AimWindow
	blocked                              []action.Action
	supportOnce                          bool
	segmented                            bool // sampled on entry, including charge continuations
	normalAsCharge, burstAsPlunge        bool
	actionState                          action.AnimationState
	normalAsSkill                        bool // stance change, still initiated by the attack button
	nextNormal                           int  // sampled per cast, 1-based, zero advances normally
	ChargeRule                           string
	Node                                 string
	Inputs                               nodeInputs
	Length                               int
	DirectCharge, RequireAir, LiveCancel bool
	Queue, EnergyDelay, CooldownDelay    int
	Channel, Speed                       bool
	Cancel                               map[string]int
	Deny, Normalized                     []string
	Alternate, Limit                     Expr
	Support                              []int
}
type Readout struct {
	Name  string
	Value Expr
	// The optional display alias and team selection do not change the key
	// or the owner used by rotation conditions.
	Label   string   `json:"label,omitempty"`
	Targets *Objects `json:"targets,omitempty"`
}

func (r Readout) checkRoute() error {
	if r.Name == "" {
		return fmt.Errorf("逐帧观察缺少名称")
	}
	if r.Targets != nil {
		if err := r.Targets.check(0); err != nil {
			return fmt.Errorf("逐帧观察 %s 的显示集合无效: %w", r.Name, err)
		}
	}
	return nil
}

func validateMission(c *CharacterSpec) error {
	if p := c.Motion; p != nil {
		if p.ChargeRule != "" && (p.DirectCharge || p.ChargeRule != "chain" && p.ChargeRule != "noLast" && p.ChargeRule != "afterNormal") {
			return fmt.Errorf("重击衔接条件无效或重复")
		}
		if p.Length < 0 || p.Length > maxActionFrames || p.Channel && p.Length != 0 {
			return fmt.Errorf("只有普通动作可以在起手时取样衔接帧")
		}
		if p.LiveCancel && (p.Channel || c.StateVersion != 0) {
			return fmt.Errorf("动态衔接只适用于普通动作")
		}
		allowed := map[string]strikeBound{"staminaNeed": {0, 240, false}, "canStart": {0, 1, true}, "stamina": {0, 240, false}}
		if !p.Channel {
			allowed["speed"] = strikeBound{0, 1, true}
			allowed["defaultMove"] = strikeBound{0, 1, true}
			allowed["ignoreDashCD"] = strikeBound{0, 1, true}
			allowed["dashCostDelay"] = strikeBound{0, 3600, true}
			allowed["segmented"] = strikeBound{0, 1, true}
			allowed["supportOnce"] = strikeBound{0, 1, true}
			allowed["aimRelease"] = strikeBound{0, maxActionFrames, true}
			allowed["aimTurn"] = strikeBound{0, 180, false}
			allowed["aimStart"] = strikeBound{0, maxActionFrames, true}
			allowed["aimFull"] = strikeBound{0, maxActionFrames, true}
			allowed["aimRadius"] = strikeBound{0, 120, false}
			allowed["aimAngle"] = strikeBound{1, 360, false}
			if !p.Inputs.has("aimRelease") {
				for _, k := range []string{"aimTurn", "aimStart", "aimFull", "aimRadius", "aimAngle"} {
					if p.Inputs.has(k) {
						return fmt.Errorf("瞄准参数需要连接松手帧")
					}
				}
			}
			allowed["burstReady"] = strikeBound{0, 1, true}
			allowed["burstFollowup"] = strikeBound{0, 1, true}
			allowed["energyCost"] = strikeBound{0, 200, false}
			allowed["normalAsCharge"] = strikeBound{0, 1, true}
			allowed["chargePass"] = strikeBound{0, 1, true}
			for _, k := range lockActions {
				allowed["block_"+k] = strikeBound{0, 1, true}
			}
			allowed["actionState"] = strikeBound{1, float64(action.WalkState), true}
			if p.Inputs.has("actionState") {
				for _, legacy := range []string{"normalAsSkill", "normalAsCharge", "burstAsPlunge"} {
					if p.Inputs.has(legacy) {
						return fmt.Errorf("动作状态菜单与旧的状态切换条件不能同时使用")
					}
				}
			}
			allowed["burstAsPlunge"] = strikeBound{0, 1, true}
			allowed["entrySkill"] = strikeBound{0, 1, true}
			allowed["swapSkill"] = strikeBound{0, 1, true}
			allowed["followup"] = strikeBound{0, 1, true}
			allowed["followupCD"] = strikeBound{0, 36000, true}
			allowed["keepCooldown"] = strikeBound{0, 1, true}
			allowed["skillToggle"] = strikeBound{0, 1, true}
			allowed["parallelCD"] = strikeBound{1, 36000, true}
			allowed["specialCharges"] = strikeBound{1, 9, true}
			allowed["freeFollowup"] = strikeBound{0, 1, true}
			allowed["specialOnly"] = strikeBound{0, 1, true}
			if p.Inputs.has("specialOnly") && !p.Inputs.has("specialCharges") {
				return fmt.Errorf("仅调整独立战技冷却需要设置独立战技次数")
			}
			if p.Inputs.has("specialCharges") && (!p.Inputs.has("followup") || p.Inputs.has("parallelCD") || p.Inputs.has("followupCD")) {
				return fmt.Errorf("独立战技次数需要接续条件，且不能并用同步或手动冷却")
			}
			if p.Inputs.has("freeFollowup") && !p.Inputs.has("specialCharges") {
				return fmt.Errorf("免次数接续需要设置独立战技次数")
			}
			if p.Inputs.has("parallelCD") && (!p.Inputs.has("followup") || p.Inputs.has("followupCD")) {
				return fmt.Errorf("并行冷却需要战技接续条件且与手动接续冷却互斥")
			}
			if (p.Inputs.has("followupCD") || p.Inputs.has("keepCooldown")) && !p.Inputs.has("followup") {
				return fmt.Errorf("接续冷却需要战技接续条件")
			}
			if len(p.Support) == 2 {
				allowed["supportA"] = strikeBound{0, 600, true}
				allowed["supportB"] = strikeBound{0, 600, true}
			}
			allowed["energyAt"] = strikeBound{0, 3600, true}
			allowed["initialCharges"] = strikeBound{1, 9, true}
			allowed["cooldown"] = strikeBound{0, 36000, true}
			allowed["cooldownDelay"] = strikeBound{0, 3600, true}
			if p.RequireAir {
				allowed["airPass"] = strikeBound{0, 1, true}
			}
			if c.StateVersion == 0 {
				allowed["liveCancel"] = strikeBound{0, 1, true}
				allowed["liveShift"] = strikeBound{-3600, 3600, true}
				allowed["waitPastEnd"] = strikeBound{0, 1, true}
			}
			allowed["queue"] = strikeBound{0, maxActionFrames, true}
			allowed["normalAsSkill"] = strikeBound{0, 1, true}
			allowed["keepNormal"] = strikeBound{0, 1, true}
			allowed["minimumNormal"] = strikeBound{0, 6, true}
			allowed["nextNormal"] = strikeBound{0, 6, true}
			allowed["hintNormal"] = strikeBound{0, 6, true}
			allowed["hintCount"] = strikeBound{0, 6, true}
			allowed["length"] = strikeBound{1, maxActionFrames, true}
			for k := range p.Cancel {
				allowed["after_"+k] = strikeBound{0, maxActionFrames, true}
				allowed["normalized_"+k] = strikeBound{0, 1, true}
			}
		}
		if err := checkStrikeInputs(p.Inputs, allowed); err != nil {
			return err
		}
		for _, key := range []string{"hintNormal", "hintCount"} {
			if e, wired := p.Inputs[key]; wired && !validNormalHint(e) {
				return fmt.Errorf("连段提示 %s 只能读取常量、普攻计数、动作、状态、夜魂、角色资源和纯数值运算", key)
			}
		}
		maxFrame := maxActionFrames
		if p.Channel {
			maxFrame = 3600 // channel timing is a tail added after the beam interval
		}
		if p.CooldownDelay < 0 || p.CooldownDelay > 3600 || p.Queue < 0 || p.Queue > maxFrame || p.EnergyDelay < 0 || p.EnergyDelay > 3600 || len(p.Support) > 2 {
			return fmt.Errorf("动作排队或扣能帧无效")
		}
		if p.Channel && (c.StateVersion != 0 || c.BeamRate < 1 || c.BeamRate > 3600 || c.FirstTick < 1 || c.OverdriveFirstTick < 1) {
			return fmt.Errorf("持续动作需要有效的首帧、周期，不能同时绑定主动作")
		}
		for k, f := range p.Cancel {
			if action.StringToAction(k) == action.InvalidAction || f < 0 || f > maxFrame {
				return fmt.Errorf("无效的可接动作 %s", k)
			}
		}
		for _, k := range p.Normalized {
			if _, ok := p.Cancel[k]; !ok || p.Channel {
				return fmt.Errorf("需为 %s 指定普通动作的衔接帧后才能计入停顿", k)
			}
		}
		for _, k := range p.Deny {
			if action.StringToAction(k) == action.InvalidAction {
				return fmt.Errorf("无效的禁止动作 %s", k)
			}
		}
	}
	for _, r := range c.Reads {
		if err := r.checkRoute(); err != nil {
			return err
		}
	}
	return nil
}

func (a *customActor) setMotion(result *action.Info, m *MotionSpec, total int) {
	speed := 0.
	if m.Speed {
		speed = a.Stat(attributes.AtkSpd)
	}
	result.CanQueueAfter = m.Queue
	result.Segmented = m.segmented
	result.SupportOnce = m.supportOnce
	result.Aim = m.aim
	if m.normalAsSkill && result.State == action.NormalAttackState {
		result.State = action.SkillState
	}
	if m.actionState != action.Idle {
		result.State = m.actionState
	}
	if m.normalAsCharge && result.State == action.NormalAttackState {
		result.State = action.ChargeAttackState
	}
	if m.burstAsPlunge && result.State == action.BurstState {
		result.State = action.PlungeAttackState
	}
	if len(m.Normalized) > 0 {
		result.UseNormalizedTime = func(next action.Action) bool {
			return next >= 0 && next < action.EndActionType && slices.Contains(m.Normalized, next.String())
		}
	}
	result.Frames = func(next action.Action) int {
		v := total
		if next >= 0 && next < action.EndActionType {
			if val, ok := m.Cancel[next.String()]; ok {
				v = val
			}
		}
		if m.Speed {
			return frames.AtkSpdAdjust(v, speed)
		}
		return v
	}
}

// Optional dynamic timing re-reads the requested transition only. Attack
// speed and the default frame table are captured when the action begins.
// A previous animation's callback cannot observe a replacement cast.
func (o *abilityOverride) liveRecovery(result *action.Info, m *MotionSpec, total int) {
	if m == nil || !m.Inputs.has("liveShift") && !m.LiveCancel && !m.Inputs.has("liveCancel") {
		return
	}
	baseline := result.Frames
	speed := 0.
	if m.Speed {
		speed = o.owner.Stat(attributes.AtkSpd)
	}
	src := o.src
	sampling := false
	origin, generation := o.c.F, o.generation
	result.Frames = func(next action.Action) int {
		base := baseline(next)
		// Hitlag keeps an animation active beyond the graph's final world
		// frame. Continue sampling only for that exact player animation. A
		// resource acquired during the extra frames can change the window.
		if sampling || src != o.src && (generation != o.generation ||
			o.c.Player.CurrentState() == action.Idle || o.c.Player.CurrentStateStart() != origin ||
			o.c.Player.Active() != o.owner.Index()) {
			return base
		}
		sampling = true
		defer func() { sampling = false }()
		v := sampledInputs{p: o.port, node: m.Node, inputs: m.Inputs}
		if next > 0 && next < action.EndActionType && v.flag("liveCancel", m.LiveCancel) {
			k := "after_" + next.String()
			if m.Inputs.has(k) {
				base = v.integer(k, m.Cancel[next.String()], 0, maxActionFrames)
				if m.Speed {
					base = frames.AtkSpdAdjust(base, speed)
				}
			}
		}
		shift := v.integer("liveShift", 0, -3600, 3600)
		limit := total
		if o.length > 0 && (o.vars["casting"] != 0 || src != o.src) {
			limit = o.length
		}
		// For example, falling can outlast the current animation. The player
		// may enter idle before the requested transition becomes available.
		if v.flag("waitPastEnd", false) {
			limit = maxActionFrames
		}
		return min(limit, max(0, base+shift))
	}

}

func (a *customActor) AnimationStartDelay(k info.AnimationDelayKey) int {
	if o := a.graphs["attack1"]; o != nil && o.spec.Motion != nil && len(o.spec.Motion.Support) == 2 {
		slot, key := 0, "supportA"
		switch k {
		case info.AnimationXingqiuN0StartDelay:
		case info.AnimationYelanN0StartDelay:
			slot, key = 1, "supportB"
		default:
			return a.Character.AnimationStartDelay(k)
		}
		base := o.spec.Motion.Support[slot]
		// Reading a support delay through an object property can re-enter
		// this method. A nested read observes the authored base delay.
		if a.samplingSupport || o.port == nil || !o.spec.Motion.Inputs.has(key) {
			return base
		}
		a.samplingSupport = true
		defer func() { a.samplingSupport = false }()
		return o.motionFrame(nil, key, base, 600)
	}
	return a.Character.AnimationStartDelay(k)
}

func (a *customActor) NextQueueItemIsValid(k keys.Char, next action.Action, p map[string]int) error {
	last := a.Core.Player.LastAction
	if last.Char == a.Index() && last.Type == a.blockSource && next > 0 && next < action.EndActionType && a.blockNext[next] {
		return fmt.Errorf("%s本次动作禁止接续%s", last.Type.DisplayName(), next.DisplayName())
	}
	var slot string
	switch a.Core.Player.CurrentState() {
	case action.SkillState:
		slot = "skill"
	case action.BurstState:
		slot = "burst"
	case action.ChargeAttackState:
		slot = "charge"
	case action.DashState:
		slot = "dash"
	case action.WalkState:
		slot = "walk"
	case action.JumpState:
		slot = "jump"
	case action.AimState:
		slot = "aim"
	}
	if o := a.graphs[slot]; o != nil && o.spec.Motion != nil && next > 0 && next < action.EndActionType && contains(o.spec.Motion.Deny, next.String()) {
		return fmt.Errorf("%s期间无法接续%s", o.name, next.DisplayName())
	}
	if o := a.graphs["charge"]; next == action.ActionCharge && o != nil && o.spec.Motion != nil {
		m := o.spec.Motion
		switch {
		case m.DirectCharge || o.motionFrame(p, "chargePass", 0, 1) == 1:
			return nil
		case m.ChargeRule == "afterNormal":
			if a.Core.Player.LastAction.Type != action.ActionAttack {
				return player.ErrInvalidChargeAction
			}
			return nil
		case m.ChargeRule == "chain" || m.ChargeRule == "noLast":
			if a.NormalCounter == 0 && (m.ChargeRule == "chain" || a.Core.Player.LastAction.Type == action.ActionAttack) {
				return player.ErrInvalidChargeAction
			}
			return nil
		}
	}
	return a.Character.NextQueueItemIsValid(k, next, p)
}

// Channel timing is separate from the attack program. "beams" is retained as
// a script alias for count so existing rotations can be replayed unchanged.
func (o *abilityOverride) channel(p map[string]int) (action.Info, error) {
	m := o.spec.Motion
	o.inputs = p
	if m.Inputs.has("canStart") {
		v := sampledInputs{p: o.port, node: m.Node, inputs: m.Inputs}
		if !v.flag("canStart", true) {
			return action.Info{}, fmt.Errorf("「%s」起手条件未满足，请检查动作参数和「动作衔接」节点 %s", o.name, m.Node)
		}
	}
	limit := int(o.eval(m.Limit))
	if limit < 1 || limit > 256 {
		return action.Info{}, fmt.Errorf("持续动作段数上限需在 1 至 256 之间")
	}
	count, given := p["beams"]
	if x, ok := p["count"]; ok {
		if given {
			return action.Info{}, fmt.Errorf("不能重复指定段数")
		}
		count, given = x, true
	}
	hold, explicit := p["frames"]
	if given && explicit {
		return action.Info{}, fmt.Errorf("重击段数和持续帧数不能同时指定")
	}
	if !given {
		count = limit
	}
	if count < 1 || count > limit {
		return action.Info{}, fmt.Errorf("重击段数需在 1 至 %d 之间", limit)
	}
	if !explicit {
		hold = count * o.spec.BeamRate
	}
	if hold < 1 || hold > 10800 {
		return action.Info{}, fmt.Errorf("重击持续帧数需在 1 至 10800 之间")
	}
	if o.vars["casting"] != 0 {
		o.finish(true)
	}
	o.frames = explicit
	o.consumed = nil
	o.waiting = nil
	o.src++
	o.generation++
	if o.tape() != nil {
		o.castInputs(p)
	}
	o.beginVariables()
	first := o.spec.FirstTick
	if o.eval(m.Alternate) != 0 {
		first = o.spec.OverdriveFirstTick
	}
	switch o.c.Player.CurrentState() {
	case action.Idle, action.JumpState, action.DashState, action.SwapState:
		first += o.spec.Windup
	}
	src := o.src
	o.localWrite("shots", 0, o.spec.Addr, "施放开始")
	o.localWrite("casting", 1, o.spec.Addr, "施放开始")
	o.localWrite("maxBeams", limit, o.spec.Addr, "施放开始")
	o.first = o.c.F + first
	o.end = o.first + hold
	o.length = hold
	o.impact = &impactState{applications: o.impact.applications, cast: o.impact.cast}
	o.impact.begin()
	o.lifecycle("begin")
	o.scheduleCues()
	o.startTimeline(src)
	o.c.Tasks.Add(func() {
		if o.src != src {
			return
		}
		o.active = true
		o.enterMode(o.eval(m.Alternate) != 0, src, 0)
	}, first)
	o.c.Tasks.Add(func() { o.exit(src) }, first+hold+1)
	length := func(k action.Action) int {
		tail := m.Queue
		if k > 0 && k < action.EndActionType {
			if v, ok := m.Cancel[k.String()]; ok {
				tail = v
			}
		}
		return first + o.length + 1 + tail
	}
	return action.Info{Frames: length, AnimationLength: length(action.ActionCharge), State: action.ChargeAttackState, CanQueueAfter: first,
		OnRemoved: func(_ action.AnimationState) {
			if o.src == src {
				o.finish(o.c.F <= o.end)
			}
		}}, nil
}

// Independent points reserve their place in the selected queue at cast
// start. World events ignore hitlag, character events follow their owner.
// Replaying the same ability never mutates a newer cast's private variables.
func (o *abilityOverride) scheduleCues() {
	locals, inputs, src := o.shared, o.inputs, o.src
	for _, e := range o.spec.Timeline {
		if !e.Owner && !e.World {
			continue
		}
		fire := func() {
			prior, prev := o.shared, o.inputs
			o.shared, o.inputs = locals, inputs
			defer func() { o.shared, o.inputs = prior, prev }()
			o.timelineEvent(e, src, e.Frame)
		}
		switch {
		case e.Frame == 0:
			fire()
		case e.World:
			o.c.Tasks.Add(fire, e.Frame)
		default:
			o.owner.QueueCharTask(fire, e.Frame)
		}
	}
}

// Read the predecessor state and the incoming parameters before the new
// action's start handlers can change them. A shared compiled graph is immutable.
// These inputs are consumed before perform() starts the new action. Do not
// sample using the previous cast's argument map or keep the temporary scope.
func (o *abilityOverride) motionFrame(args map[string]int, key string, fallback, limit int) int {
	if o == nil || o.spec.Motion == nil || !o.spec.Motion.Inputs.has(key) {
		return fallback
	}
	prior := o.inputs
	o.inputs = args
	defer func() { o.inputs = prior }()
	p := o.spec.Motion
	v := sampledInputs{p: o.port, node: p.Node, inputs: p.Inputs}
	return v.integer(key, fallback, 0, limit)
}

// A follow-up can have its own cost without consuming or resetting the
// regular cooldown. Read both from the current attempt, including while
// queued. A special realm resource still owns payment for its own burst.
func (a *customActor) burstPayment(args map[string]int) (cost float64, follow, valid bool) {
	o := a.graphs["burst"]
	if o == nil || o.spec.Motion == nil {
		return a.EnergyMax, false, true
	}
	prior := o.inputs
	o.inputs = args
	defer func() { o.inputs = prior }()
	p := o.spec.Motion
	v := sampledInputs{p: o.port, node: p.Node, inputs: p.Inputs}
	cost = v.get("energyCost", a.EnergyMax, 0, a.EnergyMax, false)
	follow = v.flag("burstFollowup", false)
	return cost, follow, !v.bad
}

// Initialization is the only time an input can set the charge capacity.
// A later recast must never refill a partially consumed cooldown queue.
func (a *customActor) initialCharges() {
	if o := a.graphs["skill"]; o != nil && o.spec.Motion != nil && (o.spec.Motion.Inputs.has("initialCharges") || o.spec.Motion.Inputs.has("specialCharges")) {
		p := o.spec.Motion
		v := sampledInputs{p: o.port, node: p.Node, inputs: p.Inputs}
		for _, entry := range []struct {
			key    string
			action action.Action
		}{{"initialCharges", action.ActionSkill}, {"specialCharges", action.ActionSpecialSkill}} {
			if p.Inputs.has(entry.key) {
				count := v.integer(entry.key, 1, 1, 9)
				if !v.bad {
					a.SetNumCharges(entry.action, count)
				}
			}
		}
	}
}
func (a *customActor) actionCooldown(slot string, kind action.Action, duration int, args map[string]int) {
	delay := 0
	if o := a.graphs[slot]; o != nil && o.spec.Motion != nil {
		duration = o.motionFrame(args, "cooldown", duration, 36000)
		delay = o.motionFrame(args, "cooldownDelay", o.spec.Motion.CooldownDelay, 3600)
	}
	paired := kind == action.ActionSkill && a.hasParallelCD()
	secondary := 0
	if paired {
		secondary = a.graphs[slot].motionFrame(args, "parallelCD", 1, 36000)
	}
	if duration == 0 && !paired || a.Core.GraphErr != nil {
		return
	}
	start := func() {
		// A paired action samples both lengths at cast start, then starts only
		// queues with a charge left. Never overwrite a running single charge.
		if paired && a.Character.Charges(action.ActionSpecialSkill) > 0 {
			a.SetCD(action.ActionSpecialSkill, secondary)
		}
		if duration == 0 {
			return
		}
		if a.Character.Charges(kind) < 1 {
			if !paired {
				bus(a.Core).fail("动作 %s 冷却起算时已无可用次数，请检查起算延迟", slot)
			}
			return
		}
		a.SetCD(kind, duration)
	}
	if delay == 0 {
		start()
	} else {
		a.Core.Tasks.Add(start, delay)
	}
}

func (a *customActor) hasParallelCD() bool {
	o := a.graphs["skill"]
	return o != nil && o.spec != nil && o.spec.Motion != nil && o.spec.Motion.Inputs.has("parallelCD")
}

// The graph explicitly spends alternate charges. Only the currently
// presented button shares effects that reset or shorten the base skill.
func (a *customActor) hasSpecialCharges() bool {
	o := a.graphs["skill"]
	return o != nil && o.spec != nil && o.spec.Motion != nil && o.spec.Motion.Inputs.has("specialCharges")
}

// External changes normally reach both linked queues. A replacement skill
// may instead own the button exclusively and leave the original CD untouched.
// Sample once, before either queue changes the condition.
func (a *customActor) cooldownQueues(k action.Action) (original, special bool) {
	if k != action.ActionSkill {
		return true, false
	}
	if a.hasParallelCD() {
		return true, true
	}
	if !a.hasSpecialCharges() {
		return true, false
	}
	active, _ := a.followupState(false, nil)
	if !active {
		return true, false
	}
	return a.graphs["skill"].motionFrame(nil, "specialOnly", 0, 1) == 0, true
}

func (a *customActor) ReduceActionCooldown(k action.Action, frames int) {
	original, special := a.cooldownQueues(k)
	if original {
		a.Character.ReduceActionCooldown(k, frames)
	}
	if special {
		a.Character.ReduceActionCooldown(action.ActionSpecialSkill, frames)
	}
}

func (a *customActor) ResetActionCooldown(k action.Action) {
	original, special := a.cooldownQueues(k)
	if original {
		a.Character.ResetActionCooldown(k)
	}
	if special {
		a.Character.ResetActionCooldown(action.ActionSpecialSkill)
	}
}

func (o *abilityOverride) sampleMotion(move *Move, args map[string]int) *MotionSpec {
	p := o.spec.Motion
	if p == nil || p.Channel || len(p.Inputs) == 0 && p.Length == 0 {
		return p
	}
	previous := o.inputs
	o.inputs = args
	defer func() { o.inputs = previous }()
	v := sampledInputs{p: o.port, node: p.Node, inputs: p.Inputs}
	q := *p
	if !v.flag("canStart", true) {
		bus(o.c).fail("「%s」起手条件未满足，请检查动作参数和「动作衔接」节点 %s", move.Name, p.Node)
	}
	if p.Length > 0 {
		move.Frames = p.Length
	}
	move.Frames = v.integer("length", move.Frames, 1, maxActionFrames)
	if move.Frames <= move.Hit {
		bus(o.c).fail("节点 %s 动作总帧必须晚于入口帧", p.Node)
	}
	q.Speed = v.flag("speed", p.Speed)
	q.segmented = v.flag("segmented", false)
	q.supportOnce = v.flag("supportOnce", false)
	if p.Inputs.has("aimRelease") {
		if release := v.integer("aimRelease", 0, 0, maxActionFrames); release > 0 {
			w := action.AimWindow{
				Release: release, Turn: v.get("aimTurn", 0, 0, 180, false),
				Start:  v.integer("aimStart", 0, 0, maxActionFrames),
				Radius: v.get("aimRadius", 0, 0, 120, false),
				Angle:  v.get("aimAngle", 360, 1, 360, false),
			}
			w.Full = v.integer("aimFull", w.Start, 0, maxActionFrames)
			// An early release before the guide reaches full size is valid.
			if w.Full < w.Start || release >= move.Frames {
				bus(o.c).fail("节点 %s 瞄准满幅帧不能早于起始帧，松手帧须早于收招", p.Node)
			} else {
				q.aim = o.c.NewAimWindow(w)
			}
		}
	}
	q.normalAsSkill = v.flag("normalAsSkill", false)
	q.normalAsCharge = v.flag("normalAsCharge", false)
	if p.Inputs.has("actionState") {
		q.actionState = action.AnimationState(v.integer("actionState", 1, 1, int(action.WalkState)))
	}
	q.burstAsPlunge = v.flag("burstAsPlunge", false)
	if q.normalAsSkill && q.normalAsCharge {
		bus(o.c).fail("节点 %s 不能同时选用重击与战技动作状态", p.Node)
	}
	q.Queue = v.integer("queue", p.Queue, 0, maxActionFrames)
	if p.Inputs.has("nextNormal") && o.actor != nil {
		q.nextNormal = v.integer("nextNormal", 0, 0, o.actor.def.Normals)
	}
	// A conditional ban is a property of this cast, sampled before its
	// initial effects change resources or action arguments.
	for _, k := range lockActions {
		if v.flag("block_"+k, false) {
			q.blocked = append(q.blocked, action.StringToAction(k))
		}
	}
	q.Normalized = nil
	q.Cancel = make(map[string]int, len(p.Cancel))
	for _, k := range slices.Sorted(maps.Keys(p.Cancel)) {
		q.Cancel[k] = v.integer("after_"+k, p.Cancel[k], 0, maxActionFrames)
		if v.flag("normalized_"+k, slices.Contains(p.Normalized, k)) {
			q.Normalized = append(q.Normalized, k)
		}
	}
	return &q
}

// Overlay the readiness of a follow-up without pausing, consuming or resetting
// the original charge queue. Nested reads of the action's own cooldown or
// charges resolve to the base queue. Never leak the last cast's parameters.
func (a *customActor) skillFollowup(p map[string]int) (bool, int) { return a.followupState(false, p) }

// The action gate and the cooldown gauge may be independent. A temporary
// alternate action does not necessarily replace the underlying skill icon.
func (a *customActor) followupState(gauge bool, p map[string]int) (bool, int) {
	o := a.graphs["skill"]
	if o == nil || o.spec.Motion == nil || !o.spec.Motion.Inputs.has("followup") || o.port == nil || a.samplingFollowup {
		return false, 0
	}
	a.samplingFollowup = true
	previous := o.inputs
	// The gate samples the queued input, whereas the gauge previews an
	// unmodified button. Neither may read or overwrite the previous cast.
	o.inputs = p
	defer func() { a.samplingFollowup = false; o.inputs = previous }()
	motion := o.spec.Motion
	sample := sampledInputs{p: o.port, node: motion.Node, inputs: motion.Inputs}
	if !sample.flag("followup", false) || gauge && sample.flag("keepCooldown", false) {
		return false, 0
	}
	if a.hasSpecialCharges() {
		if gauge {
			return true, a.Character.Cooldown(action.ActionSpecialSkill)
		}
		if sample.flag("freeFollowup", false) || a.Character.Charges(action.ActionSpecialSkill) > 0 {
			return true, 0
		}
		return true, max(1, a.Character.Cooldown(action.ActionSpecialSkill))
	}
	if a.hasParallelCD() {
		if a.Character.Charges(action.ActionSpecialSkill) > 0 {
			return true, 0
		}
		return true, max(1, a.Character.Cooldown(action.ActionSpecialSkill))
	}
	return true, sample.integer("followupCD", 0, 0, 36000)
}

func (a *customActor) Charges(k action.Action) int {
	if k == action.ActionSkill {
		if active, _ := a.followupState(true, nil); active {
			if a.hasParallelCD() || a.hasSpecialCharges() {
				return a.Character.Charges(action.ActionSpecialSkill)
			}
			return 1
		}
	}
	return a.Character.Charges(k)
}

func (a *customActor) Cooldown(k action.Action) int {
	if k == action.ActionSkill {
		if active, cd := a.followupState(true, nil); active {
			return cd
		}
	}
	return a.Character.Cooldown(k)
}

// A delayed command may only retime the currently executing animation.
// Stop callbacks check the latest deadline, so extending a shortened action
// (or replacing it entirely) never lets an old completion close a new cast.
func (o *abilityOverride) resizeAction(src int, n float64, queue int, node string) {
	if o.actor == nil || src != o.src || o.vars["casting"] == 0 || o.clock != nil || o.finishing || o.spec.Motion != nil && o.spec.Motion.Channel {
		return
	}
	if cast := o.strikeState(); cast != nil && cast.ended {
		return
	}
	origin := o.end - o.length + 1
	if origin >= o.c.F || o.c.Player.CurrentStateStart() != origin || o.c.Player.Active() != o.owner.Index() {
		return
	}
	if n < 1 || n > maxActionFrames || float64(int(n)) != n || queue < 0 || queue > int(n) {
		bus(o.c).fail("节点 %s 动作总帧应为 1 至 %d 的整数，且不早于排队帧", node, maxActionFrames)
		return
	}
	total := max(o.c.F-origin+1, int(n))
	o.length, o.end = total, origin+total-1
	o.c.Player.SetActionLength(total, queue)
	o.c.Tasks.Add(func() {
		if src == o.src && o.c.F > o.end {
			o.finish(false)
		}
	}, o.end-o.c.F+1)
}
