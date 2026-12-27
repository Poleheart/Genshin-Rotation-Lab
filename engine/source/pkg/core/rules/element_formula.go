// Pure formulas shared by element, matrix and native reaction steps.
package rules

import (
	"fmt"
	"maps"
	"math"
)

const (
	ElementContext  = "elements.v1"
	ApplyElement    = "element.apply"
	Amplify         = "reaction.amplify"
	AddBase         = "reaction.add"
	Strike          = "reaction.strike"
	Product         = "reaction.product"
	NativeAmplify   = "native.amplify"
	NativeCatalyze  = "native.catalyze"
	NativeTransform = "native.transform"
	NativeDirect    = "native.direct"
	NativeSpecial   = "native.special"
)

type FormulaSpec struct {
	Identity
	Fields  map[string]Unit    `json:"fields"`
	Unit    Unit               `json:"unit"`
	Output  string             `json:"output"`
	Aux     string             `json:"aux,omitempty"`
	Example map[string]float64 `json:"example"`
}

func formulaSpecs() map[string]FormulaSpec {
	specs := map[string]FormulaSpec{}
	common := map[string]Unit{
		"frame": Number, "actor": Number, "target": Number, "actorLevel": Number, "em": Amount,
		"tag": Number, "element": Number, "levelBase": Amount,
	}
	application := map[string]Unit{
		"incoming": Number, "existing": Number, "auraCount": Number, "cooldown": Number,
		"sourceFrame": Number, "hit": Number, "icdGroup": Number, "icdTag": Number,
	}
	matching := maps.Clone(application)
	matching["reverse"] = Boolean
	matching["aura"] = Number
	matching["owner"] = Number
	native := map[string]Unit{"reactBonus": Percent}
	direct := map[string]Unit{"reactBonus": Percent, "multiplier": Factor, "baseBonus": Percent, "flat": Amount, "scaling": Amount, "talent": Factor}
	examples := map[string]float64{
		"frame": 60, "actor": 1, "target": 1, "actorLevel": 90, "em": 200, "tag": 4, "element": 1, "levelBase": 1446.85,
		"incoming": 1, "existing": 0.8, "auraCount": 1, "cooldown": 0, "sourceFrame": 45, "hit": 1, "icdGroup": 1, "icdTag": 1, "reverse": 0, "aura": 2, "owner": 2,
		"reactBonus": 0.1, "multiplier": 1.5, "baseBonus": 0.2, "flat": 50, "scaling": 1500, "talent": 2, "elevation": 0.05,
	}
	add := func(id, name string, unit Unit, output, aux string, extra map[string]Unit) {
		fields := maps.Clone(common)
		maps.Copy(fields, extra)
		example := map[string]float64{}
		for k := range fields {
			example[k] = examples[k]
		}
		specs[id] = FormulaSpec{Identity{id, name}, fields, unit, output, aux, example}
	}
	add(ApplyElement, "元素附着", Number, "附着量（U）", "持续帧", application)
	add(Amplify, "增幅原击", Factor, "增幅倍率", "消耗量（U）", matching)
	add(AddBase, "追加基础伤害", Amount, "基础伤害附加值", "消耗量（U）", matching)
	add(Strike, "独立伤害", Amount, "抗性前伤害", "消耗量（U）", matching)
	add(Product, "延时产物", Amount, "抗性前伤害", "消耗量（U）", matching)
	add(NativeCatalyze, "原生 · 激化", Amount, "激化基础值", "", native)
	add(NativeTransform, "原生 · 剧变", Amount, "剧变基础值", "", native)
	add(NativeAmplify, "原生 · 增幅", Factor, "增幅倍率", "", map[string]Unit{"reactBonus": Percent, "multiplier": Factor})
	add(NativeDirect, "原生 · 直接月与星反应", Amount, "防御前伤害", "", direct)
	add(NativeSpecial, "原生 · 间接月与星反应", Amount, "参与者伤害", "", map[string]Unit{"reactBonus": Percent, "multiplier": Factor, "flat": Amount, "baseBonus": Percent, "elevation": Percent})
	originalSpecs(specs)
	return specs
}

