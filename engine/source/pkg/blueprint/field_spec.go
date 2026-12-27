package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// A field reuses the ordinary object clock and its pulse/end programs. Its
// membership clock is independent. The extra programs receive the exact
// member as the endpoint's current item, like a For Each operation.
type FieldSpec struct {
	Inputs             nodeInputs
	Anchor             string
	Area               *HitArea
	Candidates         *Objects
	Scan, Grace        int
	Restore, Bind      bool
	Enter, Stay, Leave []CharAction
}

type FieldGrant struct {
	Kind, Group, Policy, Element, Stat string
	Definition, DefinitionPath, Unit   string
}

type PositionSpec struct{ X, Y Expr }

func (a *CharAction) programs() [][]CharAction {
	list := [][]CharAction{a.Then, a.Else}
	if a.Swap != nil {
		list = append(list, a.Swap.Arrived, a.Swap.Canceled)
	}
	if a.Launch != nil && a.Launch.Callbacks != nil {
		c := a.Launch.Callbacks
		list = append(list, c.Prepare, c.Before, c.Ready, c.Submitted, c.Contact, c.Applied, c.Missed, c.Complete, c.Rejected)
	}
	if a.Spawn != nil && a.Spawn.Companion != nil {
		list = append(list, a.Spawn.Companion.Order, a.Spawn.Companion.Finish, a.Spawn.Companion.Contact)
	}
	if a.Spawn != nil && len(a.Spawn.Created) > 0 {
		list = append(list, a.Spawn.Created)
	}
	if a.Spawn != nil && a.Spawn.Field != nil {
		s := a.Spawn.Field
		list = append(list, s.Enter, s.Stay, s.Leave)
	}
	return list
}

func (f *FieldSpec) check() error {
	if !contains([]string{"fixed", "origin", "player", "owner", "primary", "current", "host"}, f.Anchor) ||
		f.Scan < 1 || f.Scan > maxActionFrames || f.Grace < 0 || f.Grace > maxActionFrames {
		return fmt.Errorf("领域锚点、检查间隔或离开宽限帧无效")
	}
	if err := f.Candidates.check(0); err != nil {
		return fmt.Errorf("领域候选集合无效 · %w", err)
	}
	if f.Area != nil {
		if err := (&Objects{Group: "enemies", Area: f.Area}).check(0); err != nil {
			return err
		}
	}
	return nil
}
func checkFieldAction(a CharAction) error {
	if a.Node == "" || a.Delay != 0 {
		return fmt.Errorf("领域操作需要节点编号，延时请使用独立节点")
	}
	switch a.Type {
	case "grant":
		g := a.Grant
		if g == nil || !objectKey(g.Group) || !contains([]string{"sum", "max", "unique"}, g.Policy) {
			return fmt.Errorf("领域授予缺少有效效果组或叠加方式")
		}
		if g.Definition != "" || g.DefinitionPath != "" || g.Unit != "" {
			unit := rules.Percent
			if g.Kind == "stat" {
				unit = rules.StatUnit(g.Stat)
			}
			if g.Definition == "" || len(g.Definition) > 128 || len(g.DefinitionPath) > 8192 || g.Unit != string(unit) {
				return fmt.Errorf("领域修正 %s · 定义或单位无效，期望 %s", g.Definition, unit)
			}
		}
		switch g.Kind {
		case "stat":
			if !validStat(g.Stat) {
				return fmt.Errorf("未知领域角色属性 %q", g.Stat)
			}
		case "resist":
			if g.Element != "all" && g.Element != "elemental" && g.Element != "physical" && actorElements[g.Element] == 0 {
				return fmt.Errorf("未知领域抗性 %q", g.Element)
			}
		case "taken", "defense":
		default:
			return fmt.Errorf("无效的领域授予类型 %q", g.Kind)
		}
	case "purge":
		if !objectKey(a.Key) || a.Second != "" && !objectKey(a.Second) {
			return fmt.Errorf("请连接领域槽并选择有效效果组")
		}
		return a.Targets.check(0)
	case "move":
		if a.Op != "" && a.Op != "travel" && a.Op != "pull" {
			return fmt.Errorf("无法识别的位移方式")
		}
		if a.Op == "pull" {
			if err := validateExpr(a.Amount, 0); err != nil {
				return fmt.Errorf("牵引距离无效 %w", err)
			}
			if v := literal(&a.Amount); v != nil && !(*v >= 0 && *v <= 10000) {
				return fmt.Errorf("单次牵引距离须在 0 至 10000 米之间")
			}
		}
		if a.Position == nil {
			return fmt.Errorf("缺少目标坐标")
		}
		return a.Targets.check(0)
	case "eachMember":
		if !objectKey(a.Key) {
			return fmt.Errorf("请连接领域槽")
		}
	case "objects":
		if !contains([]string{"all", "summon", "realm", "field", "cycle"}, a.Op) {
			return fmt.Errorf("无效的对象种类")
		}
		if len(a.Regions) > 2 {
			return fmt.Errorf("最多可接入两个空间范围")
		}
		for i := range a.Regions {
			region := &a.Regions[i]
			if err := (&Objects{Group: "self", Area: region}).check(0); err != nil {
				return err
			}
			if err := checkStrikeInputs(region.Inputs, areaInputs); err != nil {
				return err
			}
		}
		return checkStrikeInputs(a.Inputs, map[string]strikeBound{
			"kind": {0, 4, true}, "objectClass": {0, 1e9, true}, "shareClass": {0, 1, true}, "scenePickup": {0, 1, true}, "take": {0, 256, true}, "pickOrder": {0, 4, true},
		})
	}
	return nil
}
