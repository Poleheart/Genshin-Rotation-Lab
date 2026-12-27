package rules

import (
	"fmt"
	"math"
)

// Each row below declares a group interface and default values. Runtime code
// only consumes evaluated outputs, never reads the backing UI attributes.
// A user can replace any leaf with an arithmetic subgraph.
type productField struct {
	id, label               string
	value, minimum, maximum float64
	integer                 bool
}
type productType struct {
	id, label string
	fields    []productField
}

func productTypes() []productType {
	n := func(id, name string, v float64) productField { return productField{id, name, v, 0, 25000, false} }
	frames := func(id, name string, v float64) productField {
		return productField{id, name + "（帧）", v, 1, 36000, true}
	}
	metres := func(id, name string, v float64) productField {
		return productField{id, name + "（米）", v, .01, 100, false}
	}
	limit := func(label string, v, maximum float64) productField {
		return productField{"limit", label, v, 1, maximum, true}
	}
	dur := func(v float64) productField { return frames("duration", "持续时间", v) }
	icd := func(v float64) productField { return frames("icd", "触发间隔", v) }
	freq := func(v float64) productField { return frames("interval", "周期", v) }
	radius := func(v float64) productField { return metres("radius", "作用半径", v) }
	delay := func(v float64) productField { return frames("delay", "命中延迟", v) }
	return []productType{
		{"quicken", "原激化", []productField{frames("base", "基础时长", 360), n("slope", "每点延长帧", 12)}},
		{"freeze", "冻结与碎冰", []productField{icd(12), n("decay", "初始每秒衰减", 10), n("accel", "每秒衰减增量", 2.5)}},
		{"overload", "超载冲击", []productField{icd(6), radius(3), delay(1), n("poise", "削韧值", 90)}},
		{"superconduct", "超导冲击", []productField{icd(6), radius(3), delay(1), frames("duration", "减抗持续", 720), n("shred", "物理减抗比例", .4)}},
		{"charged", "感电", []productField{freq(60), delay(10), frames("wane", "扣量延迟", 6), n("loss", "每次消耗量", 10)}},
		{"swirl", "扩散", []productField{icd(6), radius(5), delay(1), frames("spread", "向外扩散延迟", 4), n("slope", "扩散附着系数", 1.25), n("base", "扩散附着基数", 25)}},
		{"crystal", "结晶晶片", []productField{icd(60), frames("delay", "生成延迟", 23), dur(900), limit("晶片上限", 3, 32), frames("pickup", "可拾取延迟", 31), frames("shield", "护盾持续", 906), metres("extra", "生成偏移", .5), n("strength", "基础吸收量倍率", 1), n("emScale", "精通系数", 40./9.), productField{"emBase", "精通基数", 1400, 1, 25000, false}}},
		{"burn", "燃烧与燃料", []productField{freq(15), radius(1), n("aura", "燃烧初始量", 50), n("tax", "燃料转化率", .8), n("loss", "每秒最少衰减", 10), n("gauge", "每次火附着量", 25), frames("base", "燃料基础时长", 420), n("slope", "燃料每点持续帧", 6)}},
		{"core", "草原核与迸发", []productField{dur(300), frames("spawn", "生成延迟", 30), delay(1), radius(5), n("power", "迸发倍率", 2), limit("草原核上限", 5, 32), n("self", "对自己倍率", .02), metres("extra", "生成偏移", .5)}},
		{"hyperbloom", "超绽放追踪", []productField{delay(60), metres("search", "寻敌半径", 15), radius(1)}},
		{"burgeon", "烈绽放", []productField{delay(1), radius(5)}},
		{"cloud", "月感电 · 雷暴云", []productField{dur(330), frames("first", "首次检测", 9), freq(6), icd(120), radius(8), n("loss", "每次消耗量", 10), frames("extra", "额外攻击延迟", 36), n("reaction", "间接月感电倍率", 3), n("direct", "直接月感电倍率", 3)}},
		{"dew", "月绽放 · 草露", []productField{frames("window", "生成窗口", 150), frames("cost", "基础生成周期", 146), n("direct", "直接月绽放倍率", 1)}},
		{"moondrift", "月结晶", []productField{dur(540), metres("distance", "判定距离", 20), frames("first", "第一击", 13), frames("second", "第二击", 25), frames("third", "第三击", 37), frames("travel", "飞行时间", 10), n("reaction", "间接月结晶倍率", 1.6), n("direct", "直接月结晶倍率", 1.6), limit("累计次数上限", 6, 60), productField{"cost", "共鸣所需次数", 3, 1, 60, true}}},
		{"polestar", "星超导 · 领域", []productField{dur(360), freq(240), radius(15), icd(6), n("shred", "物理减抗比例", .4), limit("叠层上限", 12, 12)}},
		{"vortex", "星扩散 · 涡流", []productField{dur(180), radius(5), delay(3), n("initial", "初次倍率", .75), limit("引爆层数", 6, 6), n("direct", "直接星扩散基数", 1), n("reaction", "间接星扩散倍率", 1), n("gauge", "引爆附着量", 25), frames("buff", "增益持续", 480)}},
		{"contributors", "月感电、月结晶与星扩散 · 贡献权重", []productField{n("rank1", "第一名权重", .6), n("rank2", "第二名权重", .3), n("rank3", "第三名权重", .05), n("rank4", "第四名权重", .05)}},
	}
}
func productTemplates() []OriginalProductDef {
	var list []OriginalProductDef
	for _, t := range productTypes() {
		b := builder("product."+t.id, t.label, OriginalProduct)
		b.group("result", t.label, Number)
		for i, f := range t.fields {
			id := b.num(f.id, f.label, f.value, 0, i)
			if i == 0 {
				b.g.OutputName = f.label
			} else {
				b.g.Results = append(b.g.Results, GroupResult{Identity: Identity{"out." + f.id, f.label}, Unit: Number, Source: id})
			}
		}
		b.g.Output = b.g.Nodes[0].ID
		b.group("permit", "参数许可", Boolean)
		b.constant("允许", Boolean, 1, 0, 0)
		list = append(list, OriginalProductDef{Identity{t.id, t.label}, b.d})
	}
	return list
}

