// The original library is optional. Its data, formulas, ordered operations
// and compiled units all belong to the frozen plan, never to a global edit.
package rules

import (
	"fmt"
	"slices"
	"sort"
	"strings"
)

type OriginalElement struct {
	Identity
	Code    int         `json:"code"`
	Color   string      `json:"color"`
	Policy  string      `json:"policy"`
	Formula *Definition `json:"formula,omitempty"`
}
type OriginalReaction struct {
	Identity
	Trigger    string     `json:"trigger"`
	Aura       string     `json:"aura"`
	Reaction   string     `json:"reaction"`
	Priority   int        `json:"priority"`
	Disabled   bool       `json:"disabled,omitempty"`
	Operations []string   `json:"operations"`
	Formula    Definition `json:"formula"`
}
type OriginalProductDef struct {
	Identity
	Formula Definition `json:"formula"`
}
type OriginalBook struct {
	Version   int                  `json:"version"`
	Elements  []OriginalElement    `json:"elements"`
	Reactions []OriginalReaction   `json:"reactions"`
	Products  []OriginalProductDef `json:"products"`
}
type OriginalAttachment struct {
	OriginalElement
	Program *Program
}
type OriginalRule struct {
	OriginalReaction
	Program *Program
}
type OriginalPrograms struct {
	attachments map[string]OriginalAttachment
	routes      map[string][]*OriginalRule
	rules       map[string]*OriginalRule
	params      map[string]map[string]float64
	stacks      map[string][][2]float64
}

func (s *ElementSession) Original() *OriginalPrograms {
	if s == nil || s.Mode != "local" {
		return nil
	}
	return s.original
}
func (o *OriginalPrograms) Routes(trigger string) []*OriginalRule   { return o.routes[trigger] }
func (o *OriginalPrograms) Rule(id string) *OriginalRule            { return o.rules[id] }
func (o *OriginalPrograms) Attachment(id string) OriginalAttachment { return o.attachments[id] }

// Param and Frames read values evaluated once when the immutable package was
// compiled. Unbound and read-only simulations never consume a custom value.
func (s *ElementSession) Param(product, field string, reference float64) float64 {
	if o := s.Original(); o != nil {
		if v, ok := o.params[product][field]; ok {
			return v
		}
	}
	return reference
}
func (s *ElementSession) Frames(product, field string, reference int) int {
	if o := s.Original(); o != nil {
		if v, ok := o.params[product][field]; ok {
			return int(v)
		}
	}
	return reference
}

func (s *ElementSession) Count(product, field string, reference int) int {
	return int(s.Param(product, field, float64(reference)))
}

func (s *ElementSession) Weight(i int, reference float64) float64 {
	if i < 0 || i >= 4 {
		return reference
	}
	return s.Param("contributors", [...]string{"rank1", "rank2", "rank3", "rank4"}[i], reference)
}

func OriginalSet() ElementSet {
	d := ElementSet{Identity: Identity{"original.v1", "原版 · 元素与反应"}, Format: ElementFormat, Version: ABI, Revision: 1, Budget: 4096,
		Elements: []ElementDef{}, Reactions: []ReactionDef{}, Routes: []ElementRoute{}, Flow: Flow(false)}
	for _, p := range []string{NativeAmplify, NativeCatalyze, NativeTransform, NativeDirect, NativeSpecial} {
		d.Native = append(d.Native, FormulaTemplate(p))
	}
	b := &OriginalBook{Version: 1}
	d.Original = b
	for i, id := range []string{"pyro", "hydro", "dendro", "electro", "cryo", "anemo", "geo", "physical"} {
		name := []string{"火", "水", "草", "雷", "冰", "风", "岩", "物理"}[i]
		color := []string{"#FF936C", "#60B5FF", "#B4D971", "#BC9AFF", "#81E8F7", "#5CE3BF", "#F9CC71", "#E6E9EE"}[i]
		e := OriginalElement{Identity: Identity{id, name}, Code: i + 1, Color: color, Policy: "none"}
		if i < 5 {
			e.Policy = "overlap"
			if i == 0 {
				e.Policy = "refresh"
			}
			graph := stockApplication(id, name)
			e.Formula = &graph
		}
		b.Elements = append(b.Elements, e)
	}
	b.Reactions = stockMatrix()
	b.Products = append(productTemplates(), stackGraphs()...)
	return d
}

