// RotationLab. A scene describes one shared encounter. A PhaseProgram without
// a scene keeps its original independent per-enemy state machine.
package enemy

import (
	"fmt"
	"math"
	"strings"
)

// The order of Units is also the order of the stable statistics slots.
// Inputs belong to an individual plan, never the registered shared blueprint.
type SceneProgram struct {
	Units  []SceneUnit        `json:"units"`
	Links  []SceneLink        `json:"links,omitempty"`
	Manual bool               `json:"manual,omitempty"`
	Inputs []SceneInput       `json:"inputs,omitempty"`
	Reach  map[string]float64 `json:"reach,omitempty"`
}
type SceneWard struct {
	Armor       bool               `json:"armor,omitempty"`
	BreakFrozen bool               `json:"breakFrozen,omitempty"`
	Stellar     float64            `json:"stellar,omitempty"`
	Rates       map[string]float64 `json:"rates"`
}
type SceneUnit struct {
	Node            string  `json:"node"`
	ID              string  `json:"id"`
	Name            string  `json:"name"`
	Role            string  `json:"role"`
	HP              float64 `json:"hp"`
	X               float64 `json:"x"`
	Y               float64 `json:"y"`
	Radius          float64 `json:"radius"`
	Height          float64 `json:"height,omitempty"`
	Reserve         bool    `json:"reserve,omitempty"`
	DefeatParticles int     `json:"defeatParticles,omitempty"`
}
type SceneLink struct {
	Node    string   `json:"node"`
	ID      string   `json:"id"`
	Name    string   `json:"name"`
	Members []string `json:"members"`
	Action  string   `json:"action,omitempty"`
}
type SceneInput struct {
	ID         string `json:"id"`
	At         int    `json:"at"`
	Action     string `json:"action"`
	Ref        string `json:"ref"`
	Generation int    `json:"generation,omitempty"`
	Instance   int    `json:"instance,omitempty"`
}

