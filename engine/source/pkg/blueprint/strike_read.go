package blueprint

import (
	"fmt"
	"math"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var strikeStages = []string{"launch", "then", "ready", "submitted", "applied", "contact", "missed", "complete", "rejected", "prepare", "before"}
var strikeCentersText = map[string]string{"owner": "角色", "primary": "主目标", "victim": "事件单体目标", "current": "遍历对象", "origin": "事件位置", "fixed": "世界原点", "object": "召唤物或领域", "target": "目标位置", "impact": "攻击范围中心", "towardObject": "角色朝向来源实例", "currentVictim": "当前遍历的单体目标", "ownerImpact": "命中时的前台角色"}
var strikeOrdersText = map[string]string{"native": "原生顺序", "near": "距离从近到远", "far": "距离从远到近", "key": "编号升序", "reverse": "编号降序"}
var strikeICDsText = map[string]string{"none": "无", "normal": "普通攻击", "skill": "元素战技", "burst": "元素爆发", "sweep": "扫射", "beam": "冷凝射线", "plunge": "下落攻击", "charge": "重击", "normalExtra": "普通攻击 · 特殊计时", "lisa": "雷元素共享组（丽莎）", "mona": "水元素共享组（莫娜）", "klee": "火元素共享组（可莉）",
	"projection": "光幕攻击", "mirrorCharge": "双剑重击", "frostCharge": "冰华重击", "boltCharge": "狐灵重击", "poleCharge": "长柄武器重击", "dash": "特殊冲刺", "rangedAmber": "安柏瞄准射击", "rangedSigewinne": "希格雯瞄准射击", "rangedVenti": "温迪瞄准射击", "breakthrough": "破局矢", "cluster": "藏蕴花矢", "lyneyHat": "礼花术弹", "lyneyFire": "礼花术弹 · 引爆", "rain": "安柏 · 箭雨", "custom": "自定义"}
var stageNames = map[string]string{"prepare": "发射前", "before": "逐目标结算前", "then": "继续", "launch": "发射攻击", "ready": "快照时", "submitted": "逐目标提交后", "applied": "附着结果", "contact": "命中时", "missed": "未命中时", "complete": "全部结算完成", "rejected": "拒绝"}

func (r *strikeRun) observe(stage string, h *strikeHit) {
	o := r.o
	t := o.tape()
	if t == nil {
		return
	}
	e := o.at(r.act.Addr, "attack", stageNames[stage])
	e.Node = r.act.Node
	e.Cast = o.castID(r.src)
	e.Strike, e.ParentHit, e.Cause = r.id, r.parentID, r.cause
	e.Port, e.State = stage, stage
	e.Note = r.ae.Info.Abil
	if r.obj != nil {
		x := r.obj
		e.Cast = o.castID(x.cast)
		e.Instance = x.instance
		e.Slot = x.slot.key
		e.Mount = x.mountPath()
	}
	if h != nil {
		e.Target = traceInt(int(h.target.Key()))
		e.Contact = h.id
		if h.settled {
			e.Value = number(h.damage)
			e.Unit = "damage"
		}
	}
	switch stage {
	case "launch":
		e.Value = number(float64(r.frame + r.p.Delay))
		e.Unit = "frame"
	case "ready":
		e.Value = number(r.ae.Snapshot.Stats.TotalATK())
		e.Unit = "atk"
	case "applied":
		e.Value = traceBool(h.report.Applied)
		e.Unit = "boolean"
		e.Note = "附着冷却"
		if h.report.Reacted {
			e.Note = "触发反应"
		} else if h.report.Applied {
			e.Note = "附着成功"
		}
	case "complete":
		e.Value = number(r.total)
		e.Unit = "damage"
		e.Note = fmt.Sprintf("%s · 有效目标 %d · 成功附着 %d", e.Note, r.count, r.applied)
	case "rejected":
		e.Value = number(float64(r.err.code))
		e.Note = r.err.node + " · " + r.err.port + " · " + r.err.detail
	}
	id := t.Put(e)
	if stage == "launch" {
		r.cause = id
	}
}
func (r *strikeRun) emit(stage string, h *strikeHit, arm []CharAction) {
	r.observe(stage, h)
	o := r.o
	if len(arm) == 0 || o.c.GraphErr != nil || o.effects != nil && o.effects.detached {
		return
	}
	// Detached callbacks still enter the original (possibly closed) object.
	// Slot and generation checks continue to protect its replacement.
	if r.obj != nil && !r.p.KeepCallbacks && !r.endFlow && (!r.obj.alive() || o.world().slots[r.obj.slot] != r.obj) {
		return
	}
	call := func() {
		b := bus(o.c)
		b.attackDepth++
		defer func() { b.attackDepth-- }()
		old, hook, params, item := o.strikeContext, o.hook, o.inputs, o.port.item
		defer func() { o.strikeContext, o.hook, o.inputs, o.port.item = old, hook, params, item }()
		scope := &strikeScope{run: r, stage: stage, hit: h}
		o.strikeContext = scope
		// The ordinary output continues the launch sequence. All callback
		// outputs start a separate effect, even if it deals normal damage.
		if stage != "then" {
			defer o.enterStrikeCallback()()
		}
		if stage == "before" && h != nil {
			scope.pending, scope.origin = h.event, b.current
			defer func() { scope.pending = nil; scope.origin = nil }()
		}
		o.inputs = r.params
		if h != nil {
			o.hook = &actorEvent{target: h.target, attack: h.event, damage: h.damage}
			o.port.item = object{t: h.target}
		}
		o.actions(arm, o.src)
	}
	if r.obj != nil {
		r.obj.enter(r.restore, call)
	} else {
		defer r.restore()()
		call()
	}
}

func (o *abilityOverride) readStrike(e Expr) float64 {
	v, _ := o.strikeValue(e)
	return v
}
func (o *abilityOverride) strikeValue(e Expr) (float64, bool) {
	key := strings.TrimPrefix(e.Query, "attack.")
	s := o.strikeContext
	for s != nil && e.Key != "" && e.Key != s.run.act.Node {
		s = s.run.parent
	}
	if key == "cursor" || key == "byCast" || key == "byTarget" {
		state := o.strikeState()
		if s != nil {
			state = s.run.state
		}
		if state == nil {
			return 0, false
		}
		if key == "cursor" {
			return float64(state.turns[e.ObjectKind]), true
		}
		t := info.InvalidTargetKey
		if key == "byTarget" {
			if s == nil || s.hit == nil {
				return 0, false
			}
			t = s.hit.target.Key()
		}
		return float64(state.count[seriesKey{e.ObjectKind, t}]), true
	}
	if s == nil {
		return 0, false
	}
	r, h := s.run, s.hit
	if e.ResultIndex != nil {
		if s.stage != "complete" {
			return 0, false
		}
		i := o.eval(*e.ResultIndex)
		exists := i >= 1 && i <= float64(len(r.results)) && math.Trunc(i) == i
		if key == "exists" {
			return num(exists), true
		}
		if !exists {
			return 0, false
		}
		h = r.results[int(i)-1]
	}
	switch key {
	case "stage":
		for i, k := range strikeStages {
			if k == s.stage {
				return float64(i), true
			}
		}
	case "code":
		return float64(r.err.code), s.stage == "rejected"
	case "payload":
		return r.p.payload, r.id != 0
	case "id":
		return float64(r.id), r.id != 0
	case "owner":
		return float64(o.owner.Index() + 1), true
	case "attacker":
		return float64(r.ae.Info.ActorIndex + 1), r.id != 0
	case "cast":
		return float64(r.state.cast), true
	case "parent":
		return float64(r.parentID), true
	case "generation":
		if r.obj != nil {
			return float64(r.obj.instance), true
		}
	case "frame":
		return float64(r.frame), true
	case "due":
		return float64(r.frame + r.p.Delay), r.id != 0
	case "follow":
		return num(r.p.Role == "follow"), true
	case "frozen":
		return num(r.snapped), true
	case "snapshot":
		if r.p.StoredStats != "" {
			return float64(r.ae.Snapshot.SourceFrame), r.snapped
		}
		return float64(r.frame + r.p.Snapshot), r.snapped
	case "elementId":
		return float64(r.ae.Info.Element), r.snapped
	case "atk":
		return r.ae.Snapshot.Stats.TotalATK(), r.snapped
	case "def":
		return r.ae.Snapshot.Stats.TotalDEF(), r.snapped
	case "hp":
		return r.ae.Snapshot.Stats.MaxHP(), r.snapped
	case "em":
		return r.ae.Snapshot.Stats[attributes.EM], r.snapped
	case "cr":
		return r.ae.Snapshot.Stats[attributes.CR], r.snapped
	case "cd":
		return r.ae.Snapshot.Stats[attributes.CD], r.snapped
	case "hasTarget":
		return num(h != nil), true
	case "rotating":
		return num(r.p.Area.Pick == "rotate"), true
	case "locked":
		return float64(len(r.locked)), r.locked != nil
	case "count":
		return float64(r.count), s.stage == "complete"
	case "applications":
		return float64(r.applied), s.stage == "complete"
	case "total":
		return r.total, s.stage == "complete"
	case "hasDamage":
		return num(r.p.damaging()), true
	}
	if h == nil {
		return 0, false
	}
	switch key {
	case "hit":
		return float64(h.id), true
	case "ordinal":
		return float64(h.ordinal), true
	case "target":
		return float64(h.target.Key()), true
	case "valid":
		return num(h.target.IsAlive()), true
	case "settled":
		return num(h.settled), true
	case "critical":
		return num(h.crit), h.settled
	case "damage":
		return h.damage, h.settled
	case "hpKnown":
		return num(h.report.HasHP), h.settled
	case "lost":
		return h.report.HPDelta, h.settled && h.report.HasHP
	case "absorbed":
		return h.report.Absorbed, h.settled
	case "reacted":
		return num(h.report.Reacted), r.attemptsAura()
	case "attempted":
		return num(r.attemptsAura()), true
	case "applied":
		return num(h.report.Applied), r.attemptsAura()
	case "blocked":
		return num(!h.report.Applied), r.attemptsAura()
	}
	return 0, false
}

func (o *abilityOverride) writeStrike(a CharAction) {
	s := o.strikeContext
	state := o.strikeState()
	if state == nil {
		return
	}
	n := o.eval(a.Amount)
	if !(n >= 0 && n <= 1e9 && math.Trunc(n) == n) {
		bus(o.c).fail("节点 %s 的计数值必须是 0 至 10 亿的整数", a.Node)
		return
	}
	if a.Op == "cursor" {
		if state.turns == nil {
			state.turns = map[string]int{}
		}
		state.turns[a.Key] = int(n)
		return
	}
	if state.count == nil {
		state.count = map[seriesKey]int{}
	}
	t := info.InvalidTargetKey
	if a.Op == "target" {
		if s == nil || s.hit == nil {
			bus(o.c).fail("节点 %s 逐目标计数需要命中上下文", a.Node)
			return
		}
		t = s.hit.target.Key()
	}
	state.count[seriesKey{a.Key, t}] = int(n)
}

// Report operands from the frozen launch, never by evaluating an input twice.
// Paths point to the producing node even after group expansion or migration.
func (r *strikeRun) operands(mult float64, reaction int) {
	t := r.o.tape()
	if t == nil || !t.Values() {
		return
	}
	p := &r.p
	push := func(path, node, port, label, note, unit string, n *float64) {
		addr := r.act.Addr
		addr.Path += ".launch" + path
		row := r.o.at(addr, "attackInput", label)
		row.Strike, row.Cause, row.ParentHit = r.id, r.cause, r.parentID
		row.Node, row.Port, row.Value, row.Note, row.Unit = node, port, n, note, unit
		t.Put(row)
	}
	if !p.SetOnly {
		push(".area", p.Area.Node, "area", "空间范围", map[string]string{"circle": "圆形", "box": "矩形", "fan": "扇形"}[p.Area.Shape], "", number(p.Area.Width))
	}
	mode := "命中时检查范围"
	if r.locked != nil {
		mode = fmt.Sprintf("发射时锁定 %d 个目标", len(r.locked))
	}
	push("", p.Probe, "probe", "判定命中", mode, "", nil)
	if p.damaging() {
		push(".damage", p.Damage.Node, "damage", "伤害请求", p.Damage.Label, "factor", number(mult))
	}
	if p.Aura != nil {
		push(".aura", p.Aura.Node, "aura", "附着请求", map[string]string{"cryo": "冰元素", "pyro": "火元素", "hydro": "水元素", "electro": "雷元素", "dendro": "草元素", "geo": "岩元素", "anemo": "风元素", "physical": "随附魔变化"}[p.Aura.Element], "units", number(p.Aura.Units))
	}
	emit := func(key, label, note, unit string, n *float64) {
		if node := p.Sites[key]; node != "" {
			push(".sites."+key, node, "setting", label, note, unit, n)
		}
	}
	emit("center", "选择中心", strikeCentersText[p.Center], "", nil)
	emit("order", "目标排序", strikeOrdersText[p.Order], "", nil)
	emit("limit", "限制数量", "", "", number(float64(p.Limit)))
	emit("index", "轮换序号", "", "", number(float64(r.index)))
	emit("role", "攻击标签", map[bool]string{true: "追击", false: "主攻击"}[p.Role == "follow"], "", nil)
	if p.ICD == "pair" {
		emit("icdTag", "附着标签", strikeTagChoices[p.ICDTag].name, "", nil)
		emit("icdGroup", "冷却规则", strikeGroupChoices[p.ICDGroup].name, "", nil)
	} else {
		emit("icd", "附着冷却", strikeICDsText[p.ICD], "", nil)
	}
	emit("snapshot", "快照延迟", "", "frames", number(float64(p.Snapshot)))
	emit("delay", "发射至命中", "快照后飞行 "+fmt.Sprint(p.Delay-p.Snapshot)+" 帧", "frames", number(float64(p.Delay)))
	emit("poise", "常规削韧", "", "", number(p.Damage.Poise))
	emit("alternatePoise", "反应削韧", "", "", number(p.AlternatePoise))
	emit("noImpulse", "无冲击", "", "boolean", traceBool(p.NoImpulse))
	emit("blunt", "钝击标记", "", "boolean", traceBool(p.Blunt))
	emit("hitlag", "卡肉时间", "", "frames", number(p.Hitlag))
	emit("factor", "卡肉系数", "", "", number(p.Factor))
	if p.HeadshotOnly {
		emit("headshotOnly", "仅命中弱点停顿", "", "boolean", traceBool(true))
	}
	emit("defenseHalt", "防御停顿", "", "boolean", traceBool(p.DefenseHalt))
	emit("reaction", "反应类型", []string{"常规", "直接星超导", "直接星扩散"}[reaction], "", nil)
}