// A matrix row owns an ordered list of engine primitives. Their protocol is
// checked at load time. Display names have no effect on dispatch.
func stockMatrix() []OriginalReaction {
	var out []OriginalReaction
	order := map[string]int{}
	row := func(trigger, aura, reaction, name, terms string, drain, scale float64, steps string) {
		id := reaction + "." + trigger + "." + aura
		order[trigger]++
		x := OriginalReaction{Identity: Identity{id, name}, Trigger: trigger, Aura: aura, Reaction: reaction, Priority: 1000 - order[trigger]*10,
			Operations: strings.Fields(steps), Formula: stockMatch(id, name, terms, drain, scale)}
		out = append(out, x)
	}
	normal := func(trigger, aura, reaction, name, terms string, drain, scale float64, steps string) {
		row(trigger, aura, reaction, name, "incomingRaw "+terms, drain, scale, steps)
	}
	add := func(t, a, key, name string, scale float64) {
		normal(t, a, key, name, "existingRaw", 0, scale, "reduce spend notify addBase")
	}
	overload := func(trigger, aura, terms string) {
		flow := "reduce spend mark notify overload"
		if aura == "pyro" {
			flow = "reduce checkBurning spend mark notify overload"
		}
		normal(trigger, aura, "overload", "超载", terms, 1, 2.75, flow)
	}
	charged := func(trigger, aura string) {
		for i, key := range []string{"electrocharged", "lunarcharged"} {
			normal(trigger, aura, key, []string{"感电", "月感电"}[i], "!>frozen existingRaw "+[]string{"!converted", "converted"}[i], 0, []float64{2, -1}[i],
				"reduce spend refill mark notify "+[]string{"charged", "cloud"}[i])
		}
	}
	conduct := func(t, a string) {
		for i, key := range []string{"superconduct", "stellar-conduct"} {
			terms, steps := "!frozen existingRaw", "reduce spend mark"
			if a == "frozen" {
				terms = "existingRaw"
				steps = "reduceIce reduceRest closeIncoming mark"
			}
			normal(t, a, key, []string{"超导", "星超导"}[i], terms+" "+[]string{"!converted", "converted"}[i], 1, []float64{1.5, -1}[i], steps+" notify "+[]string{"conduct", "polestar"}[i])
		}
	}
	quicken := func(t, a string) {
		normal(t, a, "quicken", "原激化", "existingRaw", 1, -1, "reduce spend mark notify quicken checkWater")
	}
	bloom := func(t, a string) {
		terms, steps, rate := "existingRaw", "reduce spend mark", 2.
		if t == "hydro" {
			terms = ">existingRaw|>quicken|>fuel"
			steps = "reduce reduceQuicken spend mark"
			rate = .5
		}
		if t == "quicken" {
			steps = "reduce spendQuicken"
		}
		for i, key := range []string{"bloom", "lunarbloom"} {
			normal(t, a, key, []string{"绽放", "月绽放"}[i], terms+" "+[]string{"!converted", "converted"}[i], rate, -1, steps+[]string{"", " dew"}[i]+" core notify")
		}
	}
	add("electro", "quicken", "aggravate", "超激化", 1.15)
	overload("electro", "pyro", "existingRaw|burning")
	charged("electro", "hydro")
	conduct("electro", "frozen")
	conduct("electro", "cryo")
	quicken("electro", "dendro")
	overload("pyro", "electro", "existingRaw")
	normal("pyro", "hydro", "vaporize", "蒸发", "existingRaw !>frozen", .5, 1.5, "reduce spend mark amplify notify")
	normal("pyro", "cryo", "melt", "融化", "existingRaw|frozen", 2, 2, "reduce reduceFrozen spend mark amplify notify")
	normal("pyro", "dendro", "burning", "燃烧", "existingRaw|quicken", 0, .25, "reduce spend burn")
	conduct("cryo", "electro")
	// The reference consumes the target but retains the incoming Cryo in
	// these two lanes. Keep this visible and cover it in the direction tests.
	normal("cryo", "pyro", "melt", "融化", "existingRaw|burning", .5, 1.5, "reduce checkBurning mark amplify notify")
	normal("cryo", "hydro", "freeze", "冻结", "existingRaw", 1, 2, "freeze mark notify")
	normal("hydro", "pyro", "vaporize", "蒸发", "existingRaw|burning", 2, 2, "reduce checkBurning spend mark amplify notify")
	normal("hydro", "cryo", "freeze", "冻结", ">existingRaw", 1, 2, "freeze spend mark notify")
	bloom("hydro", "dendro")
	charged("hydro", "electro")
	for i, a := range []string{"electro", "pyro", "hydro", "cryo", "frozen"} {
		key, gate, flow := "swirl-"+a, "existingRaw", "reduce spreadGauge spend mark"
		if a == "frozen" {
			key = "swirl-cryo"
		}
		if a == "pyro" {
			flow += " checkBurning"
		}
		if i >= 3 {
			gate += " !converted"
			normal("anemo", a, "stellar-swirl", "星扩散", "existingRaw converted", .5, -1, "mark notify vortex reduce spend")
		}
		flow += " notify swirl"
		if i == 0 {
			flow += " checkWaterSwirl checkEC"
		}
		if a == "frozen" {
			flow += " checkFreeze"
		}
		normal("anemo", a, key, "扩散", gate, .5, .6, flow)
	}
	for _, a := range []string{"electro", "hydro", "cryo", "pyro", "frozen"} {
		key, gate, flow := "crystallize-"+a, ">existingRaw", "shard reduce spend mark notify"
		if a == "frozen" {
			key = "crystallize-cryo"
			flow += " checkFreeze"
		}
		if a == "electro" {
			flow += " checkECIfWater"
		}
		if a == "pyro" {
			gate += "|>burning"
			flow += " checkBurning"
		}
		if a == "hydro" {
			gate += " !converted"
			normal("geo", "hydro", "lunarcrystallize", "月结晶", ">existingRaw converted", .5, -1, "moondrift reduce spend mark")
		}
		normal("geo", a, key, "结晶", gate+" ready", .5, -1, flow)
	}
	add("dendro", "quicken", "spread", "蔓激化", 1.25)
	quicken("dendro", "electro")
	normal("dendro", "pyro", "burning", "燃烧", "existingRaw|burning", 0, .25, "reduce spend burn")
	bloom("dendro", "hydro")
	bloom("quicken", "hydro")
	row("impact", "frozen", "poise", "削韧破冰", "existingRaw blunt", .15, -1, "poise checkFreeze")
	row("impact", "frozen", "shatter", "碎冰", "existingRaw blunt|rock", 200, 3, "breakIce checkFreeze notify shatter")
	row("electro.core", "core", "hyperbloom", "超绽放", "incomingRaw !bountiful", 0, 3, "hyperbloom")
	row("pyro.core", "core", "burgeon", "烈绽放", "incomingRaw !bountiful", 0, 3, "burgeon")
	return out
}