func (p *PhaseProgram) validateScene() error {
	g := p.Scene
	if len(g.Units) < 1 || len(g.Units) > 5 || len(g.Links) > 16 || g.Units[0].Reserve || p.HP != g.Units[0].HP || len(p.Events) == 0 {
		return fmt.Errorf("遭遇需要 1 到 5 个对象、首位为开场主目标且生命上限一致、至少一个事件，至多 16 组关系")
	}
	nodes := map[string]bool{}
	refs := map[string]string{"all": "set", "others": "set", "self": "context"}
	node := func(id string) bool {
		if !validPhaseName(id) || nodes[id] {
			return false
		}
		nodes[id] = true
		return true
	}
	for _, u := range g.Units {
		if u.DefeatParticles < 0 || u.DefeatParticles > 100 {
			return fmt.Errorf("遭遇对象 %q 击破产球应为 0 至 100 个无元素微粒", u.ID)
		}
		if !node(u.Node) || !validPhaseName(u.ID) || refs[u.ID] != "" || !validPhaseName(u.Name) || !validPhaseName(u.Role) || !phaseBound(u.HP, 1, phaseLimit) || !phaseBound(u.X, -100, 100) || !phaseBound(u.Y, -100, 100) || !phaseBound(u.Radius, .1, 10) || !phaseBound(u.Height, 0, 100) {
			return fmt.Errorf("遭遇对象 %q 编号重复、名称不完整或空间和生命参数越界", u.ID)
		}
		refs[u.ID] = "unit"
	}
	actions := map[string]string{}
	for _, l := range g.Links {
		if !node(l.Node) || !validPhaseName(l.ID) || refs[l.ID] != "" || !validPhaseName(l.Name) || len(l.Members) < 1 || len(l.Members) > 5 || l.Action != "" && l.Action != "cut" && l.Action != "ram" && l.Action != "use" {
			return fmt.Errorf("遭遇关系 %q 声明无效", l.ID)
		}
		refs[l.ID] = "link"
		actions[l.ID] = l.Action
		seen := map[string]bool{}
		for _, id := range l.Members {
			if refs[id] != "unit" || seen[id] {
				return fmt.Errorf("关系 %s 的成员 %q 重复或不存在", l.Name, id)
			}
			seen[id] = true
		}
	}
	for k, h := range g.Reach {
		switch k {
		case "normal", "charged", "plunge", "skill", "burst", "ranged", "other":
		default:
			return fmt.Errorf("未知的触达类别 %q", k)
		}
		if !phaseBound(h, 0, 100) {
			return fmt.Errorf("攻击高度应在 0 到 100 米内")
		}
	}
	if len(g.Inputs) > 4096 {
		return fmt.Errorf("指定交互过多")
	}
	ids := map[string]bool{}
	for _, m := range g.Inputs {
		if !validPhaseName(m.ID) || ids[m.ID] || m.At < 1 || m.At > 3600000 || m.Instance < 0 || m.Generation < 0 || m.Action == "" || !(m.Action == "break" && refs[m.Ref] == "unit" || m.Action == actions[m.Ref] && m.Instance == 0) {
			return fmt.Errorf("交互 %q 的对象、关系、代次或动作无效", m.ID)
		}
		ids[m.ID] = true
	}
	budget, count := 8192, 0
	for _, v := range p.Events {
		if !node(v.Node) || v.Every != 0 || v.At != 0 || v.Form != 0 || len(v.Actions) == 0 {
			return fmt.Errorf("遭遇事件 %q 重复、缺少执行线或包含多余参数", v.Node)
		}
		hasContext := false
		switch v.On {
		case "begin":
			if v.Ref != "" || v.Tag != "" {
				return fmt.Errorf("遭遇开始不需要指定对象或时钟")
			}
		case "due":
			if !validPhaseName(v.Tag) || v.Ref != "" && refs[v.Ref] != "unit" {
				return fmt.Errorf("定时入口 %s 无效", v.Node)
			}
			hasContext = v.Ref != ""
		case "use":
			if refs[v.Ref] != "link" || actions[v.Ref] == "" || v.Tag != "" {
				return fmt.Errorf("关系入口 %s 需要可交互的关系", v.Node)
			}
		case "moveStart", "moveLock", "moveEvade", "moveMiss", "moveCancel", "moveEnd", "moveHit", "impact", "wardBreak", "down", "arrivalScene":
			if v.Tag != "" || v.Ref != "" && refs[v.Ref] != "unit" && refs[v.Ref] != "link" && v.Ref != "all" {
				return fmt.Errorf("对象事件 %q 引用无效", v.Node)
			}
			hasContext = true
		default:
			return fmt.Errorf("遭遇入口 %s 不支持 %s", v.Node, v.On)
		}
		okref := func(id string) bool { return refs[id] != "" && (id != "self" && id != "others" || hasContext) }
		for _, a := range v.Actions {
			count++
			if a.Ward != nil && a.Op != "ward" || !node(a.Node) || count > 256 || a.X != nil || a.Y != nil || a.Count != nil || a.Rate != nil || a.Limit != nil {
				return fmt.Errorf("遭遇节点 %q 重复、参数有误或超过 256 步", a.Node)
			}
			var ref, key, name, val bool
			var lo, hi float64 = -phaseLimit, phaseLimit
			integral := false
			switch a.Op {
			case "require":
				val = true
			case "wave":
			case "stage":
				name, val, integral = true, true, true
				lo = 1
			case "set", "add":
				key, val = true, true
			case "timer", "cancel":
				key = true
				ref = a.Ref != ""
				if ref && refs[a.Ref] != "unit" && a.Ref != "self" {
					return fmt.Errorf("定时 %s 仅可绑定一个对象", a.Node)
				}
				if a.Op == "timer" {
					val, integral = true, true
					lo, hi = 1, 3600000
				}
			case "open", "close":
				ref = true
				if refs[a.Ref] != "link" || actions[a.Ref] == "" {
					return fmt.Errorf("节点 %s 需要可交互关系", a.Node)
				}
			case "ward":
				ref, key, val = true, true, true
				lo = 0
				switch a.Key {
				case "hp":
					if a.Ward != nil {
						return fmt.Errorf("吸收盾不使用元素参数")
					}
				case "hydro", "pyro", "electro", "cryo", "dendro":
					if a.Ward == nil || !phaseBound(a.Ward.Stellar, 0, 100) || len(a.Ward.Rates) == 0 {
						return fmt.Errorf("节点 %s 缺少元素消耗规则", a.Node)
					}
					for k, r := range a.Ward.Rates {
						switch k {
						case "hydro", "pyro", "cryo", "electro", "anemo", "geo", "dendro":
						default:
							return fmt.Errorf("节点 %s 不支持 %q 削盾", a.Node, k)
						}
						if !phaseBound(r, 0, 100) {
							return fmt.Errorf("节点 %s 消耗量越界", a.Node)
						}
					}
				default:
					return fmt.Errorf("节点 %s 未知护盾类型 %q", a.Node, a.Key)
				}
			case "appear", "harmPct", "healPct":
				ref, val = true, true
				lo, hi = 0, 100
				if a.Op == "appear" {
					lo = .000001
				}
			case "share":
				ref, key = true, true
				if refs[a.Key] != "unit" {
					return fmt.Errorf("共享护盾 %s 缺少持盾者", a.Node)
				}
			case "resist", "attackUp":
				ref, val = true, true
				lo, hi = -500, 1000
			case "floor":
				ref, val = true, true
				lo = 0
			case "recall", "retire", "clearWard":
				ref = true
			default:
				return fmt.Errorf("遭遇节点 %s 含未知动作 %q", a.Node, a.Op)
			}
			if ref != (a.Ref != "") || ref && !okref(a.Ref) || name != (a.Name != "") || name && !validPhaseName(a.Name) || key != (a.Key != "") || key && !validPhaseName(a.Key) || val != (a.Value != nil) {
				return fmt.Errorf("遭遇节点 %q 参数不完整、对象已失效或缺少事件上下文", a.Node)
			}
			if val && (!checkSceneValue(a.Value, refs, hasContext, &budget, 0) || a.Value.Op == "literal" && (!phaseBound(a.Value.Value, lo, hi) || integral && math.Trunc(a.Value.Value) != a.Value.Value)) {
				return fmt.Errorf("遭遇节点 %q 表达式或数值范围无效", a.Node)
			}
		}
	}
	return nil
}

