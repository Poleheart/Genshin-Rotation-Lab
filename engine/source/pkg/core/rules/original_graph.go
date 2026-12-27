// A stock rule is a normal, editable formula. Durability is kept in the
// engine's original scale inside the graph so multiplying by .8 and updating
// decay retain the same rounding as the reference engine (25 units per U).
package rules

import (
	"fmt"
	"maps"
	"strings"
)

const (
	OriginalApply   = "original.apply"
	OriginalMatch   = "original.match"
	OriginalConsume = "original.consume"
	OriginalProduct = "original.product"
)

func originalSpecs(dst map[string]FormulaSpec) {
	common := map[string]Unit{"epsilon": Number, "frame": Number, "actor": Number, "target": Number, "element": Number,
		"incomingRaw": Number, "existingRaw": Number, "incoming": Number, "existing": Number, "aura": Number,
		"sourceFrame": Number, "hit": Number, "tag": Number, "icdGroup": Number, "icdTag": Number}
	values := map[string]float64{"epsilon": 1e-11, "frame": 60, "actor": 1, "target": 1, "element": 1, "aura": 2, "incomingRaw": 25, "existingRaw": 20,
		"incoming": 1, "existing": .8, "sourceFrame": 45, "hit": 1, "tag": 4, "icdGroup": 1, "icdTag": 1, "actorLevel": 90, "em": 200, "levelBase": 1446.85}
	add := func(id, name, out, aux string, fields map[string]Unit) {
		demo := map[string]float64{}
		for k := range fields {
			demo[k] = values[k]
		}
		dst[id] = FormulaSpec{Identity: Identity{id, name}, Unit: Number, Fields: fields, Output: out, Aux: aux, Example: demo}
	}
	add(OriginalApply, "原版 · 附着与衰减", "附着量（25 为 1 U）", "衰减时长（帧）", common)
	match := maps.Clone(common)
	for _, k := range []string{"pyro", "hydro", "dendro", "electro", "cryo", "burning", "fuel", "frozen", "quicken", "poise", "actorLevel"} {
		match[k] = Number
	}
	for _, k := range []string{"reacted", "converted", "blunt", "rock", "ready", "bountiful"} {
		match[k] = Boolean
	}
	match["em"] = Amount
	match["levelBase"] = Amount
	add(OriginalMatch, "原版 · 匹配与倍率", "消耗系数", "效果系数", match)
	add(OriginalConsume, "原版 · 匹配与消耗", "消耗系数", "", match)
	add(OriginalProduct, "原版 · 状态与产物", "主参数", "", map[string]Unit{})
	values["stacks"] = 3
	add(OriginalField, "星超导 · 逐层效果", "直接星超导倍率", "冰、雷伤害加成", map[string]Unit{"stacks": Number})
	add(OriginalVortex, "星扩散 · 逐层效果", "引爆倍率", "引爆半径（米）", map[string]Unit{"stacks": Number})
}

// formulaBuilder emits the exact same nodes that can be drawn in the UI.
// The start of each named group is a return socket, not an imperative call.
type formulaBuilder struct {
	d     Definition
	g     *Group
	count int
}

