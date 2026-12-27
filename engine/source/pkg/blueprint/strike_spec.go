package blueprint

import (
	"fmt"
	"maps"
	"math"
	"reflect"
	"slices"
)

// Launch v2 is one instruction. Its pure, typed inputs are captured before
// the first snapshot or ICD check. Unversioned documents keep their ABI.
type StrikeCallbacks struct {
	Prepare, Before, Ready, Submitted, Contact, Applied, Missed, Complete, Rejected []CharAction
}

var strikeCenters = []string{"owner", "primary", "victim", "current", "origin", "fixed", "object", "target", "impact", "towardObject", "currentVictim", "ownerImpact"}
var strikeICDs = []string{"none", "normal", "skill", "burst", "sweep", "beam", "plunge", "charge", "normalExtra", "lisa", "mona", "klee", "projection", "mirrorCharge", "frostCharge", "boltCharge", "poleCharge", "dash", "rangedAmber", "rangedSigewinne", "rangedVenti", "breakthrough", "cluster", "lyneyHat", "lyneyFire", "rain", "custom"}
var strikeOrders = []string{"native", "near", "far", "key", "reverse", "random", "highestHP"}
var strikeTiming = []string{"impact", "lock"}
var strikeClocks = []string{"delay", "travel"}

// The editor and other importers may emit wired constants. Reject malformed
// wires at load time, but keep context-dependent values on the rejected arm.
type strikeBound struct {
	low, high float64
	whole     bool
}

func (b strikeBound) check(port string, e *Expr) error {
	if e == nil {
		return nil
	}
	if err := validateExpr(*e, 0); err != nil {
		return fmt.Errorf("攻击参数 %s 无效: %w", port, err)
	}
	if v := literal(e); v != nil && (!(*v >= b.low && *v <= b.high) || b.whole && math.Trunc(*v) != *v) {
		return fmt.Errorf("攻击参数 %s 超出范围或类型无效，收到 %g，范围 %g 至 %g", port, *v, b.low, b.high)
	}
	return nil
}

var launchInputs = map[string]strikeBound{
	"windowDuration": {1, 3600, true}, "windowStep": {1, 3600, true}, "windowLock": {1, 36000, true}, "windowCap": {0, 3600, true}, "windowSweep": {0, 1, true}, "windowCast": {0, 1, true},
	"orbitRadius": {0, 120, false}, "orbitPhase": {-360, 360, false}, "orbitDuration": {1, 3600, true},
	"orbitPeriod": {1, 3600, true}, "orbitLock": {1, 3600, true}, "orbitReverse": {0, 1, true},
	"icdTag": {0, float64(len(strikeTagChoices) - 1), true}, "icdGroup": {0, float64(len(strikeGroupChoices) - 1), true},
	"snapshotElement": {0, 7, true}, "snapshotWhen": {0, 1, true}, "snapshotScale": {0, 1e6, false},
	"snapshotCR": {-1e6, 1e6, false}, "snapshotCD": {-1e6, 1e6, false},
	"center": {0, float64(len(strikeCenters) - 1), true}, "order": {0, float64(len(strikeOrders) - 1), true},
	"clock": {0, 1, true}, "timing": {0, 1, true}, "limit": {0, 64, true},
	"boundFlight": {0, 1, true}, "keepCallbacks": {0, 1, true}, "icd": {0, float64(len(strikeICDs) - 2), true}, "delay": {0, 3600, true}, "snapshot": {0, 3600, true}, "skipStats": {0, 1, true}, "inheritStats": {0, 1, true},
	"attacker": {1, 4, true}, "finalPulse": {0, 1, true},
	"payload": {-1e12, 1e12, false}, "hitlag": {0, 360, false}, "factor": {0, 1, false}, "blunt": {0, 1, true}, "defenseHalt": {0, 1, true}, "headshotOnly": {0, 1, true},
	"poise": {0, 9999, false}, "alternatePoise": {0, 9999, false}, "noImpulse": {0, 1, true},
}
var areaInputs = map[string]strikeBound{
	"shape": {0, 2, true}, "width": {0, 120, false}, "length": {.01, 120, false}, "angle": {1, 360, false}, "rotation": {-360, 360, false},
	"offsetX": {-120, 120, false}, "offsetY": {-120, 120, false}, "limit": {0, 64, true}, "rotate": {0, 1, true},
}
var strikeTags = append(slices.Clone(attackKinds), "weapon", "nonStat", "untyped", "lunarbloom", "directlunarcharged", "directlunarcrystallize", "hold")
var damageInputs = map[string]strikeBound{"ignoreDefense": {0, 1, false}, "flat": {-1e12, 1e12, false}, "bonus": {-1e6, 1e6, false}, "strikeKind": {0, 3, true}, "weakPoint": {0, 1, true}, "nightsoul": {0, 1, true}, "plungeImpact": {0, 1, true}, "arkhe": {0, 2, true}, "scaling": {0, 3, true}, "deployable": {0, 1, true}, "ignoreInfusion": {0, 1, true}, "split": {0, 1, true}, "tag": {0, float64(len(strikeTags) - 1), true}, "element": {0, 7, true}, "beam": {0, 1, true}}
var auraInputs = map[string]strikeBound{"gadgetUnits": {0, 4, false}, "element": {0, 6, true}, "units": {0, 4, false}, "frames": {0, 36000, true}, "every": {1, 1000, true}, "timerOnly": {0, 1, true}}