func compileProduct(p *Program, id string) (map[string]float64, error) {
	for _, t := range productTypes() {
		if id != t.id {
			continue
		}
		v, err := p.Formula(nil, false)
		if err != nil {
			return nil, fmt.Errorf("%s · %w", t.label, err)
		}
		if !v.Allowed || len(v.Exports) != len(t.fields)-1 {
			return nil, fmt.Errorf("%s 参数组未通过许可或输出数量不完整", t.label)
		}
		data := map[string]float64{}
		for i, f := range t.fields {
			x, ok := v.Exports["out."+f.id]
			if i == 0 {
				x, ok = v.Value, true
			}
			if !ok || !finite(x) || x < f.minimum || x > f.maximum || f.integer && x != math.Trunc(x) {
				return nil, fmt.Errorf("%s · %s 输出缺失或超出 %g 至 %g，帧数必须为整数", t.label, f.label, f.minimum, f.maximum)
			}
			data[f.id] = x
		}
		if id == "moondrift" && (data["first"] > data["second"] || data["second"] > data["third"]) {
			return nil, fmt.Errorf("月结晶三次命中帧应按先后排列")
		}
		if id == "moondrift" && data["cost"] > data["limit"] {
			return nil, fmt.Errorf("月结晶共鸣所需次数不能超过累计上限")
		}
		if id == "crystal" && data["pickup"] >= data["duration"] {
			return nil, fmt.Errorf("晶片可拾取延迟必须小于晶片持续时间")
		}
		if id == "freeze" && data["decay"] == 0 && data["accel"] == 0 {
			return nil, fmt.Errorf("冻结衰减和增量不可同时为零")
		}
		return data, nil
	}
	return nil, fmt.Errorf("未定义的原版产物 %s", id)
}