// A frozen stock recipe must still refer to the same event signature. Editing
// conditions, priorities, names and values cannot redirect a write to an
// unrelated native slot or insert an unbounded loop.
func compileOriginal(b *OriginalBook, compile func(string, string, Definition) (*Program, error)) (*OriginalPrograms, error) {
	if b == nil {
		return nil, nil
	}
	ref := OriginalSet().Original
	if b.Version != 1 || len(b.Elements) != len(ref.Elements) || len(b.Reactions) != len(ref.Reactions) || len(b.Products) != len(ref.Products) {
		return nil, fmt.Errorf("原版规则缺少元素、反应入口或产物，或版本不兼容")
	}
	o := &OriginalPrograms{attachments: map[string]OriginalAttachment{}, routes: map[string][]*OriginalRule{}, rules: map[string]*OriginalRule{}, params: map[string]map[string]float64{}, stacks: map[string][][2]float64{}}
	nameOK := func(name string) bool { return strings.TrimSpace(name) != "" && len([]rune(name)) <= 96 }
	for _, e := range b.Elements {
		code := nativeElements[e.ID]
		if code < 1 || code > 8 || e.Code != code || !nameOK(e.Name) || !elementColor.MatchString(e.Color) || o.attachments[e.ID].ID != "" {
			return nil, fmt.Errorf("原版元素 %s 的编号、数码、显示色或名称无效", e.ID)
		}
		a := OriginalAttachment{OriginalElement: e}
		if code <= 5 {
			if e.Formula == nil || e.Policy != "refresh" && e.Policy != "overlap" {
				return nil, fmt.Errorf("%s 缺少附着图或覆盖方式无效", e.ID)
			}
			p, err := compile("original."+e.ID, OriginalApply, *e.Formula)
			if err != nil {
				return nil, err
			}
			a.Program = p
		} else if e.Formula != nil || e.Policy != "none" {
			return nil, fmt.Errorf("%s 不支持普通残留附着", e.ID)
		}
		o.attachments[e.ID] = a
	}
	expected := map[string]OriginalReaction{}
	for _, r := range ref.Reactions {
		expected[r.ID] = r
	}
	for _, r := range b.Reactions {
		x, ok := expected[r.ID]
		if !ok || o.rules[r.ID] != nil || r.Trigger != x.Trigger || r.Aura != x.Aura || r.Reaction != x.Reaction || !nameOK(r.Name) || !slices.Equal(x.Operations, r.Operations) {
			return nil, fmt.Errorf("原版反应 %s 的触发入口、步骤或依赖无效", r.ID)
		}
		if r.Priority < -9999 || r.Priority > 9999 {
			return nil, fmt.Errorf("原版反应 %s 优先级越界", r.ID)
		}
		for _, old := range o.routes[r.Trigger] {
			if old.Priority == r.Priority {
				return nil, fmt.Errorf("原版反应 %s 和 %s 的优先级冲突", r.ID, old.ID)
			}
		}
		p, err := compile("original."+r.ID, x.Formula.Steps[0].ID, r.Formula)
		if err != nil {
			return nil, err
		}
		item := &OriginalRule{r, p}
		o.rules[r.ID] = item
		o.routes[r.Trigger] = append(o.routes[r.Trigger], item)
	}
	for _, list := range o.routes {
		sort.Slice(list, func(i, j int) bool { return list[i].Priority > list[j].Priority })
	}
	for _, t := range b.Products {
		if !nameOK(t.Name) || o.params[t.ID] != nil || o.stacks[t.ID] != nil {
			return nil, fmt.Errorf("产物或状态 %s 重复或名称无效", t.ID)
		}
		path, top := OriginalProduct, 0
		switch t.ID {
		case "polestarLevels":
			path, top = OriginalField, 12
		case "vortexLevels":
			path, top = OriginalVortex, 6
		}
		p, err := compile("original.product."+t.ID, path, t.Formula)
		if err != nil {
			return nil, err
		}
		if top != 0 {
			levels, err := compileStack(p, top)
			if err != nil {
				return nil, err
			}
			o.stacks[t.ID] = levels
			continue
		}
		v, err := compileProduct(p, t.ID)
		if err != nil {
			return nil, err
		}
		o.params[t.ID] = v
	}
	return o, nil
}
