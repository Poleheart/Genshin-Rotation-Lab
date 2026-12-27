// Package rules compiles pure numerical graphs. It has no combat, task, event
// or random-number dependency. All mutable state lives in a single Session.
package rules

import (
	"crypto/sha256"
	"encoding/json"
	"fmt"
	"math"
	"regexp"
	"strings"
)

const Format = "genshin-rotation/rules"
const ABI = 1
const Direct = "direct.damage"
const OperatorSet = "pure.v1"

type Unit string

const (
	Number  Unit = "number"
	Amount  Unit = "amount"
	Percent Unit = "percent"
	Factor  Unit = "factor"
	Boolean Unit = "boolean"
)

func (u Unit) valid() bool {
	return u == Number || u == Amount || u == Percent || u == Factor || u == Boolean
}
func (u Unit) accepts(x float64) bool { return finite(x) && (u != Boolean || x == 0 || x == 1) }
func finite(x float64) bool           { return !math.IsNaN(x) && !math.IsInf(x, 0) }

var idPattern = regexp.MustCompile("^[A-Za-z_][A-Za-z0-9_.-]{0,95}$")

type Identity struct {
	ID   string `json:"id"`
	Name string `json:"name"`
}
type Dependency struct {
	Type    string `json:"type"`
	ID      string `json:"id"`
	Version int    `json:"version"`
}
type Attribute struct {
	Identity
	Unit  Unit     `json:"unit"`
	Value float64  `json:"value"`
	Min   *float64 `json:"min,omitempty"`
	Max   *float64 `json:"max,omitempty"`
}

// A port's unit is its contribution unit. The three independent-zone
// reducers convert percentages to one factor. They are recomputed, never
// undone by division. "priority" selects a single value, including zero.
type Port struct {
	Identity
	Step     string  `json:"step,omitempty"`
	Side     string  `json:"side,omitempty"`
	Stat     string  `json:"stat,omitempty"`
	Needs    string  `json:"needs,omitempty"`
	Unit     Unit    `json:"unit"`
	Combine  string  `json:"combine"`
	Required bool    `json:"required,omitempty"`
	Default  float64 `json:"default,omitempty"`
	Public   bool    `json:"public,omitempty"`
}

func (p Port) Output() Unit {
	switch p.Combine {
	case "sumFactor", "product", "maxFactor":
		return Factor
	}
	return p.Unit
}
func (p Port) check() error {
	if err := p.CheckContext(); err != nil {
		return err
	}
	if !p.Unit.valid() || !p.Unit.accepts(p.Default) {
		return fmt.Errorf("端口 %s 的单位或初值无效", p.ID)
	}
	switch p.Combine {
	case "priority":
	case "sum", "highest", "lowest":
		if p.Unit == Boolean {
			return fmt.Errorf("端口 %s 不能聚合布尔量", p.ID)
		}
	case "any", "all":
		if p.Unit != Boolean {
			return fmt.Errorf("端口 %s 需要布尔量", p.ID)
		}
	case "sumFactor", "maxFactor", "product":
		if p.Unit != Percent || p.Default != 0 {
			return fmt.Errorf("乘区 %s 的输入应是比例，空贡献时因子为 1", p.ID)
		}
	default:
		return fmt.Errorf("端口 %s 的聚合方式 %q 无效", p.ID, p.Combine)
	}
	return nil
}