func checkStrikeInputs(m nodeInputs, allowed map[string]strikeBound) error {
	if len(m) == 0 {
		return nil
	}
	for _, key := range slices.Sorted(maps.Keys(m)) {
		b, ok := allowed[key]
		if !ok {
			return fmt.Errorf("节点没有输入端口 %q", key)
		}
		e := m[key]
		if err := b.check(key, &e); err != nil {
			return err
		}
	}
	return nil
}
func fixedStrikeInput(m nodeInputs, key string, fallback float64) *float64 {
	if e, ok := m[key]; ok {
		return literal(&e)
	}
	return &fallback
}

func (p *LaunchSpec) damaging() bool { return p.Damage.Tag != "" }

// Orbit is an alternative to a single delayed collision. Validate connected
// values again once per cast, before scheduling or capturing any targets.
func (p *LaunchSpec) validateOrbit(sampled bool) error {
	if p.Orbit == nil {
		for _, key := range []string{"orbitRadius", "orbitPhase", "orbitDuration", "orbitPeriod", "orbitLock", "orbitReverse"} {
			if p.Inputs.has(key) {
				return fmt.Errorf("%s 需要环绕设置", key)
			}
		}
		return nil
	}
	if !p.Orbit.Valid() {
		return fmt.Errorf("环绕半径、相位、持续帧、每圈帧数或同目标间隔无效")
	}
	a := p.Area
	if !p.damaging() || p.NativeBeam || p.Targets != nil || p.SetOnly || p.Index != nil || p.Travel != "" ||
		p.BoundFlight && (sampled || !p.Inputs.has("boundFlight")) ||
		p.Center != "owner" && (sampled || !p.Inputs.has("center")) ||
		p.Timing != "impact" && (sampled || !p.Inputs.has("timing")) ||
		p.Limit != 0 && (sampled || !p.Inputs.has("limit")) ||
		p.Order != "native" && (sampled || !p.Inputs.has("order")) ||
		a.Pick != "all" && (sampled || !a.Inputs.has("rotate")) ||
		a.Limit != 0 && (sampled || !a.Inputs.has("limit")) ||
		a.Shape != "circle" && (sampled || !a.Inputs.has("shape")) ||
		a.OffsetX != 0 && (sampled || !a.Inputs.has("offsetX")) ||
		a.OffsetY != 0 && (sampled || !a.Inputs.has("offsetY")) {
		return fmt.Errorf("环绕攻击需要伤害请求、前台为中心、命中时判定、无偏移圆形和默认选取全部目标")
	}
	return nil
}

// A center sampled at contact is independent of attribute snapshot time.
// A locked target list or a selection-only probe never rechecks geometry.
func (p *LaunchSpec) impactCenterConflict(sampled bool) bool {
	return p.Center == "ownerImpact" && (sampled || !p.Inputs.has("center")) &&
		(p.SetOnly || p.Timing == "lock" && (sampled || !p.Inputs.has("timing")))
}

