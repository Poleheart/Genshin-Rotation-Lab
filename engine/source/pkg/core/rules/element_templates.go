package rules

// Templates are editable pure graphs. No node knows a reaction by name.
func FormulaTemplate(id string) Definition {
	spec, ok := elementSpecs[id]
	if !ok {
		return Definition{}
	}
	d := Definition{Identity: Identity{"fx." + id, spec.Name}, Format: Format, Version: ABI, Revision: 1,
		Requires:   []Dependency{{"operators", OperatorSet, ABI}, {"context", ElementContext, ABI}},
		Attributes: []Attribute{}, Ports: []Port{}}
	step := Step{ID: id, Context: ElementContext, Capability: "pure", Output: "path", Crit: "permit"}
	group := func(gid, label string, unit Unit) {
		d.Groups = append(d.Groups, Group{Identity: Identity{gid, label}, Capability: "pure", Result: unit, OutputName: label})
	}
	add := func(n Node, col, row int) string {
		g := &d.Groups[len(d.Groups)-1]
		n.X = 40 + float64(col)*253
		n.Y = 70 + float64(row)*156
		g.Nodes = append(g.Nodes, n)
		g.Output = n.ID
		return n.ID
	}
	in := func(field, name string, c, r int) string {
		return add(Node{Identity: Identity{"f." + field, name}, Op: "input", Ref: field}, c, r)
	}
	attr := func(k, name string, u Unit, val float64, c, r int) string {
		d.Attributes = append(d.Attributes, Attribute{Identity: Identity{k, name}, Unit: u, Value: val})
		return add(Node{Identity: Identity{"a." + k, name}, Op: "attr", Ref: k}, c, r)
	}
	op := func(k, name, o string, c, r int, args ...string) string {
		return add(Node{Identity: Identity{k, name}, Op: o, Args: args}, c, r)
	}
	group(step.Output, spec.Output, spec.Unit)
	switch id {
	case ApplyElement:
		op("residue", "附着量", "mul", 1, 0, in("incoming", "来量（U）", 0, 0), attr("tax", "附着比例", Number, 0.8, 0, 1))
	case Amplify:
		attr("power", "原击倍率", Factor, 1.5, 0, 0)
	case Strike, Product, AddBase:
		op("request", "反应基础伤害", "mul", 1, 0, in("levelBase", "等级系数", 0, 0), attr("power", "反应倍率", Factor, 2, 0, 1))
	default:
		scale, base := 6., 2000.
		switch id {
		case NativeAmplify:
			scale, base = 2.78, 1400
		case NativeCatalyze:
			scale, base = 5, 1200
		case NativeTransform:
			scale = 16
		}
		// Reproduce native order of operations, including 1 + EM bonus before
		// adding reaction bonus. A real subgraph can be replaced or instanced.
		factor := add(Node{Identity: Identity{"mastery", "精通与反应加成"}, Op: "call", Ref: "masteryGroup"}, 0, 0)
		switch id {
		case NativeAmplify:
			op("result", "增幅倍率", "mul", 1, 0, in("multiplier", "反应倍率", 0, 1), factor)
		case NativeTransform, NativeCatalyze:
			op("result", "反应基础值", "mul", 1, 0, factor, in("levelBase", "等级系数", 0, 1))
		case NativeDirect:
			base := op("base", "天赋基础伤害", "mul", 1, 1, in("talent", "天赋倍率", 0, 1), in("scaling", "基础属性", 0, 2))
			bonus := op("bonus", "基础倍率", "onePlus", 1, 3, in("baseBonus", "基础伤害加成", 0, 3))
			base = op("boost", "基础加成后", "mul", 2, 1, base, bonus)
			base = op("reaction", "反应基础伤害", "mul", 3, 1, base, in("multiplier", "反应倍率", 2, 2))
			base = op("scaled", "精通与反应加成后", "mul", 4, 0, base, factor)
			op("result", "防御前伤害", "add", 5, 0, base, in("flat", "基础伤害附加值", 4, 1))
		case NativeSpecial:
			mult := op("reaction", "反应倍率合计", "mul", 1, 0, in("multiplier", "反应倍率", 0, 1), factor)
			base := op("scaled", "反应基础伤害", "mul", 2, 0, mult, in("levelBase", "等级系数", 1, 1))
			bonus := op("bonus", "基础倍率", "onePlus", 2, 2, in("baseBonus", "基础伤害加成", 1, 2))
			base = op("boost", "基础加成后", "mul", 3, 0, base, bonus)
			base = op("before", "擢升前伤害", "add", 4, 0, base, in("flat", "基础伤害附加值", 3, 1))
			up := op("raise", "擢升因子", "onePlus", 4, 2, in("elevation", "伤害擢升", 3, 2))
			op("result", "参与者伤害", "mul", 5, 0, base, up)
		}
		group("masteryGroup", "精通与反应加成", Factor)
		em := in("em", "元素精通", 0, 1)
		a := op("above", "精通项分子", "mul", 1, 0, attr("emScale", "精通系数", Number, scale, 0, 0), em)
		b := op("below", "精通项分母", "add", 1, 2, attr("emBase", "精通基数", Amount, base, 0, 2), em)
		part := op("portion", "精通收益", "div", 2, 1, a, b)
		one := add(Node{Identity: Identity{"one", "基准值"}, Op: "const", Unit: Number, Value: 1}, 2, 0)
		coef := op("coeff", "计入精通", "add", 3, 0, one, part)
		bonus := op("extra", "反应加成转数值", "scalar", 3, 2, in("reactBonus", "反应加成", 2, 2))
		sum := op("sum", "合计", "add", 4, 0, coef, bonus)
		op("out", "转倍率", "factor", 5, 0, sum)
	}
	group(step.Crit, "许可条件", Boolean)
	if id == ApplyElement {
		op("ready", "冷却结束", "le", 1, 0, in("cooldown", "独立冷却剩余帧", 0, 0), add(Node{Identity: Identity{"zero", "零帧"}, Op: "const", Unit: Number}, 0, 1))
	} else {
		add(Node{Identity: Identity{"allow", "允许"}, Op: "const", Unit: Boolean, Value: 1}, 0, 0)
	}
	if spec.Aux != "" {
		step.Aux = "auxiliary"
		group(step.Aux, spec.Aux, Number)
		if id == ApplyElement {
			attr("lifetime", "持续帧", Number, 600, 0, 0)
		} else {
			op("consume", "请求消耗量", "mul", 1, 0, in("incoming", "来量（U）", 0, 0), attr("drain", "消耗比例", Number, 0.5, 0, 1))
		}
	}
	d.Steps = []Step{step}
	return d
}