type Node struct {
	Identity
	Op        string             `json:"op"`
	Unit      Unit               `json:"unit,omitempty"`
	Ref       string             `json:"ref,omitempty"`
	Args      []string           `json:"args,omitempty"`
	Value     float64            `json:"value,omitempty"`
	Probe     string             `json:"probe,omitempty"`
	X         float64            `json:"x"`
	Y         float64            `json:"y"`
	Width     float64            `json:"width,omitempty"`
	Collapsed bool               `json:"collapsed,omitempty"`
	Muted     bool               `json:"muted,omitempty"`
	MuteUnit  Unit               `json:"muteUnit,omitempty"`
	Bind      map[string]string  `json:"bind,omitempty"`
	Defaults  map[string]float64 `json:"defaults,omitempty"`
}
type Panel struct {
	X         float64 `json:"x"`
	Y         float64 `json:"y"`
	Width     float64 `json:"width,omitempty"`
	Collapsed bool    `json:"collapsed,omitempty"`
}
type GroupResult struct {
	Identity
	Unit   Unit   `json:"unit"`
	Source string `json:"source"`
}
type Group struct {
	Identity
	Capability   string        `json:"capability"`
	Result       Unit          `json:"result"`
	Output       string        `json:"output"`
	Nodes        []Node        `json:"nodes"`
	OutputName   string        `json:"outputName,omitempty"`
	PrimaryIndex int           `json:"primaryIndex,omitempty"`
	Results      []GroupResult `json:"results,omitempty"`
	InputPanel   *Panel        `json:"inputPanel,omitempty"`
	OutputPanel  *Panel        `json:"outputPanel,omitempty"`
}
type Step struct {
	ID         string `json:"id"`
	Context    string `json:"context"`
	Capability string `json:"capability"`
	Output     string `json:"output"`
	Crit       string `json:"crit"`
	Aux        string `json:"aux,omitempty"`
}
type Definition struct {
	Identity
	Format     string       `json:"format"`
	Version    int          `json:"version"`
	Revision   int          `json:"revision"`
	Requires   []Dependency `json:"requires"`
	Steps      []Step       `json:"steps"`
	Attributes []Attribute  `json:"attributes"`
	Ports      []Port       `json:"ports"`
	Groups     []Group      `json:"groups"`
}

type Code struct {
	ID     string  `json:"node"`
	Group  string  `json:"group"`
	Op     string  `json:"op"`
	Unit   Unit    `json:"unit"`
	Ref    string  `json:"ref,omitempty"`
	Args   []int   `json:"args,omitempty"`
	Value  float64 `json:"value,omitempty"`
	Probe  string  `json:"probe,omitempty"`
	Origin string  `json:"origin,omitempty"`
}
type Package struct {
	Source Definition `json:"source"`
	Hash   string     `json:"hash"`
	Code   []Code     `json:"code"`
}
type Program struct {
	Package
	ports             map[string]Port
	attrs             map[string]Attribute
	result, crit, aux int
	inputs            map[string]Unit
	exports           map[string]int
}

func (p *Program) Port(id string) (Port, bool) { a, ok := p.ports[id]; return a, ok }

var fields = map[string]Unit{
	"scaling": Amount, "talent": Factor, "baseBonus": Percent, "flat": Amount,
	"elementBonus": Percent, "universalBonus": Percent, "dmgBonus": Percent,
	"actorLevel": Number, "targetLevel": Number, "defAdj": Percent, "ignoreDef": Percent,
	"resistance": Percent, "critRate": Percent, "critDamage": Percent, "weakPoint": Boolean,
	"roll": Percent, "nativeCrit": Boolean, "group": Factor, "elevation": Percent,
	"atk": Amount, "hp": Amount, "em": Amount, "def": Amount,
	"frame": Number, "target": Number, "actor": Number, "hit": Number, "sourceFrame": Number,
	"tag": Number, "element": Number,
}
var probes = map[string]Unit{
	"talent": Factor, "scaled": Amount, "flat": Amount, "base": Amount, "bonus": Percent, "boosted": Amount, "defense": Factor,
	"resist": Factor, "preCrit": Amount, "crit": Boolean, "postCrit": Amount, "native": Amount, "final": Amount,
}
var dependencies = map[string]int{
	"operators/" + OperatorSet: ABI, "context/direct.v1": ABI, "element/native": ABI,
	"resource/native": ABI, "object/native": ABI,
}

func Verify(pkg Package) (*Program, error) {
	p, err := Compile(pkg.Source)
	if err != nil {
		return nil, err
	}
	if pkg.Hash != p.Hash {
		return nil, fmt.Errorf("规则集 %s 的摘要不匹配，请重新发布快照", pkg.Source.ID)
	}
	a, _ := json.Marshal(pkg.Code)
	b, _ := json.Marshal(p.Code)
	if string(a) != string(b) {
		return nil, fmt.Errorf("规则集 %s 的指令或节点来源与源图不匹配", pkg.Source.ID)
	}
	return p, nil
}
func Compile(d Definition) (*Program, error) {
	return compileGraph(d, nil)
}