const impactCenterError = "命中时的前台位置需要空间范围和命中时判定，不能预先锁定目标"

func (p *LaunchSpec) validateStrike() error {
	if p.impactCenterConflict(false) {
		return fmt.Errorf("%s", impactCenterError)
	}
	if err := p.checkView(false); err != nil {
		return err
	}
	if err := p.validateWindow(false); err != nil {
		return err
	}
	if err := p.validateOrbit(false); err != nil {
		return err
	}
	if p.Probe == "" || (p.SetOnly && p.Targets == nil) {
		return fmt.Errorf("判定需要空间范围或候选集合")
	}
	if p.Targets != nil {
		if err := p.Targets.check(0); err != nil {
			return err
		}
	}
	if err := checkStrikeInputs(p.Inputs, launchInputs); err != nil {
		return err
	}
	if err := checkStrikeInputs(p.Area.Inputs, areaInputs); err != nil {
		return err
	}
	if err := checkStrikeInputs(p.Damage.Inputs, damageInputs); err != nil {
		return err
	}
	if err := (strikeBound{0, 1e9, true}).check("index", p.Index); err != nil {
		return err
	}
	if err := (strikeBound{0, 2, true}).check("reaction", &p.Reaction); err != nil {
		return err
	}
	a := p.Area
	if !contains([]string{"circle", "box", "fan"}, a.Shape) || !contains([]string{"all", "rotate"}, a.Pick) || a.Limit < 0 || a.Limit > 64 || !a.validWidth() || math.Abs(a.OffsetX) > 120 || math.Abs(a.Rotation) > 360 || math.Abs(a.OffsetY) > 120 || a.Shape == "box" && (a.Length <= 0 || a.Length > 120) || a.Shape == "fan" && (a.Angle <= 0 || a.Angle > 360) {
		return fmt.Errorf("判定范围无效")
	}
	if !contains(strikeCenters, p.Center) || !contains(strikeTiming, p.Timing) || !contains(strikeOrders, p.Order) || p.Limit < 0 || p.Limit > 64 {
		return fmt.Errorf("判定的中心、时点或选取规则无效")
	}
	clock := fixedStrikeInput(p.Inputs, "clock", num(p.Clock == "travel"))
	if p.StoredStats != "" && (p.InheritStats && !p.Inputs.has("inheritStats") || p.SkipStats && !p.Inputs.has("skipStats")) {
		return fmt.Errorf("已保存面板不能与跳过面板、继承上次攻击快照同时使用")
	}
	if p.InheritStats && p.SkipStats && !p.Inputs.has("inheritStats") && !p.Inputs.has("skipStats") {
		return fmt.Errorf("不能同时跳过面板和继承快照")
	}
	snap := fixedStrikeInput(p.Inputs, "snapshot", float64(p.Snapshot))
	delay := fixedStrikeInput(p.Inputs, "delay", float64(p.Delay))
	if !contains(strikeClocks, p.Clock) || p.Snapshot < 0 || p.Delay < 0 || p.Snapshot > 3600 || p.Delay > 3600 || clock != nil && *clock == 0 && snap != nil && delay != nil && *snap > *delay {
		return fmt.Errorf("快照或飞行时间无效")
	}
	if p.KeepCallbacks && p.BoundFlight && !p.Inputs.has("keepCallbacks") && !p.Inputs.has("boundFlight") {
		return fmt.Errorf("随实例取消和退场后继续回调不能同时开启")
	}
	if p.Role != "" && p.Role != "main" && p.Role != "follow" {
		return fmt.Errorf("攻击标签无效")
	}
	if p.Damage.Delay != 0 || p.Units != 0 {
		return fmt.Errorf("延迟及附着不能重复设置")
	}
	if p.damaging() {
		h := p.Damage
		if !contains([]string{"", "atk", "def", "hp", "em"}, h.Scaling) {
			return fmt.Errorf("未知倍率属性 %q", h.Scaling)
		}
		if !contains([]string{"", "pneuma", "ousia"}, h.Arkhe) {
			return fmt.Errorf("未知始基力 %q", h.Arkhe)
		}
		if !contains([]string{"", "slash", "spear", "pierce"}, h.StrikeKind) || h.IgnoreDefense < 0 || h.IgnoreDefense > 1 || math.IsNaN(h.IgnoreDefense) || math.Abs(h.Flat) > 1e12 || math.Abs(h.Bonus) > 1e6 {
			return fmt.Errorf("基础伤害、伤害加成或打击类型无效")
		}
		if !contains(attackElements, h.Element) || !contains(strikeTags, h.Tag) || validateExpr(h.Mult, 0) != nil {
			return fmt.Errorf("伤害请求类型、元素或倍率无效")
		}
	} else if p.Aura == nil {
		return fmt.Errorf("发射攻击至少需要伤害或附着")
	} else if p.StoredStats != "" || p.InheritStats || p.SkipStats || p.Damage.IgnoreDefense != 0 || p.Damage.Flat != 0 || p.Damage.Bonus != 0 || p.Damage.StrikeKind != "" || p.Damage.IgnoreInfusion || p.NoImpulse || p.HeadshotOnly || p.Damage.WeakPoint || p.Damage.Nightsoul || p.Damage.PlungeImpact || p.Damage.Arkhe != "" || p.Damage.Scaling != "" || p.Damage.Deployable || p.Damage.Split || p.Snapshot != 0 || p.Hitlag != 0 || p.Factor != 0 || p.Damage.Poise != 0 || p.AlternatePoise != 0 || p.Blunt || p.DefenseHalt || p.Damage.Beam || p.NativeBeam || !reflect.ValueOf(p.Reaction).IsZero() || len(p.Damage.Inputs) != 0 || p.Role == "follow" {
		return fmt.Errorf("单独附着不能设置伤害专属参数")
	}
	if !p.damaging() {
		for _, id := range []string{"snapshotElement", "snapshotWhen", "snapshotScale", "snapshotCR", "snapshotCD", "snapshot", "skipStats", "inheritStats", "hitlag", "factor", "poise", "alternatePoise", "noImpulse", "blunt", "defenseHalt", "headshotOnly", "beam"} {
			if _, ok := p.Inputs[id]; ok {
				return fmt.Errorf("单独附着不能设置 %s", id)
			}
		}
	}
	if p.Hitlag < 0 || p.Hitlag > 360 || p.Factor < 0 || p.Factor > 1 || p.Damage.Poise < 0 || p.Damage.Poise > 9999 || p.AlternatePoise < 0 || p.AlternatePoise > 9999 {
		return fmt.Errorf("削韧、卡肉或反应设置无效")
	}
	if p.Inputs.has("snapshotWhen") && !p.Inputs.has("snapshotElement") {
		return fmt.Errorf("快照元素条件缺少覆盖元素")
	}
	if p.Inputs.has("snapshotElement") && p.Aura != nil && p.Aura.Element != "damage" {
		return fmt.Errorf("快照时覆盖元素要求附着跟随伤害元素")
	}
	if p.ICD == "pair" {
		if p.ICDTag < 0 || p.ICDTag >= len(strikeTagChoices) || p.ICDGroup < 0 || p.ICDGroup >= len(strikeGroupChoices) || p.Inputs.has("icd") {
			return fmt.Errorf("附着标签与冷却规则需要分别指定，不能同时指定预设")
		}
	} else if p.ICDTag != 0 || p.ICDGroup != 0 || p.Inputs.has("icdTag") || p.Inputs.has("icdGroup") {
		return fmt.Errorf("只有组合模式可直接指定附着标签与冷却规则")
	} else if !contains(strikeICDs, p.ICD) {
		return fmt.Errorf("附着冷却组无效")
	}
	if r := p.Aura; r != nil {
		if err := checkStrikeInputs(r.Inputs, auraInputs); err != nil {
			return err
		}
		if r.Element == "damage" && r.Inputs.has("element") {
			return fmt.Errorf("跟随伤害元素时不能再指定附着元素")
		}
		if u := fixedStrikeInput(r.Inputs, "units", r.Units); r.Element != "damage" && u != nil && *u < 0.01 {
			return fmt.Errorf("元素附着量不能低于 0.01")
		}
		if p.ICD == "custom" && p.Inputs.has("icd") {
			return fmt.Errorf("自定义附着冷却不能再连接原生冷却组")
		}
		if !contains(attackElements[:7], r.Element) && !(r.Element == "damage" && p.damaging()) || r.GadgetUnits < 0 || r.GadgetUnits > 4 || r.Units < 0 || r.Units > 4 || r.Units == 0 && r.Element != "damage" {
			return fmt.Errorf("元素附着请求无效")
		}
		if p.damaging() && r.Element != "damage" && r.Element != p.Damage.Element && !p.Damage.Inputs.has("element") && !r.Inputs.has("element") {
			return fmt.Errorf("伤害与附着元素不同")
		}
		if p.ICD == "custom" && (!objectKey(r.Group) || r.Frames < 0 || r.Frames > 36000 || r.Every < 1 || r.Every > 1000) {
			return fmt.Errorf("自定义附着冷却无效")
		}
		if p.ICD != "custom" && (r.Group != "" || r.Frames != 0 || r.Every != 0 || r.TimerOnly || r.Inputs.has("frames") || r.Inputs.has("every") || r.Inputs.has("timerOnly")) {
			return fmt.Errorf("原生和自定义附着冷却不可同时使用")
		}
	} else if p.ICD != "none" || p.Inputs.has("icd") {
		return fmt.Errorf("冷却组需要附着请求")
	}
	return nil
}

