package rules

import (
	"crypto/sha256"
	"encoding/json"
	"fmt"
	"regexp"
	"sort"
	"strings"
)

const ElementFormat = "genshin-rotation/element-set"

type ElementDef struct {
	Identity
	Revision   int        `json:"revision"`
	Code       int        `json:"code"`
	Color      string     `json:"color"`
	Resistance float64    `json:"resistance"`
	Cooldown   int        `json:"cooldown"`
	Formula    Definition `json:"formula"`
}

type ReactionDef struct {
	Identity
	Revision int        `json:"revision"`
	Trigger  string     `json:"trigger"`
	Aura     string     `json:"aura"`
	Reverse  bool       `json:"reverse"`
	Priority int        `json:"priority"`
	Path     string     `json:"path"`
	Damage   string     `json:"damage,omitempty"`
	Delay    int        `json:"delay,omitempty"`
	Formula  Definition `json:"formula"`
}

// An attack must match all specified fields. Slot 0 means any member, a
// negative tag means any regular attack. Gauge 0 keeps original durability.
type ElementRoute struct {
	Slot    int     `json:"slot"`
	From    string  `json:"from"`
	Tag     int     `json:"tag"`
	Ability string  `json:"ability,omitempty"`
	To      string  `json:"to"`
	Gauge   float64 `json:"gauge"`
}
type Stage struct {
	ID    string   `json:"id"`
	After []string `json:"after"`
}
type ElementSet struct {
	Identity
	Format    string         `json:"format"`
	Version   int            `json:"version"`
	Revision  int            `json:"revision"`
	Budget    int            `json:"budget"`
	Elements  []ElementDef   `json:"elements"`
	Reactions []ReactionDef  `json:"reactions"`
	Native    []Definition   `json:"native"`
	Routes    []ElementRoute `json:"routes"`
	Flow      []Stage        `json:"flow"`
	Original  *OriginalBook  `json:"original,omitempty"`
}
type ElementPackage struct {
	Source ElementSet        `json:"source"`
	Hash   string            `json:"hash"`
	Code   map[string][]Code `json:"code"`
	Order  []string          `json:"order"`
}
type ElementBinding struct {
	Mode    string         `json:"mode"`
	Trace   bool           `json:"trace"`
	Package ElementPackage `json:"package"`
}
type ElementRule struct {
	ElementDef
	Program *Program
}
type ReactionRule struct {
	ReactionDef
	Reversed bool
	Program  *Program
}
type ElementSetup struct {
	ElementPackage
	Mode        string
	Trace       bool
	MatrixFirst bool
	elements    map[string]*ElementRule
	matrix      map[string][]ReactionRule
	native      map[string]*Program
	original    *OriginalPrograms
}

func (s *ElementSetup) Element(id string) *ElementRule      { return s.elements[id] }
func (s *ElementSetup) Candidates(id string) []ReactionRule { return s.matrix[id] }
func (s *ElementSetup) NativeStep(id string) *Program       { return s.native[id] }
func (s *ElementSetup) ElementCode(id string) int {
	if e := s.Element(id); e != nil {
		return e.Code
	}
	return nativeElements[id]
}
func (s *ElementSetup) Route(slot int, from string, tag int, ability string) *ElementRoute {
	if s.Mode != "local" || slot < 1 || slot > 4 || tag < 0 || tag > 15 {
		return nil
	}
	for i := range s.Source.Routes {
		r := &s.Source.Routes[i]
		if r.From == from && (r.Slot == 0 || r.Slot == slot) && (r.Tag < 0 || r.Tag == tag) && (r.Ability == "" || r.Ability == ability) {
			return r
		}
	}
	return nil
}

var nativeElements = map[string]int{"none": 0, "pyro": 1, "hydro": 2, "dendro": 3, "electro": 4, "cryo": 5, "anemo": 6, "geo": 7, "physical": 8, "frozen": 9, "quicken": 10}
var elementColor = regexp.MustCompile("^#[0-9a-fA-F]{6}$")
var elementID = regexp.MustCompile("^[a-z][a-z0-9_.-]{0,63}$")
var reservedReaction = regexp.MustCompile("^(native|vaporize|melt|overload|overloaded|burning|aggravate|spread|bloom|hyperbloom|burgeon|crystallize|swirl|freeze|superconduct|electrocharged|shatter|lunarcharged|lunarbloom|lunarcrystallize|stellarswirl|stellarconduct|stellar-conduct|stellar-swirl|freeze-extend|swirl-(pyro|cryo|hydro|electro)|crystallize-(pyro|cryo|hydro|electro)|constructor|prototype|__proto__)$")