func checkSceneValue(v *PhaseValue, refs map[string]string, context bool, budget *int, depth int) bool {
	if v == nil || depth > 32 || *budget <= 0 {
		return false
	}
	*budget--
	if v.Op == "literal" {
		return v.A == nil && v.B == nil && phaseBound(v.Value, -phaseLimit, phaseLimit) && v.Key == "" && v.Ref == ""
	}
	if v.Value != 0 {
		return false
	}
	kind := refs[v.Ref]
	if v.Ref != "" && (kind == "" || !context && (v.Ref == "self" || v.Ref == "others")) {
		return false
	}
	if v.A != nil || v.B != nil {
		switch v.Op {
		case "add", "multiply", "subtract", "divide", "min", "max", "gt", "gte", "lt", "lte", "eq", "neq":
		default:
			return false
		}
		return v.Key == "" && v.Ref == "" && checkSceneValue(v.A, refs, context, budget, depth+1) && checkSceneValue(v.B, refs, context, budget, depth+1)
	}
	switch v.Op {
	case "counter":
		return v.Ref == "" && validPhaseName(v.Key)
	case "frame", "stage", "stageAge", "wave":
		return v.Ref == "" && v.Key == ""
	case "distance", "taunted", "focusDistance", "homeDistance", "facingError", "moveAge", "movePart", "moveLost", "moveAbsorbed", "moveConnected", "moveDodged", "moveMissed", "moveAura", "moveReacted", "moveAmplify", "moveExtra", "moveFreeze", "moveICD", "enemyX", "enemyY", "targetX", "targetY", "targetHP", "targetMaxHP", "targetSlot", "applied", "shaved", "before", "lost", "absorbed", "wasFrozen", "reacted", "sourceSlot", "manual":
		return context && v.Ref == "" && v.Key == ""
	case "live", "broken", "cleared", "count":
		return kind != "" && v.Key == ""
	case "open", "uses":
		return kind == "link" && v.Key == ""
	case "hp", "maxHP", "shield", "index", "resist", "height", "generation", "instance", "unitAge":
		return (kind == "unit" || v.Ref == "self") && v.Key == ""
	case "aura":
		return (kind == "unit" || v.Ref == "self") && strings.Contains("|hydro|pyro|cryo|electro|dendro|frozen|quicken|", "|"+v.Key+"|") && !strings.Contains(v.Key, "|")
	}
	return false
}