var elementSpecs = formulaSpecs()

type FormulaPreview struct {
	Stops   []string           `json:"stops,omitempty"`
	Exports map[string]float64 `json:"exports,omitempty"`
	Allowed bool               `json:"allowed"`
	Value   float64            `json:"value"`
	Aux     float64            `json:"aux"`
	Values  map[string]float64 `json:"values,omitempty"`
}

func CompileFormula(d Definition) (*Program, error) {
	if len(d.Steps) != 1 {
		return nil, fmt.Errorf("元素与反应公式每次只能绑定一个步骤")
	}
	spec, ok := elementSpecs[d.Steps[0].ID]
	if !ok {
		return nil, fmt.Errorf("未开放的元素与反应步骤 %s", d.Steps[0].ID)
	}
	return compileGraph(d, &spec)
}

func (p *Program) Formula(inputs map[string]float64, details bool) (FormulaPreview, error) {
	step := p.Source.Steps[0]
	if step.Context != ElementContext {
		return FormulaPreview{}, fmt.Errorf("需要元素或反应公式")
	}
	e := evaluator{p: p, f: &Frozen{Inputs: inputs}, memo: make([]float64, len(p.Code)), done: make([]bool, len(p.Code))}
	if details {
		e.out.Values = map[string]float64{}
	}
	v := FormulaPreview{Allowed: e.get(p.crit) != 0}
	if v.Allowed {
		v.Value = e.get(p.result)
		if len(p.exports) > 0 {
			v.Exports = make(map[string]float64, len(p.exports))
			for k, i := range p.exports {
				v.Exports[k] = e.get(i)
			}
		}
		if p.aux >= 0 {
			v.Aux = e.get(p.aux)
		}
	}
	if e.err != nil {
		return v, e.err
	}
	v.Values = e.out.Values
	if !v.Allowed {
		if details {
			v.Stops = e.blockingPredicates(p.crit)
		}
		return v, nil
	}
	if v.Value < 0 || v.Value > 1e12 {
		return v, fmt.Errorf("%s · 公式输出必须在 0 至 10¹² 之间", step.Output)
	}
	if p.aux >= 0 && (v.Aux < 0 || v.Aux > 1e6) {
		return v, fmt.Errorf("%s · %s 必须在 0 至 100 万之间", step.Aux, elementSpecs[step.ID].Aux)
	}
	if step.ID == OriginalApply && (v.Value <= 0 || v.Value > 25000 || v.Aux < 1) {
		return v, fmt.Errorf("原版附着量应在 (0, 25000]，衰减时长至少 1 帧。拒绝附着请使用许可条件")
	}
	if (step.ID == OriginalMatch || step.ID == OriginalConsume) && v.Value > 25000 {
		return v, fmt.Errorf("消耗系数应在 0 至 25000 之间")
	}
	if step.ID == ApplyElement && (v.Value <= 0 || v.Value > 1000 || v.Aux < 1 || math.Trunc(v.Aux) != v.Aux) {
		return v, fmt.Errorf("附着量应在 (0, 1000] U，持续帧应为正整数。拒绝附着请使用许可条件")
	}
	return v, nil
}

// Identify the tested predicates that actually blocked the command. Do not
// visit unselected inputs of a switch or evaluate the skipped side of &&/||.
func (e *evaluator) blockingPredicates(root int) []string {
	var result []string
	var visit func(int)
	seen := make([]bool, len(e.p.Code))
	visit = func(i int) {
		if seen[i] || !e.done[i] || len(result) >= 8 {
			return
		}
		seen[i] = true
		n := e.p.Code[i]
		switch n.Op {
		case "and", "or":
			for _, j := range n.Args {
				if e.done[j] && e.memo[j] == e.memo[i] {
					visit(j)
				}
			}
		case "not", "call":
			visit(n.Args[0])
		case "select":
			if e.memo[n.Args[0]] != 0 {
				visit(n.Args[1])
			} else {
				visit(n.Args[2])
			}
		default:
			result = append(result, n.ID)
		}
	}
	visit(root)
	return result
}