func PackElements(d ElementSet) (*ElementSetup, error) {
	if d.Format != ElementFormat || d.Version != ABI || len(d.Elements) > 64 || len(d.Reactions) > 128 || len(d.Routes) > 128 || len(d.Native) > 5 || d.Budget < 1 || d.Budget > 20000 {
		return nil, fmt.Errorf("元素规则集格式、版本、对象数量或每帧任务预算无效")
	}
	s := &ElementSetup{Mode: "local", elements: map[string]*ElementRule{}, matrix: map[string][]ReactionRule{}, native: map[string]*Program{}}
	s.Source = d
	s.Code = map[string][]Code{}
	used, codes := map[string]bool{}, map[int]bool{}
	check := func(identity Identity, revision int) error {
		id := identity.ID
		_, builtIn := nativeElements[strings.ToLower(id)]
		if !idPattern.MatchString(id) || used[id] || builtIn || reservedReaction.MatchString(strings.ToLower(id)) || strings.HasPrefix(strings.ToLower(id), "native.") || (id != d.ID && strings.HasPrefix(strings.ToLower(id), "original.")) || strings.TrimSpace(identity.Name) == "" || len([]rune(identity.Name)) > 96 || revision < 1 {
			return fmt.Errorf("对象编号 %q 重复、已保留，或名称与修订无效", id)
		}
		used[id] = true
		return nil
	}
	if err := check(d.Identity, d.Revision); err != nil {
		return nil, err
	}
	order, first, err := compileFlow(d.Flow)
	if err != nil {
		return nil, err
	}
	s.Order = order
	s.MatrixFirst = first
	size := 0
	compile := func(owner, path string, formula Definition) (*Program, error) {
		if len(formula.Steps) != 1 || formula.Steps[0].ID != path {
			return nil, fmt.Errorf("%s 只能挂载 %s 公式组", owner, path)
		}
		p, err := CompileFormula(formula)
		if err != nil {
			return nil, fmt.Errorf("%s · %w", owner, err)
		}
		size += len(p.Code)
		if size > 32768 {
			return nil, fmt.Errorf("规则集展开后的总指令超过 32768")
		}
		s.Code[owner] = p.Code
		return p, nil
	}
	for _, e := range d.Elements {
		if err := check(e.Identity, e.Revision); err != nil {
			return nil, err
		}
		if !elementID.MatchString(e.ID) || e.Code < 100 || e.Code > 9999 || codes[e.Code] || !elementColor.MatchString(e.Color) || !finite(e.Resistance) || e.Resistance < -10 || e.Resistance > 10 || e.Cooldown < 0 || e.Cooldown > 1000000 {
			return nil, fmt.Errorf("元素 %s 请检查小写编号、唯一数码（100 至 9999）、颜色、抗性和冷却帧", e.ID)
		}
		codes[e.Code] = true
		p, err := compile(e.ID, ApplyElement, e.Formula)
		if err != nil {
			return nil, err
		}
		s.elements[e.ID] = &ElementRule{e, p}
	}
	valid := func(id string, aura bool) bool {
		if s.Element(id) != nil {
			return true
		}
		k := nativeElements[id]
		return k >= 1 && (k <= 5 || !aura && k <= 7)
	}
	insert := func(r ReactionRule) error {
		if !valid(r.Trigger, false) || !valid(r.Aura, true) || r.Trigger == r.Aura {
			return fmt.Errorf("反应 %s 的触发元素 %s 或已有附着 %s 缺失、不支持或相同", r.ID, r.Trigger, r.Aura)
		}
		for _, x := range s.matrix[r.Trigger] {
			if x.Priority == r.Priority {
				return fmt.Errorf("反应 %s 与 %s 同由 %s 触发且优先级同为 %d", x.ID, r.ID, r.Trigger, r.Priority)
			}
		}
		s.matrix[r.Trigger] = append(s.matrix[r.Trigger], r)
		return nil
	}
	for _, r := range d.Reactions {
		if err := check(r.Identity, r.Revision); err != nil {
			return nil, err
		}
		if r.Priority < -9999 || r.Priority > 9999 {
			return nil, fmt.Errorf("反应 %s 的优先级超出限制", r.ID)
		}
		switch r.Path {
		case Amplify, AddBase:
			if r.Damage != "" || r.Delay != 0 {
				return nil, fmt.Errorf("%s 修正原击，不接受独立伤害或延迟", r.ID)
			}
		case Strike, Product:
			if !valid(r.Damage, false) && r.Damage != "physical" || r.Path == Strike && r.Delay != 0 || r.Path == Product && (r.Delay <= 0 || r.Delay > 1000000) {
				return nil, fmt.Errorf("%s 伤害元素无效，独立伤害应为 0 帧，延时产物应在 1 至 100 万帧内", r.ID)
			}
		default:
			return nil, fmt.Errorf("未知的反应路径 %s", r.Path)
		}
		p, err := compile(r.ID, r.Path, r.Formula)
		if err != nil {
			return nil, err
		}
		if err := insert(ReactionRule{r, false, p}); err != nil {
			return nil, err
		}
		if r.Reverse {
			r.Trigger, r.Aura = r.Aura, r.Trigger
			if err := insert(ReactionRule{r, true, p}); err != nil {
				return nil, err
			}
		}
	}
	for _, rows := range s.matrix {
		sort.Slice(rows, func(i, j int) bool { return rows[i].Priority > rows[j].Priority })
	}
	for i, x := range d.Routes {
		if x.Tag < -1 || x.Tag > 15 || x.Slot < 0 || x.Slot > 4 || x.Ability != strings.TrimSpace(x.Ability) || len(x.Ability) > 256 || nativeElements[x.From] < 1 || nativeElements[x.From] > 8 || s.Element(x.To) == nil || !finite(x.Gauge) || x.Gauge < 0 || x.Gauge > 1000 || x.From == "physical" && x.Gauge == 0 {
			return nil, fmt.Errorf("第 %d 条攻击映射无效，请检查队员、来源、标签、附着量与目标元素。物理来源必须指定正附着量", i+1)
		}
		for j, y := range d.Routes[:i] {
			if x.From == y.From && (x.Ability == "" || y.Ability == "" || x.Ability == y.Ability) && (x.Tag < 0 || y.Tag < 0 || x.Tag == y.Tag) && (x.Slot == 0 || y.Slot == 0 || x.Slot == y.Slot) {
				return nil, fmt.Errorf("第 %d 与 %d 条攻击映射重复接管同一命中", j+1, i+1)
			}
		}
	}
	for _, f := range d.Native {
		if len(f.Steps) != 1 || !strings.HasPrefix(f.Steps[0].ID, "native.") {
			return nil, fmt.Errorf("原生公式 %s 的入口无效", f.ID)
		}
		k := f.Steps[0].ID
		if s.native[k] != nil {
			return nil, fmt.Errorf("原生步骤 %s 重复接管", k)
		}
		p, err := compile(k, k, f)
		if err != nil {
			return nil, err
		}
		s.native[k] = p
	}
	if s.original, err = compileOriginal(d.Original, compile); err != nil {
		return nil, err
	}
	buf, err := json.Marshal(s.ElementPackage)
	if err != nil {
		return nil, err
	}
	if len(buf) > 6<<20 {
		return nil, fmt.Errorf("元素规则集快照超过 6 MiB")
	}
	s.Hash = fmt.Sprintf("%x", sha256.Sum256(buf))
	return s, nil
}

// Rebuild executable instructions from source, even after validating the digest.
func ResolveElements(b *ElementBinding) (*ElementSetup, error) {
	if b == nil || b.Mode == "native" {
		return nil, nil
	}
	if b.Mode != "local" && b.Mode != "compare" {
		return nil, fmt.Errorf("未开放的元素规则模式 %q", b.Mode)
	}
	s, err := PackElements(b.Package.Source)
	if err != nil {
		return nil, err
	}
	if s.Hash != b.Package.Hash {
		return nil, fmt.Errorf("元素规则集 %s 摘要不匹配，请重新发布", s.Source.Name)
	}
	a, _ := json.Marshal(b.Package)
	c, _ := json.Marshal(s.ElementPackage)
	if string(a) != string(c) {
		return nil, fmt.Errorf("元素规则指令、来源或流程顺序不匹配")
	}
	s.Mode, s.Trace = b.Mode, b.Trace
	return s, nil
}
