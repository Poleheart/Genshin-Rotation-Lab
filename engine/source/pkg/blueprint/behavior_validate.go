package blueprint

import (
	"fmt"
	"reflect"
	"strings"
)

// Only the host determines which lifecycle data are present. The nested
// program, effects, group outputs and callbacks use the same validation.
func checkBehavior(tree any, vars, stacks map[string]bool, mounted bool) error {
	return walkProgram(reflect.ValueOf(tree), nil, func(v any, scope *readScope) error {
		switch a := v.(type) {
		case Action:
			if a.Type == "behavior" {
				for _, step := range a.Behavior {
					if err := validateCharAction(step, vars, "行为节点 "+step.Node); err != nil {
						return err
					}
				}
			}
		case CharAction:
			if a.Type == "captureStats" && a.Op != "" {
				if err := scope.validateRead(Expr{Query: "attack.damage", Key: a.Op}); err != nil {
					return fmt.Errorf("节点 %s 只能在攻击 %s 的命中结算后保存命中面板: %w", a.Node, a.Op, err)
				}
			}
			if a.Type == "storePanel" && !scope.hasPanel(a.Op) {
				return fmt.Errorf("节点 %s 写入对象面板需要连接在保存或读取面板 %s 的成功路径上", a.Node, a.Op)
			}
			if a.Type == "launch" && a.Launch != nil && a.Launch.StoredStats != "" && !scope.hasPanel(a.Launch.StoredStats) {
				return fmt.Errorf("节点 %s 必须接在保存面板 %s 的继续路径上", a.Node, a.Launch.StoredStats)
			}
			if a.Type == "launch" && a.Launch != nil && a.Launch.InheritStats && !a.Launch.Inputs.has("inheritStats") &&
				(scope == nil || scope.stage == "" || scope.stage == "then" || scope.stage == "prepare" || scope.stage == "rejected") {
				return fmt.Errorf("节点 %s 继承快照需要就绪或后续命中出口", a.Node)
			}
			if a.Type == "strikeWrite" && a.Op == "target" && !scope.perTarget() {
				return fmt.Errorf("节点 %s 的逐目标计数需要命中回调", a.Node)
			}
			if a.Type == "effect" {
				e := a.Effect
				if e == nil || !contains([]string{"createBuff", "changeBuff", "bindMod", "alterMod", "addStack", "resetStacks", "mount", "unmount", "schedule", "cancelTask", "guard"}, e.Type) || len(e.Behavior)+len(e.Do)+len(e.Else) > 0 || e.Type != "schedule" && len(a.Then) > 0 || a.Delay != 0 {
					return fmt.Errorf("节点 %s 的效果指令或执行出口无效", a.Node)
				}
				if p := e.Bind; p != nil {
					if p.Owner == "hit" && (scope == nil || scope.stage != "before") {
						return fmt.Errorf("节点 %s 的本次命中绑定需要逐目标结算前出口", a.Node)
					}
					if p.Owner == "attack" && (scope == nil || scope.stage != "prepare" && scope.stage != "ready") {
						return fmt.Errorf("节点 %s 的本次攻击绑定需要发射前或快照时出口", a.Node)
					}
					if p.Owner == "cast" && mounted {
						return fmt.Errorf("节点 %s 需要角色施放上下文", a.Node)
					}
				}
				if err := validateActions([]Action{*e}, stacks, 0); err != nil {
					return fmt.Errorf("节点 %s: %w", a.Node, err)
				}
			}
			if !mounted {
				return nil
			}
			switch a.Type {
			case "storePanel", "loadPanel", "registerConstruct", "relocateHost", "order", "vitality", "bodyAura", "repeat", "afterHit", "hitFlat", "hitRate", "hitIgnore", "hitStat", "hitTaken", "mitigate", "survive", "poise", "requestSwap", "spawn", "renew", "retime", "dismiss", "grant", "purge", "move", "objects", "eachMember", "shared", "branch", "sequence", "captureStats", "effect", "launch", "strikeWrite", "submit", "hit", "add", "set", "write", "log":
			case "command":
				if a.Command == nil || a.Command.Op == "phase" || a.Command.Op == "talent" {
					return fmt.Errorf("节点 %s 需要动作或角色天赋上下文", a.Node)
				}
			case "wait":
				if a.Op == "skill" {
					return fmt.Errorf("节点 %s 需要角色技能入口", a.Node)
				}
			default:
				return fmt.Errorf("节点 %s 的 %s 需要动作上下文", a.Node, a.Type)
			}
		case Expr:
			if strings.HasPrefix(a.Query, "attack.") || a.ResultIndex != nil {
				return scope.validateRead(a)
			}
			if a.Query == "variable" && !vars[a.Key] {
				return fmt.Errorf("变量 %s 不存在", a.Key)
			}
			if a.Query == "layer" && !stacks[a.Key] {
				return fmt.Errorf("叠层组 %s 不存在", a.Key)
			}
			if mounted && (a.Query == "param" || a.Query == "held" || len(a.Talent) > 0 || a.Query != "" && !strings.HasPrefix(a.Query, "object.") && !strings.HasPrefix(a.Query, "attack.") && !contains([]string{"variable", "layer", "actor", "cons", "status", "hasStatus", "active", "frame"}, a.Query)) {
				return fmt.Errorf("读取 %s 需要动作上下文", a.Query)
			}
		case CycleSpec:
			if mounted && a.Cast != nil && (a.Cast.Const == nil || *a.Cast.Const != 0) {
				return fmt.Errorf("装备周期不能按施放结束，请设置次数、持续帧或依附对象")
			}
		}
		return nil
	})
}