type strikeError struct {
	code               int
	node, port, detail string
}

func (e *strikeError) fail(code int, node, port, detail string) {
	if e.code == 0 {
		e.code, e.node, e.port, e.detail = code, node, port, detail
	}
}
func (e *strikeError) bounds(node, port string, x float64) {
	e.fail(1, node, port, fmt.Sprintf("非法输入 %g", x))
}
func (p *LaunchSpec) site(port, fallback string) string {
	if id := p.Sites[port]; id != "" {
		return id
	}
	return fallback
}

func (o *abilityOverride) sampleStrike(a CharAction, err *strikeError) (LaunchSpec, float64, int) {
	p := *a.Launch
	h := &p.Damage
	reject := func(n, k string, x float64) { err.bounds(p.site(k, n), k, x) }
	s := sampledInputs{p: o.port, node: a.Node, inputs: p.Inputs, reject: reject}
	p.payload = s.get("payload", 0, -1e12, 1e12, false)
	p.finalPulse = s.flag("finalPulse", false)
	if p.Inputs.has("attacker") {
		p.attacker = s.integer("attacker", 0, 1, len(o.c.Player.Chars()))
		if p.NativeBeam {
			err.fail(4, a.Node, "attacker", "角色专属射线不支持变更来源")
		}
	}
	p.Area, _ = o.port.resolveArea(p.Area, reject)
	p.Center = s.choice("center", p.Center, strikeCenters...)
	p.Timing = s.choice("timing", p.Timing, strikeTiming...)
	if p.impactCenterConflict(true) {
		err.fail(2, p.site("center", a.Node), "center", impactCenterError)
	}
	p.Order = s.choice("order", p.Order, strikeOrders...)
	p.Limit = s.integer("limit", p.Limit, 0, 64)
	if problem := p.checkView(true); problem != nil {
		err.fail(2, p.site("viewTargets", a.Node), "viewTargets", problem.Error())
	}
	p.Clock = s.choice("clock", p.Clock, strikeClocks...)
	p.Delay = s.integer("delay", p.Delay, 0, 3600)
	p.BoundFlight = s.flag("boundFlight", p.BoundFlight)
	p.KeepCallbacks = s.flag("keepCallbacks", p.KeepCallbacks)
	if p.Window != nil {
		m := *p.Window
		m.Duration = s.integer("windowDuration", m.Duration, 1, 3600)
		m.Step = s.integer("windowStep", m.Step, 1, 3600)
		m.Lock = s.integer("windowLock", m.Lock, 1, 36000)
		m.Cap = s.integer("windowCap", m.Cap, 0, 3600)
		m.Sweep = s.flag("windowSweep", m.Sweep)
		m.Cast = s.flag("windowCast", m.Cast)
		p.Window = &m
	}
	if p.Orbit != nil {
		m := *p.Orbit
		m.Radius = s.get("orbitRadius", m.Radius, 0, 120, false)
		m.Phase = s.get("orbitPhase", m.Phase, -360, 360, false)
		m.Duration = s.integer("orbitDuration", m.Duration, 1, 3600)
		m.Period = s.integer("orbitPeriod", m.Period, 1, 3600)
		m.Lock = s.integer("orbitLock", m.Lock, 1, 3600)
		m.Reverse = s.flag("orbitReverse", m.Reverse)
		p.Orbit = &m
		if problem := p.validateOrbit(true); problem != nil {
			err.fail(2, p.site("orbit", a.Node), "orbit", problem.Error())
		}
	}
	if p.BoundFlight && p.KeepCallbacks {
		err.fail(4, p.site("keepCallbacks", a.Node), "keepCallbacks", "随实例取消和退场后继续回调不能同时开启")
	}
	if p.BoundFlight && o.contextObject == nil {
		err.fail(4, p.site("boundFlight", a.Node), "boundFlight", "跟随实例的飞行需要召唤物、领域或周期上下文")
	}
	reaction := 0
	mult := 0.0
	if p.damaging() {
		v := sampledInputs{p: o.port, node: h.Node, inputs: h.Inputs, reject: reject}
		h.Element = v.choice("element", h.Element, attackElements...)
		h.Tag = v.choice("tag", h.Tag, strikeTags...)
		h.Beam = v.flag("beam", h.Beam)
		h.Nightsoul = v.flag("nightsoul", h.Nightsoul)
		h.PlungeImpact = v.flag("plungeImpact", h.PlungeImpact)
		h.Flat = v.get("flat", h.Flat, -1e12, 1e12, false)
		h.IgnoreDefense = v.get("ignoreDefense", h.IgnoreDefense, 0, 1, false)
		h.StrikeKind = v.choice("strikeKind", h.StrikeKind, "", "slash", "spear", "pierce")
		h.WeakPoint = v.flag("weakPoint", h.WeakPoint)
		h.Arkhe = v.choice("arkhe", h.Arkhe, "", "pneuma", "ousia")
		h.Scaling = v.choice("scaling", h.Scaling, "atk", "hp", "def", "em")
		h.Deployable = v.flag("deployable", h.Deployable)
		h.IgnoreInfusion = v.flag("ignoreInfusion", h.IgnoreInfusion)
		h.Split = v.flag("split", h.Split)
		p.Snapshot = s.integer("snapshot", p.Snapshot, 0, 3600)
		p.SkipStats = s.flag("skipStats", p.SkipStats)
		p.InheritStats = s.flag("inheritStats", p.InheritStats)
		h.Poise = s.get("poise", h.Poise, 0, 9999, false)
		p.AlternatePoise = s.get("alternatePoise", p.AlternatePoise, 0, 9999, false)
		p.Hitlag = s.get("hitlag", p.Hitlag, 0, 360, false)
		p.Factor = s.get("factor", p.Factor, 0, 1, false)
		p.NoImpulse = s.flag("noImpulse", p.NoImpulse)
		p.Blunt = s.flag("blunt", p.Blunt)
		p.DefenseHalt = s.flag("defenseHalt", p.DefenseHalt)
		p.HeadshotOnly = s.flag("headshotOnly", p.HeadshotOnly)
		r := o.eval(p.Reaction)
		if !(r >= 0 && r <= 2 && math.Trunc(r) == r) {
			err.bounds(p.site("reaction", a.Node), "reaction", r)
		}
		reaction = int(r)
		mult = o.eval(h.Mult)
		if math.IsNaN(mult) || math.IsInf(mult, 0) {
			err.bounds(h.Node, "value", mult)
		}
	}
	if p.Clock == "travel" {
		p.Delay += p.Snapshot
	}
	if dt, ok := o.inputs[p.Travel]; p.Travel != "" && ok {
		if dt < 0 || dt > 3600 {
			err.bounds(p.site("delay", a.Node), "travel", float64(dt))
		}
		p.Delay = p.Snapshot + dt
	}
	if p.Delay < p.Snapshot {
		err.fail(2, p.site("snapshot", a.Node), "snapshot", "快照晚于命中")
	}
	if p.Aura != nil {
		r := *p.Aura
		v := sampledInputs{p: o.port, node: r.Node, inputs: r.Inputs, reject: reject}
		if p.ICD == "pair" {
			p.ICDTag = s.integer("icdTag", p.ICDTag, 0, len(strikeTagChoices)-1)
			p.ICDGroup = s.integer("icdGroup", p.ICDGroup, 0, len(strikeGroupChoices)-1)
		} else {
			p.ICD = s.choice("icd", p.ICD, strikeICDs[:len(strikeICDs)-1]...)
		}
		minUnits := .01
		if r.Element == "damage" {
			r.Element = h.Element
			minUnits = 0
		} else {
			r.Element = v.choice("element", r.Element, attackElements[:7]...)
		}
		r.Units = v.get("units", r.Units, minUnits, 4, false)
		r.GadgetUnits = v.get("gadgetUnits", r.GadgetUnits, 0, 4, false)
		// "damage" follows the native snapshot (including weapon infusion).
		// Native normals carry units even while their base element is physical.
		if p.damaging() && r.Element != h.Element {
			err.fail(3, r.Node, "element", "伤害与附着元素不同")
		}
		if p.ICD == "custom" {
			r.Frames = v.integer("frames", r.Frames, 0, 36000)
			r.Every = v.integer("every", r.Every, 1, 1000)
			r.TimerOnly = v.flag("timerOnly", r.TimerOnly)
		}
		if r.Units == 0 {
			p.Aura = nil
		} else {
			p.Aura = &r
		}
	}
	if p.Window != nil {
		if problem := p.validateWindow(true); problem != nil {
			err.fail(2, p.site("window", a.Node), "window", problem.Error())
		}
	}
	return p, mult, reaction
}