// Element and reaction formulas use the same nodes, type checking, inliner
// and lazy evaluator. The caller supplies the allowed context, never the graph.
func compileGraph(d Definition, spec *FormulaSpec) (*Program, error) {
	if d.Format != Format || d.Version != ABI || d.Revision < 1 || !idPattern.MatchString(d.ID) || strings.TrimSpace(d.Name) == "" {
		return nil, fmt.Errorf("规则集编号、名称、格式或版本不兼容")
	}
	entry, context, output, inputs := Direct, "direct.v1", Amount, fields
	if spec != nil {
		entry, context, output, inputs = spec.ID, ElementContext, spec.Unit, spec.Fields
		if len(d.Ports) != 0 {
			return nil, fmt.Errorf("%s 不接受直伤修正端口", entry)
		}
	}
	if len(d.Steps) != 1 {
		return nil, fmt.Errorf("步骤 %s 必须且只能绑定一个实现，当前有 %d 个", entry, len(d.Steps))
	}
	step := d.Steps[0]
	if step.ID != entry || step.Context != context || step.Capability != "pure" || (step.Aux != "") != (spec != nil && spec.Aux != "") {
		return nil, fmt.Errorf("步骤 %s 上下文或辅助输出无效，仅接受只读公式，禁止操作或事件组", step.ID)
	}
	if len(d.Groups) < 1 || len(d.Groups) > 64 || len(d.Ports) > 128 || len(d.Attributes) > 128 || len(d.Requires) > 32 {
		return nil, fmt.Errorf("规则集规模超出限制")
	}
	got := map[string]bool{}
	for _, r := range d.Requires {
		k := r.Type + "/" + r.ID
		expected := dependencies[k]
		if k == "context/"+context {
			expected = ABI
		}
		if got[k] || expected != r.Version || r.Version < 1 || r.Type == "context" && r.ID != context {
			return nil, fmt.Errorf("缺失、不兼容或重复的规则依赖 %s v%d", k, r.Version)
		}
		got[k] = true
	}
	if !got["context/"+context] || !got["operators/"+OperatorSet] {
		return nil, fmt.Errorf("规则集需要 context/%s 和 operators/%s", context, OperatorSet)
	}
	p := &Program{inputs: inputs, aux: -1, ports: map[string]Port{}, attrs: map[string]Attribute{}}
	p.Source = d
	used := map[string]bool{}
	reserve := func(o Identity) error {
		if !idPattern.MatchString(o.ID) || used[o.ID] || strings.TrimSpace(o.Name) == "" {
			return fmt.Errorf("编号重复、非法或缺少名称 %q", o.ID)
		}
		used[o.ID] = true
		return nil
	}
	for _, x := range d.Attributes {
		if err := reserve(x.Identity); err != nil {
			return nil, err
		}
		if !x.Unit.valid() || !x.Unit.accepts(x.Value) || x.Min != nil && (!finite(*x.Min) || x.Value < *x.Min) || x.Max != nil && (!finite(*x.Max) || x.Value > *x.Max) {
			return nil, fmt.Errorf("属性 %s 的单位、默认值或上下限无效", x.ID)
		}
		p.attrs[x.ID] = x
	}
	for _, x := range d.Ports {
		if err := reserve(x.Identity); err != nil {
			return nil, err
		}
		if err := x.check(); err != nil {
			return nil, err
		}
		p.ports[x.ID] = x
	}
	c := compiler{program: p, nodes: map[string]Node{}, group: map[string]string{}, groups: map[string]Group{}, index: map[string]int{}, probes: map[string]string{}}
	for _, g := range d.Groups {
		if err := reserve(g.Identity); err != nil {
			return nil, err
		}
		if g.Capability != "pure" || !g.Result.valid() {
			return nil, fmt.Errorf("节点组 %s 权限或输出无效，只读公式不能调用事件组或写入操作", g.ID)
		}
		if g.PrimaryIndex < 0 || g.PrimaryIndex > len(g.Results) || len(g.Results) > 63 || !validPanel(g.InputPanel) || !validPanel(g.OutputPanel) {
			return nil, fmt.Errorf("组 %s 接口超出限制或位置无效", g.ID)
		}
		for _, out := range g.Results {
			if err := reserve(out.Identity); err != nil {
				return nil, fmt.Errorf("组 %s · %w", g.ID, err)
			}
			if !out.Unit.valid() {
				return nil, fmt.Errorf("组 %s 额外输出 %s 单位无效", g.ID, out.ID)
			}
		}
		c.groups[g.ID] = g
		params := 0
		for _, n := range g.Nodes {
			if spec != nil && n.Probe != "" {
				return nil, fmt.Errorf("节点 %s 不可使用普通直伤采样口", n.ID)
			}
			if n.Op == "param" {
				params++
				if params > 64 {
					return nil, fmt.Errorf("组 %s 超过 64 个输入", g.ID)
				}
			}
			if err := reserve(n.Identity); err != nil {
				return nil, fmt.Errorf("组 %s · %w", g.ID, err)
			}
			if !validWidth(n.Width) || len(n.Bind) > 64 || len(n.Defaults) > 64 || len(c.nodes) >= 768 || len(n.Args) > 4 || !finite(n.X) || !finite(n.Y) || math.Abs(n.X) > 1e6 || math.Abs(n.Y) > 1e6 {
				return nil, fmt.Errorf("节点 %s 超出图规模或画布范围", n.ID)
			}
			c.nodes[n.ID] = n
			c.group[n.ID] = g.ID
		}
	}
	if err := c.checkCalls(d.Groups); err != nil {
		return nil, err
	}
	for _, g := range d.Groups {
		if c.group[nodeID(g.Output)] != g.ID {
			return nil, fmt.Errorf("组 %s 输出 %s 缺失", g.ID, g.Output)
		}
		// Validate every node (also disconnected islands), evaluate only
		// reachable nodes at runtime, including lazy select arms.
		for _, n := range g.Nodes {
			if _, err := c.visit(n.ID, 0); err != nil {
				return nil, err
			}
		}
		for _, out := range append([]GroupResult{{Unit: g.Result, Source: g.Output}}, g.Results...) {
			if c.group[nodeID(out.Source)] != g.ID {
				return nil, fmt.Errorf("组 %s 输出 %s 缺失或跨组", g.ID, out.ID)
			}
			k, err := c.visit(out.Source, 0)
			if err != nil {
				return nil, err
			}
			if p.Code[k].Unit != out.Unit {
				return nil, fmt.Errorf("组 %s 输出 %s 类型与声明 %s 不一致", g.ID, out.Source, out.Unit)
			}
		}

	}
	find := func(id string, u Unit) (int, error) {
		g, ok := c.groups[id]
		if !ok || g.Result != u {
			return -1, fmt.Errorf("入口 %s 需要返回 %s 的组 %s", entry, u, id)
		}
		return c.index[g.Output], nil
	}
	var err error
	if p.result, err = find(step.Output, output); err != nil {
		return nil, err
	}
	if step.ID == OriginalProduct {
		p.exports = map[string]int{}
		for _, out := range c.groups[step.Output].Results {
			if out.Unit != Number {
				return nil, fmt.Errorf("产物输出 %s 必须是数值", out.ID)
			}
			p.exports[out.ID] = c.index[out.Source]
		}
	}
	if p.crit, err = find(step.Crit, Boolean); err != nil {
		return nil, err
	}
	if step.Aux != "" {
		if p.aux, err = find(step.Aux, Number); err != nil {
			return nil, err
		}
	}
	encoded, err := json.Marshal(p.Package)
	if err != nil {
		return nil, err
	}
	p.Hash = fmt.Sprintf("%x", sha256.Sum256(encoded))
	return p, nil
}
