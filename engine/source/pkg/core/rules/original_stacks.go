package rules

import "fmt"

const (
	OriginalField  = "original.polestar"
	OriginalVortex = "original.vortex"
)

func stackGraphs() []OriginalProductDef {
	// Generate percent units as integers and divide once. This matches the
	// engine's tabulated decimal values at every stack, without float drift.
	p := builder("product.polestarLevels", "星超导 · 逐层效果", OriginalField)
	series := func(group, label, id string, zero, offset, delta float64) {
		p.group(group, label, Number)
		gate := p.op("gt", "已有层数", 1, 0, p.input("stacks", "当前层数", 0, 0), p.constant("零层", Number, 0, 0, 1))
		step := p.op("mul", "累计增长", 1, 2, p.input("stacks", "当前层数", 0, 2), p.num(id+"Step", "每层增长", delta, 0, 3))
		total := p.op("add", "有层数时", 2, 2, p.num(id+"Offset", "初始偏移", offset, 1, 4), step)
		pct := p.op("select", "区分零层", 3, 0, gate, total, p.num(id+"Zero", "零层数值", zero, 2, 4))
		p.op("div", "百分数转系数", 4, 0, pct, p.constant("百分数基数", Number, 100, 3, 4))
		p.arrange()
	}
	series("result", "直接星超导倍率", "power", 100, 140, 5)
	series("secondary", "冰、雷伤害加成", "damage", 20, 28, 1)
	p.group("permit", "层数许可", Boolean)
	p.constant("允许", Boolean, 1, 0, 0)

	v := builder("product.vortexLevels", "星扩散 · 涡流逐层效果", OriginalVortex)
	branch := func(group, label, id string, low, high float64) {
		v.group(group, label, Number)
		gate := v.op("ge", "达到高层", 1, 0, v.input("stacks", "当前层数", 0, 0), v.num(id+"Threshold", "高层起点", 3, 0, 1))
		value := v.op("select", "选择档位", 2, 0, gate, v.num(id+"High", "高层"+label, high, 1, 2), v.num(id+"Low", "低层"+label, low, 1, 3))
		live := v.op("gt", "已有层数", 1, 4, v.input("stacks", "当前层数", 0, 4), v.constant("零层", Number, 0, 0, 5))
		v.op("select", "无层数时归零", 3, 1, live, value, v.constant("无效果", Number, 0, 2, 5))
		v.arrange()
	}
	branch("result", "引爆倍率", "power", 2, 3)
	branch("secondary", "引爆半径（米）", "radius", 6, 8)
	v.group("permit", "层数许可", Boolean)
	v.constant("允许", Boolean, 1, 0, 0)
	return []OriginalProductDef{
		{Identity{"polestarLevels", p.d.Name}, p.d},
		{Identity{"vortexLevels", v.d.Name}, v.d},
	}
}

// The stack domain is finite. Materialize every supported value up front,
// so a bad branch at a rarely reached level is diagnosed before any hit.
func compileStack(p *Program, top int) ([][2]float64, error) {
	items := make([][2]float64, top+1)
	for i := range items {
		v, err := p.Formula(map[string]float64{"stacks": float64(i)}, false)
		if err != nil {
			return nil, fmt.Errorf("%s 第 %d 层 · %w", p.Source.Name, i, err)
		}
		if !v.Allowed || v.Value > 25000 || v.Aux > 100 || top == 6 && i > 0 && v.Aux <= 0 {
			return nil, fmt.Errorf("%s 第 %d 层未通过许可或输出越界，请检查倍率、增伤与引爆半径", p.Source.Name, i)
		}
		items[i] = [2]float64{v.Value, v.Aux}
	}
	return items, nil
}

func (s *ElementSession) StackValue(id string, stack int, secondary bool, reference float64) float64 {
	if o := s.Original(); o != nil {
		a := o.stacks[id]
		if stack >= 0 && stack < len(a) {
			if secondary {
				return a[stack][1]
			}
			return a[stack][0]
		}
	}
	return reference
}
