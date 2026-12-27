package rules

import "fmt"

var stageList = []Identity{
	{"init", "初始化"}, {"frame", "逐帧衰减"}, {"hit", "命中与映射"}, {"icd", "附着冷却与许可"},
	{"native", "原生反应"}, {"matrix", "反应矩阵"}, {"damage", "伤害计算"}, {"settle", "目标结算"}, {"attach", "未反应时附着"}, {"end", "结束"},
}

// The engine owns phase boundaries. Only the first-refusal order of the two
// matchers may change. Do not implicitly resolve ambiguous plans by map order.
func Flow(first bool) []Stage {
	ids := append([]Identity(nil), stageList...)
	if first {
		ids[4], ids[5] = ids[5], ids[4]
	}
	a := make([]Stage, len(ids))
	for i, n := range ids {
		a[i] = Stage{n.ID, []string{}}
		if i > 0 {
			a[i].After = append(a[i].After, ids[i-1].ID)
		}
	}
	return a
}

func compileFlow(flow []Stage) ([]string, bool, error) {
	names := map[string]string{}
	for _, s := range stageList {
		names[s.ID] = s.Name
	}
	deps := map[string]map[string]bool{}
	for _, s := range flow {
		if names[s.ID] == "" || deps[s.ID] != nil {
			return nil, false, fmt.Errorf("流程步骤 %q 未开放或重复接管", s.ID)
		}
		deps[s.ID] = map[string]bool{}
		for _, id := range s.After {
			if names[id] == "" || deps[s.ID][id] {
				return nil, false, fmt.Errorf("步骤 %s 存在悬空或重复依赖 %q", names[s.ID], id)
			}
			deps[s.ID][id] = true
		}
	}
	for _, s := range stageList {
		if deps[s.ID] == nil {
			return nil, false, fmt.Errorf("流程缺少 %s 步骤", s.Name)
		}
	}
	// Transitive closure distinguishes a dependency cycle from a missing edge.
	for _, mid := range stageList {
		for _, s := range stageList {
			if deps[s.ID][mid.ID] {
				for key := range deps[mid.ID] {
					deps[s.ID][key] = true
				}
			}
		}
	}
	for _, s := range stageList {
		if deps[s.ID][s.ID] {
			return nil, false, fmt.Errorf("流程依赖成环，涉及 %s，不能在同帧循环提交", s.Name)
		}
	}
	first := deps["native"]["matrix"]
	chain := Flow(first)
	order := make([]string, len(chain))
	for i, x := range chain {
		order[i] = x.ID
		if i > 0 && !deps[x.ID][order[i-1]] {
			return nil, false, fmt.Errorf("流程依赖缺失或顺序不允许，请指定 %s 与 %s 的先后关系", names[order[i-1]], names[x.ID])
		}
	}
	return order, first, nil
}

type ElementCatalog struct {
	Specs       map[string]FormulaSpec `json:"specs"`
	Templates   map[string]Definition  `json:"templates"`
	Signatures  map[string][][]Unit    `json:"signatures"`
	Stages      []Identity             `json:"stages"`
	Native      map[string]int         `json:"native"`
	NativeFirst []Stage                `json:"nativeFirst"`
	MatrixFirst []Stage                `json:"matrixFirst"`
	Example     ElementSet             `json:"example"`
	Original    ElementSet             `json:"original"`
}

func ElementTools() ElementCatalog {
	c := ElementCatalog{
		Specs: elementSpecs, Templates: map[string]Definition{}, Signatures: signatures, Stages: stageList, Native: nativeElements,
		NativeFirst: Flow(false), MatrixFirst: Flow(true), Example: ElementExample(), Original: OriginalSet(),
	}
	for id := range elementSpecs {
		if id == OriginalMatch || id == OriginalApply || id == OriginalConsume || id == OriginalProduct || id == OriginalVortex || id == OriginalField {
			continue
		}
		c.Templates[id] = FormulaTemplate(id)
	}
	return c
}
func ElementExample() ElementSet {
	return ElementSet{
		Identity: Identity{"example.lumen", "示例 · 辉光反应"}, Format: ElementFormat, Version: ABI, Revision: 1, Budget: 512,
		Elements: []ElementDef{{Identity: Identity{"lumen", "辉光"}, Code: 100, Revision: 1, Color: "#F5CF72", Resistance: 0.1, Formula: FormulaTemplate(ApplyElement)}},
		Reactions: []ReactionDef{
			{Identity: Identity{"flare", "灼辉"}, Revision: 1, Trigger: "pyro", Aura: "lumen", Reverse: true, Priority: 20, Path: Amplify, Formula: FormulaTemplate(Amplify)},
			{Identity: Identity{"prism", "折光"}, Revision: 1, Trigger: "hydro", Aura: "lumen", Reverse: true, Priority: 10, Path: Product, Damage: "lumen", Delay: 30, Formula: FormulaTemplate(Product)},
		},
		Native: []Definition{},
		Routes: []ElementRoute{{Slot: 0, From: "cryo", Tag: -1, To: "lumen", Gauge: 0}},
		Flow:   Flow(true),
	}
}