func validateStrikeScopes(a CharAction) error {
	if a.Node == "" {
		return fmt.Errorf("发射攻击缺少节点编号")
	}
	p := a.Launch
	if len(a.Else) > 0 || a.Delay != 0 {
		return fmt.Errorf("节点 %s 请使用飞行设置和拒绝出口", a.Node)
	}
	if c := p.Callbacks; c != nil {
		if !p.damaging() && len(c.Prepare)+len(c.Before)+len(c.Ready)+len(c.Contact)+len(c.Submitted) > 0 {
			return fmt.Errorf("节点 %s 单独附着没有伤害、逐目标提交或快照回调", a.Node)
		}
		if p.Aura == nil && len(c.Applied) > 0 {
			return fmt.Errorf("节点 %s 缺少附着请求，不能连接附着结果", a.Node)
		}
	}
	return nil
}

func (p *LaunchSpec) validateWindow(sampled bool) error {
	if p.Window == nil {
		for _, k := range []string{"windowDuration", "windowStep", "windowLock", "windowCap", "windowSweep", "windowCast"} {
			if p.Inputs.has(k) {
				return fmt.Errorf("%s 需要扫动设置", k)
			}
		}
		return nil
	}
	if !p.Window.Valid() {
		return fmt.Errorf("扫动的持续帧、步长、目标间隔或次数上限无效")
	}
	a := p.Area
	if !p.damaging() || p.NativeBeam || p.Orbit != nil || p.Targets != nil || p.ViewTargets != nil || p.SetOnly || p.Index != nil || p.Travel != "" ||
		p.Damage.Split && (sampled || !p.Damage.Inputs.has("split")) ||
		p.BoundFlight && (sampled || !p.Inputs.has("boundFlight")) ||
		p.Center != "owner" && p.Center != "ownerImpact" && (sampled || !p.Inputs.has("center")) ||
		p.Timing != "impact" && (sampled || !p.Inputs.has("timing")) ||
		p.Limit != 0 && (sampled || !p.Inputs.has("limit")) ||
		p.Order != "native" && (sampled || !p.Inputs.has("order")) ||
		a.Pick != "all" && (sampled || !a.Inputs.has("rotate")) ||
		a.Limit != 0 && (sampled || !a.Inputs.has("limit")) ||
		a.Shape != "box" && (sampled || !a.Inputs.has("shape")) {
		return fmt.Errorf("扫动攻击需要前台中心、命中时判定与矩形范围。请在扫动设置控制次数，不可另接集合、分摊或限定目标")
	}
	return nil
}
