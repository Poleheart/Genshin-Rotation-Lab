package rules

import (
	"fmt"
	"strings"
)

// The old direct ABI serializes none of the optional context fields. Keep
// its hashes stable and resolve those defaults only at the point of use.
const (
	StepPanel       = "panel.stat"
	StepAttack      = "hit.stat"
	StepHealing     = "heal.given"
	StepReceived    = "heal.received"
	StepReaction    = "reaction.bonus"
	StepShield      = "shield.strength"
	StepFlat        = "hit.flat"
	StepContributor = "reaction.contributor"
	StepStamina     = "action.stamina"
	StepPoise       = "action.poise"
	StepCooldown    = "action.cooldown"
)

func (p Port) IsDirect() bool { return p.Step == "" || p.Step == Direct }
func (p Port) Stage() string {
	if p.Step == "" {
		return Direct
	}
	return p.Step
}
func (p Port) Participant() string {
	if p.Side != "" {
		return p.Side
	}
	switch p.Stage() {
	case StepPanel, StepReceived, StepShield, StepStamina, StepPoise, StepCooldown:
		return "recipient"
	case StepHealing:
		return "healer"
	default:
		return "actor"
	}
}
func StatUnit(stat string) Unit {
	switch stat {
	case "em", "hp", "atk", "def", "base_atk", "base_hp", "base_def":
		return Amount
	case "hp%", "atk%", "def%", "er", "cr", "cd", "dmg%", "heal", "phys%", "geo%", "pyro%", "electro%", "cryo%", "anemo%", "hydro%", "dendro%", "atkspd%",
		"pyro_res", "hydro_res", "electro_res", "cryo_res", "dendro_res", "geo_res", "anemo_res", "physical_res", "movespd%", "taken%",
		"pyro_duration_reduction", "hydro_duration_reduction", "electro_duration_reduction", "cryo_duration_reduction":
		return Percent
	default:
		return ""
	}
}
func (p Port) CheckContext() error {
	stage := p.Stage()
	expectedSide := "actor"
	unit := Percent
	switch stage {
	case StepPanel, StepAttack, StepContributor:
		if stage == StepContributor && p.Stat != "em" && p.Stat != "cr" && p.Stat != "cd" {
			return fmt.Errorf("端口 %s · 反应参与者只读取元素精通、暴击率或暴击伤害", p.ID)
		}
		if stage == StepAttack && (strings.HasSuffix(p.Stat, "_res") || strings.HasSuffix(p.Stat, "_duration_reduction") || p.Stat == "movespd%" || p.Stat == "taken%") {
			return fmt.Errorf("端口 %s · 角色抗性、附着减时、移动速度或受到伤害变化需在面板属性步骤提供", p.ID)
		}
		if stage == StepPanel {
			expectedSide = "recipient"
		}
		unit = StatUnit(p.Stat)
		if unit == "" {
			return fmt.Errorf("端口 %s 缺少有效的面板属性 %q", p.ID, p.Stat)
		}
	case StepFlat:
		unit = Amount
	case StepHealing:
		expectedSide = "healer"
	case StepReceived, StepShield, StepStamina, StepPoise, StepCooldown:
		expectedSide = "recipient"
	case StepReaction:
	case Direct:
		if p.Participant() == "target" {
			expectedSide = "target"
		}
	default:
		return fmt.Errorf("端口 %s 的结算步骤 %q 无效", p.ID, p.Step)
	}
	if p.Participant() != expectedSide {
		return fmt.Errorf("端口 %s · 步骤 %s 不能读取 %s 侧", p.ID, stage, p.Side)
	}
	if stage != StepPanel && stage != StepAttack && stage != StepContributor && p.Stat != "" {
		return fmt.Errorf("端口 %s · 步骤 %s 不接受属性编号", p.ID, stage)
	}
	switch p.Needs {
	case "", "none":
	case "hit":
		if stage != StepAttack && stage != StepContributor && stage != StepFlat && stage != Direct {
			return fmt.Errorf("端口 %s · %s 没有命中上下文", p.ID, stage)
		}
	case "heal":
		if stage != StepReceived && stage != StepHealing {
			return fmt.Errorf("端口 %s · %s 没有治疗上下文", p.ID, stage)
		}
	case "reaction":
		if stage != StepReaction {
			return fmt.Errorf("端口 %s · %s 没有反应上下文", p.ID, stage)
		}
	default:
		return fmt.Errorf("端口 %s 的上下文无效", p.ID)
	}
	if stage != Direct && (p.Unit != unit || p.Combine != "sum" || p.Required || p.Default != 0) {
		return fmt.Errorf("端口 %s · %s 的属性适配器需要 %s、求和、可选且空值为 0", p.ID, stage, unit)
	}
	return nil
}
