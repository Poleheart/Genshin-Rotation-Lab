package blueprint

import (
	"fmt"
	"reflect"
	"slices"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// The source of a lifetime is explicit. Binding a definition never creates
// a state or dispatches a state event. Timer is also the legacy command ABI.
type BindPlan struct {
	Addr            origin `json:"-"`
	Key, Owner, Who string
	Slots           []ClosureEffect
	State           *BuffSelector
	Frames          *Expr
	Hitlag, Extra   bool
	// Provider-scoped formulas are evaluated in the issuing action's scope.
	// This preserves talent levels and variables for team-wide effects.
	Provider bool
	Label    string
	Inputs   nodeInputs
}
type ModRef struct {
	Key   string
	State *BuffSelector
	Slot  string
	Index *Expr
	Field string
}
type ChangeMod struct {
	ModRef
	Op    string
	Value *Expr
}

var modOwners = []string{"mount", "timer", "cast", "attack", "hit", "member", "buff"}
var modSteps = []string{rules.StepPanel, rules.StepAttack, rules.StepHealing, rules.StepReceived, rules.StepReaction, rules.Direct, rules.StepShield, rules.StepFlat, rules.StepContributor, rules.StepStamina, rules.StepPoise, rules.StepCooldown}
var modFields = []string{"exists", "count", "canRead", "id", "initial", "stored", "final", "owner", "receiver", "source", "serial", "step", "side", "kind", "unit", "attribute", "born", "age", "left", "remaining", "available", "spent", "lastHit", "lastTarget", "lastFrame", "priority", "sampleFrame"}

func (p *BindPlan) check() error {
	if p == nil || !objectKey(p.Key) || !slices.Contains(modOwners, p.Owner) || len(p.Slots) == 0 || len(p.Slots) > 16 || !contains([]string{"", "self", "team", "active"}, p.Who) {
		return fmt.Errorf("请检查绑定来源、编号、接收者和 1 至 16 条修正")
	}
	if p.Provider && p.Owner != "mount" && p.Owner != "timer" {
		return fmt.Errorf("绑定 %s 的施加者上下文只适用于本次挂载或独立计时", p.Key)
	}
	for k := range p.Inputs {
		if !contains([]string{"who", "hitlag", "extra", "tag"}, k) || k == "tag" && (!p.Provider || len(p.Slots) != 1 || !contains([]string{"attack", "react"}, p.Slots[0].Source.Kind)) {
			return fmt.Errorf("绑定 %s 的参数 %s 无效", p.Key, k)
		}
	}
	if (p.Owner == "buff") != (p.State != nil) || p.State != nil && !p.State.valid() {
		return fmt.Errorf("绑定 %s 需要有效的 Buff 实例", p.Key)
	}
	if (p.Owner == "timer") != (p.Frames != nil) {
		return fmt.Errorf("绑定 %s 的独立计时需要持续帧", p.Key)
	}
	if p.Frames != nil {
		if err := validateExpr(*p.Frames, 0); err != nil {
			return err
		}
		if n := literal(p.Frames); n != nil && !validObjectFrame(*n, 0) {
			return fmt.Errorf("绑定 %s 的持续帧无效", p.Key)
		}
	}
	ids := map[string]bool{}
	for i, slot := range p.Slots {
		if !objectKey(slot.ID) || ids[slot.ID] || strings.Contains(slot.ID, ".") {
			return fmt.Errorf("绑定 %s 的槽 %q 重复或无效", p.Key, slot.ID)
		}
		ids[slot.ID] = true
		m := slot.Source
		if err := validateMod("capture", i, m); err != nil {
			return fmt.Errorf("绑定 %s / %s: %w", p.Key, slot.ID, err)
		}
		if m.Signature == nil {
			return fmt.Errorf("绑定 %s / %s 需要构造修正", p.Key, slot.ID)
		}
		if p.Owner == "attack" || p.Owner == "hit" || p.Owner == "cast" {
			if m.Kind != "attack" && m.Kind != "port" {
				return fmt.Errorf("绑定 %s 的本次攻击、命中或施放仅支持命中属性与直接伤害", p.Key)
			}
			if p.Owner == "hit" && m.Signature.Sample == "launch" {
				return fmt.Errorf("绑定 %s 在逐目标结算前已错过发射采样", p.Key)
			}
		}
		if m.Provide != nil && m.Provide.Native != "" && (m.Signature.Sample == "launch" || m.Signature.Side == "target" || p.Owner == "attack" || p.Owner == "hit" || p.Owner == "cast") {
			return fmt.Errorf("绑定 %s 的原生替代需要稳定的角色侧来源", p.Key)
		}
	}
	return checkPools(p.Key, p.Slots)
}

func (q ModRef) check(read bool, depth int) error {
	if (q.Key == "") == (q.State == nil) || q.State != nil && !q.State.valid() || q.Slot == "" {
		return fmt.Errorf("修正引用必须选择一个绑定或状态和固定槽")
	}
	if read && !slices.Contains(modFields, q.Field) {
		return fmt.Errorf("修正没有字段 %s", q.Field)
	}
	if q.Index != nil {
		return validateExprScope(*q.Index, depth+1, nil)
	}
	return nil
}
func (c *ChangeMod) check() error {
	if c == nil || c.Op != "write" && c.Op != "revoke" || (c.Op == "write") != (c.Value != nil) {
		return fmt.Errorf("写入或撤销修正的参数不完整")
	}
	if err := c.ModRef.check(false, 0); err != nil {
		return err
	}
	if c.Value != nil {
		return validateExpr(*c.Value, 0)
	}
	return nil
}

// A live value can depend on another binding's final value. Stored values
// are roots. Walk across calls after expansion so nested cycles are visible.
func checkModGraph(tree any) error {
	type key struct{ node, slot string }
	edges := map[key][]key{}
	owners := map[string]string{}
	var reads []ModRef
	err := inspectIR(reflect.ValueOf(tree), func(x any) error {
		switch v := x.(type) {
		case BindPlan:
			owners[v.Key] = v.Owner
			for _, slot := range v.Slots {
				src := key{v.Key, slot.ID}
				if slot.Source.Signature == nil || slot.Source.Signature.Sample == "capture" {
					continue
				}
				_ = inspectIR(reflect.ValueOf(slot.Source.Value), func(y any) error {
					if r, ok := y.(ModRef); ok && r.Field == "final" && r.Key != "" {
						edges[src] = append(edges[src], key{r.Key, r.Slot})
					}
					return nil
				})
			}
		case ModRef:
			reads = append(reads, v)
		}
		return nil
	})
	if err != nil {
		return err
	}
	for _, q := range reads {
		if q.Field == "left" && q.State == nil && owners[q.Key] != "timer" && owners[q.Key] != "buff" {
			return fmt.Errorf("绑定 %s 没有可读取的剩余帧", q.Key)
		}
	}
	done, open := map[key]bool{}, map[key]bool{}
	var visit func(key, string) error
	visit = func(k key, path string) error {
		if done[k] {
			return nil
		}
		path += k.node + "." + k.slot
		if open[k] {
			return fmt.Errorf("实时修正循环 %s", path)
		}
		open[k] = true
		for _, next := range edges[k] {
			if err := visit(next, path+" → "); err != nil {
				return err
			}
		}
		delete(open, k)
		done[k] = true
		return nil
	}
	for k := range edges {
		if err := visit(k, ""); err != nil {
			return err
		}
	}
	return nil
}