func builder(id, name, path string) *formulaBuilder {
	b := &formulaBuilder{}
	b.d = Definition{Identity: Identity{"formula." + id, name}, Format: Format, Version: ABI, Revision: 1,
		Requires:   []Dependency{{"operators", OperatorSet, ABI}, {"context", ElementContext, ABI}},
		Steps:      []Step{{ID: path, Context: ElementContext, Capability: "pure", Output: "result", Crit: "permit"}},
		Attributes: []Attribute{}, Ports: []Port{}}
	return b
}
func (b *formulaBuilder) group(id, label string, u Unit) {
	if id == "secondary" {
		b.d.Steps[0].Aux = id
	}
	b.d.Groups = append(b.d.Groups, Group{Identity: Identity{id, label}, Result: u, OutputName: label, Capability: "pure"})
	b.g = &b.d.Groups[len(b.d.Groups)-1]
}
func (b *formulaBuilder) node(n Node, x, y int) string {
	b.count++
	if n.ID == "" {
		n.ID = fmt.Sprintf("n%d", b.count)
	}
	n.X = 40 + float64(x)*251
	n.Y = 55 + float64(y)*148
	b.g.Nodes = append(b.g.Nodes, n)
	b.g.Output = n.ID
	return n.ID
}
func (b *formulaBuilder) input(id, label string, x, y int) string {
	return b.node(Node{Identity: Identity{"", label}, Op: "input", Ref: id}, x, y)
}
func (b *formulaBuilder) num(id, label string, v float64, x, y int) string {
	b.d.Attributes = append(b.d.Attributes, Attribute{Identity: Identity{id, label}, Unit: Number, Value: v})
	return b.node(Node{Identity: Identity{"read." + id, label}, Op: "attr", Ref: id}, x, y)
}
func (b *formulaBuilder) op(op, label string, x, y int, args ...string) string {
	return b.node(Node{Identity: Identity{"", label}, Op: op, Args: args}, x, y)
}
func (b *formulaBuilder) constant(label string, u Unit, v float64, x, y int) string {
	return b.node(Node{Identity: Identity{"", label}, Op: "const", Value: v, Unit: u}, x, y)
}
func stockApplication(id, name string) Definition {
	b := builder(id, name+"元素附着", OriginalApply)
	b.group("result", "附着量（25 为 1 U）", Number)
	b.op("mul", "有效附着", 1, 0, b.input("incomingRaw", "原始来量", 0, 0), b.num("tax", "附着比例", .8, 0, 1))
	b.group("secondary", "衰减时长（帧）", Number)
	length := b.op("mul", "来量折算帧", 1, 0, b.input("incomingRaw", "原始来量", 0, 0), b.num("slope", "每点持续帧", 6, 0, 1))
	b.op("add", "总时长", 2, 0, length, b.num("base", "基础持续帧", 420, 1, 1))
	b.group("permit", "允许附着", Boolean)
	b.op("ge", "来量有效", 1, 0, b.input("incomingRaw", "原始来量", 0, 0), b.input("epsilon", "最小有效量", 0, 1))
	return b.d
}

// Each term is evaluated against the state *at that node of the matrix*.
// Flags select the converted reaction without changing the trigger order.
func stockMatch(id, name string, terms string, drain, power float64) Definition {
	path := OriginalMatch
	if power < 0 {
		path = OriginalConsume
	}
	b := builder(id, name, path)
	b.group("result", "消耗系数", Number)
	b.num("drain", "消耗系数", drain, 0, 0)
	if power >= 0 {
		b.group("secondary", "效果系数", Number)
		b.num("power", "效果系数", power, 0, 0)
	}
	b.group("permit", "许可条件", Boolean)
	var require []string
	y := 0
	for _, term := range strings.Fields(terms) {
		flip := strings.HasPrefix(term, "!")
		term = strings.TrimPrefix(term, "!")
		var part []string
		for _, field := range strings.Split(term, "|") {
			gt := strings.HasPrefix(field, ">")
			field = strings.TrimPrefix(field, ">")
			labels := map[string]string{"incomingRaw": "原始来量", "existingRaw": "已有附着", "frozen": "冻结量", "burning": "燃烧量", "fuel": "燃烧燃料", "quicken": "原激化量", "converted": "已转化反应", "blunt": "钝击", "rock": "岩攻击", "ready": "冷却结束", "bountiful": "丰穰之核", "hydro": "水附着", "cryo": "冰附着"}
			v := b.input(field, labels[field], 0, y)
			y++
			if field != "converted" && field != "blunt" && field != "rock" && field != "bountiful" && field != "ready" {
				cmp := "ge"
				if gt {
					cmp = "gt"
				}
				v = b.op(cmp, "检查"+labels[field], 1, y-1, v, b.input("epsilon", "最小有效量", 0, y))
				y++
			}
			part = append(part, v)
		}
		v := part[0]
		for i, h := range part[1:] {
			v = b.op("or", "任一满足", 2+i, y-2, h, v)
		}
		if flip {
			v = b.op("not", "取反", 3, y-1, v)
		}
		require = append(require, v)
	}
	for i := 1; i < len(require); i++ {
		require[0] = b.op("and", "同时满足", 4+i, 0, require[0], require[i])
	}
	b.g.Output = require[0]
	b.arrange()
	return b.d
}

// Arrange a predicate from its leaves, regardless of how many terms it has.
func (b *formulaBuilder) arrange() {
	nodes := make(map[string]*Node)
	for i := range b.g.Nodes {
		n := &b.g.Nodes[i]
		nodes[n.ID] = n
	}
	level := 0.
	var walk func(string)
	walk = func(id string) {
		n := nodes[id]
		if len(n.Args) == 0 {
			n.X = 40
			n.Y = 40 + level*128
			level++
			return
		}
		n.X = 0
		n.Y = 0
		for _, k := range n.Args {
			walk(k)
			a := nodes[k]
			n.X = max(n.X, a.X+245)
			n.Y += a.Y
		}
		n.Y /= float64(len(n.Args))
	}
	walk(b.g.Output)
}
