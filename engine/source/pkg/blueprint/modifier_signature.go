package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"reflect"
)

// Immutable across calls to a compiled definition. Per-request inputs are
// resolved against the receiving port only after the definition is bound.
type ModifierSignature struct {
	CostGroup                             string `json:"costGroup,omitempty"`
	Step, Side, Sample, Node, Alias, Path string
	Unit                                  rules.Unit
	Gate, Priority                        *Expr
}

func (m *Mod) signaturePort() rules.Port {
	sig := m.Signature
	if sig == nil {
		return rules.Port{ID: m.Provide.Port, Unit: m.Provide.Unit}
	}
	p := rules.Port{ID: sig.Alias, Step: sig.Step, Side: sig.Side, Unit: sig.Unit, Combine: "sum"}
	switch p.Step {
	case rules.StepPanel, rules.StepAttack, rules.StepContributor:
		p.Stat = m.Stat
	case rules.Direct:
		if m.Provide != nil {
			p.ID = m.Provide.Port
		}
	}
	return p
}
func (m *Mod) checkSignature() error {
	sig := m.Signature
	if sig.Node == "" || len(sig.Node) > 128 || len(sig.Path) > 8192 || sig.Alias != "" && !simpleKey.MatchString(sig.Alias) {
		return fmt.Errorf("无效定义编号、调用路径或端口别名")
	}
	if sig.CostGroup != "" && (sig.Step != rules.StepStamina || !simpleKey.MatchString(sig.CostGroup)) {
		return fmt.Errorf("体力互斥组只接受有效的动作体力修正编号")
	}
	p := m.signaturePort()
	if err := p.CheckContext(); err != nil {
		return err
	}
	if !contains([]string{"capture", "live", "launch"}, sig.Sample) || sig.Sample == "launch" && !p.IsDirect() {
		return fmt.Errorf("步骤 %s 无法在 %s 采样", sig.Step, sig.Sample)
	}
	expected := map[string]string{rules.StepPanel: "stat", rules.StepAttack: "attack", rules.StepFlat: "attack", rules.StepContributor: "attack", rules.StepHealing: "stat", rules.StepReceived: "healBonus", rules.StepShield: "shieldBonus", rules.StepStamina: "stamina", rules.StepCooldown: "cooldown", rules.StepPoise: "poiseReduction", rules.StepReaction: "react", rules.Direct: "port"}
	if expected[sig.Step] != m.Kind || sig.Step == rules.StepFlat && m.Stat != "" || sig.Step == rules.StepHealing && m.Stat != "heal" || m.Kind != "port" && (m.Provide != nil || sig.Priority != nil) {
		return fmt.Errorf("步骤 %s 与修正类型 %s 不匹配", sig.Step, m.Kind)
	}
	if p.IsDirect() && (m.Provide == nil || m.Provide.Unit != sig.Unit || sig.Alias != "" || sig.Gate != nil) {
		return fmt.Errorf("直伤端口与声明不一致")
	}
	for _, e := range []*Expr{sig.Gate, sig.Priority} {
		if e != nil {
			if err := validateExpr(*e, 0); err != nil {
				return err
			}
		}
	}
	check := func(e *Expr, canHit, metadata bool) error {
		if e == nil || canHit {
			return nil
		}
		return inspectIR(reflect.ValueOf(e), func(v any) error {
			if src, ok := v.(Source); ok && src.Op == "event" && contains([]string{"tag", "isElement", "heldSkill", "crit", "damage", "hit"}, src.Field) {
				if metadata && (src.Field == "tag" || src.Field == "isElement" || src.Field == "heldSkill") {
					return nil
				}
				return fmt.Errorf("步骤 %s 在此时点没有命中数据 %s", sig.Step, src.Field)
			}
			return nil
		})
	}
	hit := p.IsDirect() || sig.Step == rules.StepAttack || sig.Step == rules.StepFlat || sig.Step == rules.StepContributor
	if err := check(sig.Gate, hit, sig.Step == rules.StepReaction); err != nil {
		return err
	}
	if err := check(sig.Priority, false, false); err != nil {
		return err
	}
	return check(&m.Value, hit && sig.Sample == "live", sig.Step == rules.StepReaction && sig.Sample == "live")
}
func (m *Mod) matches(p rules.Port) bool {
	ref := m.signaturePort()
	return p.Public && p.Unit == ref.Unit && p.Stage() == ref.Stage() && p.Participant() == ref.Participant() && p.Stat == ref.Stat
}
