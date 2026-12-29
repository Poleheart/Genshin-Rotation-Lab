// Package blueprint runs data-driven equipment effects inside the battle
// engine. Stage 02 of the visual programming plan compiles a blueprint to this
// IR so that weapons and artifact sets can be authored without recompiling Go.
package blueprint

import (
	"bytes"
	"encoding/json"
	"fmt"
	"os"
	"reflect"
	"sort"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/rules"
	"github.com/genshinsim/gcsim/pkg/enemy"
)

const (
	Format  = "genshin-rotation/blueprint-ir"
	Version = 1

	KindWeapon    = "weapon"
	KindSet       = "set"
	KindModifier  = "modifier"
	KindCharacter = "character"
)

// Document is the file handed to gcsim by -blueprint. A run is a single
// process, so one load per run is also what keeps event hooks from doubling.
type Document struct {
	Behavior       *enemy.BehaviorOptions `json:"behavior,omitempty"`
	Enemy          *enemy.PhaseProgram    `json:"enemy,omitempty"`
	RuleBinding    *rules.Binding         `json:"rules,omitempty"`
	setup          *rules.Setup
	ElementBinding *rules.ElementBinding `json:"elementRules,omitempty"`
	elementSetup   *rules.ElementSetup
	Avatars        []Avatar `json:"avatars,omitempty"`
	Format         string   `json:"format"`
	Version        int      `json:"version"`
	Items          []Item   `json:"items"`
}

type Item struct {
	Pieces  int    `json:"pieces,omitempty"`  // actual number worn for each independently registered set
	Who     string `json:"who"`               // character key
	Kind    string `json:"kind"`              // weapon | set | character
	Ability string `json:"ability,omitempty"` // charge
	Spec    Spec   `json:"spec"`
}

type Spec struct {
	WatchViews bool       `json:"watchViews,omitempty"`
	Reads      []Readout  `json:"reads,omitempty"`
	Variables  []Variable `json:"variables,omitempty"`
	Addr       origin     `json:"-"`
	Mount      string
	Slot       string
	Exports    []Export
	ID         string         `json:"id"`
	Name       string         `json:"name"`
	Weapon     *Weapon        `json:"weapon,omitempty"`
	Stacks     []Stack        `json:"stacks,omitempty"`
	Mods       []Mod          `json:"mods,omitempty"`
	Rules      []Rule         `json:"rules,omitempty"`
	Character  *CharacterSpec `json:"character,omitempty"`
	Ability    string         `json:"-"`
}

// Weapon overrides the base stats of the shared blueprint weapon entry. A zero
// BaseAtk keeps the template's stats.
type Weapon struct {
	Curve        string  `json:"curve,omitempty"` // reuse base stats only, never the original passive
	BaseAtk      float64 `json:"baseAtk,omitempty"`
	Substat      string  `json:"substat,omitempty"`
	SubstatValue float64 `json:"substatValue,omitempty"`
}

type Stack struct {
	Node        string     `json:"node,omitempty"`
	Inputs      nodeInputs `json:"inputs,omitempty"`
	Policy      int        `json:"policy,omitempty"` // 0 ignore, 1 rotate oldest, 2 refresh all
	ID          string     `json:"id"`
	Max         int        `json:"max"`
	Duration    int        `json:"duration,omitempty"` // frames, 0 = no expiry
	Hitlag      bool       `json:"hitlag,omitempty"`   // per layer, including its trigger interval
	Rotate      bool       `json:"rotate,omitempty"`   // replace the oldest slot
	ICD         int        `json:"icd,omitempty"`      // frames between adds
	Name        string     `json:"name,omitempty"`
	ActiveWhile string     `json:"activeWhile,omitempty"` // share the lifetime of a timed modifier
	OnAdd       []Action   `json:"onAdd,omitempty"`
}

// Mod is a stat, reaction-bonus or attack modifier. Duration 0 means it lasts
// until removed; When can gate both application and amount.
type Mod struct {
	Signature *ModifierSignature `json:"signature,omitempty"`
	Addr      origin             `json:"-"`
	Provide   *OfferSpec         `json:"provide,omitempty"`
	Kind      string             `json:"kind"` // stat | react | attack
	Key       string             `json:"key"`
	Stat      string             `json:"stat,omitempty"`
	Tags      []string           `json:"tags,omitempty"`
	Value     Expr               `json:"value"`
	Duration  int                `json:"duration,omitempty"`
	Hitlag    bool               `json:"hitlag,omitempty"`
	Extra     bool               `json:"extra,omitempty"`
	When      []Condition        `json:"when,omitempty"`
	SetCount  int                `json:"setCount,omitempty"` // only apply when pieces >=
}

type Rule struct {
	Addr      origin `json:"-"`
	Listen    *Listener
	Reactions *[]string   `json:"reactions,omitempty"`
	Event     string      `json:"event"`
	Who       string      `json:"who,omitempty"` // self | active | any, default self
	When      []Condition `json:"when,omitempty"`
	Do        []Action    `json:"do"`
}

type Condition struct {
	Node            string      `json:"node,omitempty"`
	Inputs          nodeInputs  `json:"inputs,omitempty"`
	StackAtLeast    *StackCheck `json:"stackAtLeast,omitempty"`
	StackBelow      *StackCheck `json:"stackBelow,omitempty"`
	StatusActive    string      `json:"statusActive,omitempty"`
	GameStatus      string      `json:"gameStatusActive,omitempty"`
	IsActive        *bool       `json:"isActive,omitempty"`
	TagIn           []string    `json:"attackTagIn,omitempty"`
	SetCountAtLeast *int        `json:"setCountAtLeast,omitempty"`
}

type StackCheck struct {
	ID    string `json:"id"`
	Value int    `json:"value"`
}

type Action struct {
	Bind      *BindPlan    `json:"bind,omitempty"`
	Alter     *ChangeMod   `json:"alter,omitempty"`
	Behavior  []CharAction `json:"behavior,omitempty"`
	Node      string       `json:"node,omitempty"`
	Inputs    nodeInputs   `json:"inputs,omitempty"`
	Addr      origin       `json:"-"`
	Operation *Operation
	Targets   *Objects
	Spawn     *ClosureDef `json:"spawn,omitempty"`
	Change    *BuffChange `json:"change,omitempty"`
	Test      *Expr       `json:"test,omitempty"`
	Else      []Action    `json:"else,omitempty"`
	Guard     *Condition  `json:"guard,omitempty"`
	Ref       string      `json:"ref,omitempty"`
	Type      string      `json:"type"` // addStack | resetStacks | buff | status | schedule | log
	Stack     string      `json:"stack,omitempty"`
	Buff      *Mod        `json:"buff,omitempty"`
	Status    string      `json:"status,omitempty"`
	Duration  int         `json:"duration,omitempty"`
	Delay     int         `json:"delay,omitempty"`
	Do        []Action    `json:"do,omitempty"`
	Message   string      `json:"message,omitempty"`
}

// Expr is a small numeric expression evaluated when a modifier asks for its
// amount, so stacks added after a buff was applied still change the value.
type Expr struct {
	ReadMod     *ModRef `json:"readMod,omitempty"`
	ResultIndex *Expr   `json:"resultIndex,omitempty"`
	ObjectKind  string  `json:"objectKind,omitempty"`
	Addr        origin  `json:"-"`
	Source      *Source
	Key         string    `json:"key,omitempty"`
	Query       string    `json:"query,omitempty"`
	Curve       []float64 `json:"curve,omitempty"`
	Sample      *Expr     `json:"sample,omitempty"`
	Local       string    `json:"local,omitempty"`
	Lookup      *BuffRead `json:"lookup,omitempty"`
	Pending     string    `json:"pending,omitempty"`
	Frame       bool      `json:"frame,omitempty"`
	Pieces      bool      `json:"pieces,omitempty"`
	Mounted     string    `json:"mounted,omitempty"`
	Op          string    `json:"op,omitempty"`
	Args        []Expr    `json:"args,omitempty"`
	Const       *float64  `json:"const,omitempty"`
	Refine      *bool     `json:"refine,omitempty"`
	RefinePlus  *float64  `json:"refinePlus,omitempty"`
	Stack       string    `json:"stack,omitempty"`
	Add         []Expr    `json:"add,omitempty"`
	Mul         []Expr    `json:"mul,omitempty"`
	Min         []Expr    `json:"min,omitempty"`
	Max         []Expr    `json:"max,omitempty"`
	// Character ability additions: a cons check, and a talent multiplier table
	// indexed by the effective action level, or an explicit one-based Sample.
	IfConsAtLeast *int      `json:"ifConsAtLeast,omitempty"`
	Then          *Expr     `json:"then,omitempty"`
	Else          *Expr     `json:"else,omitempty"`
	Talent        []float64 `json:"talent,omitempty"`
	IfActive      *Expr     `json:"ifActive,omitempty"`
	IfOffField    *Expr     `json:"ifOffField,omitempty"`
}

// CharacterSpec describes a replaced ability. State values are integer
// fixed-point (10x) so frame decisions never depend on float rounding.
type CharacterSpec struct {
	WatchViews         bool                `json:"watchViews,omitempty"`
	Hooks              []Rule              `json:"hooks,omitempty"`
	Stacks             []Stack             `json:"stacks,omitempty"`
	Exports            []Export            `json:"exports,omitempty"`
	Realm              *RealmSpec          `json:"realm,omitempty"`
	Addr               origin              `json:"-"`
	Motion             *MotionSpec         `json:"motion,omitempty"`
	Reads              []Readout           `json:"reads,omitempty"`
	StateVersion       int                 `json:"stateVersion,omitempty"`
	Leave              *Expr               `json:"leave,omitempty"`
	Enter              *Expr               `json:"enter,omitempty"`
	FirstTick          int                 `json:"firstTick,omitempty"`
	OverdriveFirstTick int                 `json:"overdriveFirstTick,omitempty"`
	Windup             int                 `json:"windup,omitempty"`
	BeamRate           int                 `json:"beamRate,omitempty"`
	MaxBeams           int                 `json:"maxBeams,omitempty"`
	MaxBeamsC1         int                 `json:"maxBeamsC1,omitempty"`
	Variables          []Variable          `json:"variables,omitempty"`
	Rules              []CharRule          `json:"rules,omitempty"`
	Timeline           []TimelineEventSpec `json:"timeline,omitempty"`
}

type TimelineEventSpec struct {
	Addr     origin       `json:"-"`
	Owner    bool         `json:"owner,omitempty"`
	World    bool         `json:"world,omitempty"`
	Clip     *StateClip   `json:"clip,omitempty"`
	Window   string       `json:"window,omitempty"`
	ID       string       `json:"id,omitempty"`
	Track    string       `json:"track,omitempty"`
	Group    string       `json:"group,omitempty"`
	Count    int          `json:"count,omitempty"`
	Until    []VarCond    `json:"until,omitempty"`
	Frame    int          `json:"frame,omitempty"`
	Duration int          `json:"duration,omitempty"`
	Interval int          `json:"interval,omitempty"`
	Sequence []int        `json:"sequence,omitempty"`
	Phase    string       `json:"phase,omitempty"` // trigger | enter | exit | period | cancel
	Name     string       `json:"name,omitempty"`
	Actions  []CharAction `json:"actions,omitempty"`
}

type Variable struct {
	Team    bool   `json:"team,omitempty"`
	Real    bool   `json:"real,omitempty"`
	Hidden  bool   `json:"hidden,omitempty"`
	Addr    origin `json:"-"`
	Shared  bool   `json:"shared,omitempty"`
	PerCast bool   `json:"perCast,omitempty"`
	ID      string `json:"id"`
	Initial int    `json:"initial,omitempty"`
	Max     int    `json:"max,omitempty"`
}

type CharRule struct {
	Addr      origin `json:"-"`
	Listen    *Listener
	Key       string       `json:"key,omitempty"`
	Event     string       `json:"event,omitempty"`
	Intervals []int        `json:"intervals,omitempty"`
	Overdrive bool         `json:"overdrive,omitempty"`
	Global    bool         `json:"global,omitempty"`
	Every     int          `json:"every,omitempty"`
	After     int          `json:"after,omitempty"`
	While     []VarCond    `json:"while,omitempty"`
	Do        []CharAction `json:"do"`
}

type VarCond struct {
	Predicate  *Expr  `json:"predicate,omitempty"`
	Var        string `json:"var,omitempty"`
	AtLeast    *int   `json:"atLeast,omitempty"`
	Below      *int   `json:"below,omitempty"`
	Eq         *int   `json:"eq,omitempty"`
	AtLeastVar string `json:"atLeastVar,omitempty"`
	BelowVar   string `json:"belowVar,omitempty"`
}

type CharAction struct {
	Regions   []HitArea     `json:"regions,omitempty"`
	Swap      *SwapSpec     `json:"swap,omitempty"`
	Effect    *Action       `json:"effect,omitempty"`
	Inputs    nodeInputs    `json:"inputs,omitempty"`
	Grant     *FieldGrant   `json:"grant,omitempty"`
	Position  *PositionSpec `json:"position,omitempty"`
	Targets   *Objects      `json:"targets,omitempty"`
	Spawn     *SpawnSpec    `json:"spawn,omitempty"`
	Addr      origin        `json:"-"`
	Operation *Operation
	Launch    *LaunchSpec  `json:"launch,omitempty"`
	Command   *Command     `json:"command,omitempty"`
	Key       string       `json:"key,omitempty"`
	Second    string       `json:"second,omitempty"`
	Test      []VarCond    `json:"test,omitempty"`
	Then      []CharAction `json:"then,omitempty"`
	Else      []CharAction `json:"else,omitempty"`
	Node      string       `json:"node,omitempty"`
	Type      string       `json:"type"` // add | set | hit | exit | log | state
	Var       string       `json:"var,omitempty"`
	Amount    Expr         `json:"amount,omitempty"`
	Value     int          `json:"value,omitempty"`
	Delay     int          `json:"delay,omitempty"`
	When      []VarCond    `json:"when,omitempty"`
	Submit    *Submission  `json:"submit,omitempty"`
	Hit       *HitSpec     `json:"hit,omitempty"`
	State     int          `json:"state,omitempty"`
	Op        string       `json:"op,omitempty"`
}

type HitSpec struct {
	IgnoreDefense  float64    `json:"ignoreDefense,omitempty"`
	Flat           float64    `json:"flat,omitempty"`
	Bonus          float64    `json:"bonus,omitempty"`
	IgnoreInfusion bool       `json:"ignoreInfusion,omitempty"`
	WeakPoint      bool       `json:"weakPoint,omitempty"`
	Nightsoul      bool       `json:"nightsoul,omitempty"`
	PlungeImpact   bool       `json:"plungeImpact,omitempty"`
	Arkhe          string     `json:"arkhe,omitempty"`
	Scaling        string     `json:"scaling,omitempty"`
	Deployable     bool       `json:"deployable,omitempty"`
	Split          bool       `json:"split,omitempty"`
	StrikeKind     string     `json:"strikeKind,omitempty"`
	Node           string     `json:"node,omitempty"`
	Inputs         nodeInputs `json:"inputs,omitempty"`
	Label          string     `json:"label,omitempty"`
	Delay          int        `json:"delay,omitempty"`
	Mult           Expr       `json:"mult"`
	Element        string     `json:"element,omitempty"`
	Tag            string     `json:"tag,omitempty"`
	Beam           bool       `json:"beam,omitempty"`
	BoxW           float64    `json:"boxW,omitempty"`
	BoxL           float64    `json:"boxL,omitempty"`
	OffsetY        float64    `json:"offsetY,omitempty"`
	Poise          float64    `json:"poise,omitempty"`
}

var (
	eventNames = []string{"externalDrain", "equip", "piecesChanged", "unequip", "hit", "damage", "skill", "burst", "attack", "reaction", "bloom", "hyperbloom", "burgeon", "lunarbloom", "heal"}
	tagNames   = []string{"normal", "charge", "skill", "burst", "bloom", "hyperbloom", "burgeon", "lunarbloom", "lunarbploom", "stellarconduct", "electrocharged", "lunarcharged", "directlunarcharged", "lunarcrystallize", "directlunarcrystallize", "overload", "burning", "superconduct", "reactionstellarswirl", "bountiful", "hold"}
)

func Parse(data []byte) (*Document, error) {
	data = bytes.TrimPrefix(data, []byte("\xef\xbb\xbf"))
	var doc Document
	dec := json.NewDecoder(strings.NewReader(string(data)))
	dec.DisallowUnknownFields()
	if err := dec.Decode(&doc); err != nil {
		return nil, fmt.Errorf("blueprint: invalid json: %w", err)
	}
	if doc.Format != Format {
		return nil, fmt.Errorf("blueprint: unexpected format %q", doc.Format)
	}
	if doc.Version != Version {
		return nil, fmt.Errorf("blueprint: version %d is not supported (want %d)", doc.Version, Version)
	}
	if err := enemy.ValidatePhase(doc.Enemy); err != nil {
		return nil, err
	}
	if err := enemy.ValidateBehavior(doc.Behavior, doc.Enemy); err != nil {
		return nil, err
	}
	setup, err := rules.Resolve(doc.RuleBinding)
	if err != nil {
		return nil, fmt.Errorf("战斗规则 · %w", err)
	}
	doc.setup = setup
	doc.elementSetup, err = rules.ResolveElements(doc.ElementBinding)
	if err != nil {
		return nil, fmt.Errorf("元素与反应 · %w", err)
	}
	if err := validateAvatars(doc.Avatars); err != nil {
		return nil, err
	}
	seen := map[string]bool{}
	for i := range doc.Items {
		item := &doc.Items[i]
		if item.Kind != KindWeapon && item.Kind != KindSet && item.Kind != KindModifier && item.Kind != KindCharacter {
			return nil, fmt.Errorf("blueprint: item %d has unknown kind %q", i, item.Kind)
		}
		if item.Who == "" {
			return nil, fmt.Errorf("blueprint: item %d is missing who", i)
		}
		if item.Kind == KindCharacter {
			if item.Ability != "charge" {
				return nil, fmt.Errorf("blueprint: item %d has unknown ability %q", i, item.Ability)
			}
			if item.Spec.Character == nil {
				return nil, fmt.Errorf("blueprint: item %d is missing character spec", i)
			}
		}
		key := item.Who + "/" + item.Kind
		if item.Kind == KindModifier {
			if item.Pieces < 0 || item.Pieces > 5 || item.Spec.Weapon != nil || item.Spec.Character != nil {
				return nil, fmt.Errorf("invalid modifier for %s", item.Who)
			}
			key += "/" + item.Spec.ID
		} else if item.Pieces != 0 {
			if item.Kind != KindSet || item.Pieces < 1 || item.Pieces > 5 {
				return nil, fmt.Errorf("invalid set count for %s", item.Who)
			}
			key += "/" + item.Spec.ID
		}
		if seen[key] {
			return nil, fmt.Errorf("blueprint: duplicate %s for %s", item.Kind, item.Who)
		}
		seen[key] = true
		if err := validateSpec(&item.Spec); err != nil {
			return nil, fmt.Errorf("blueprint %q: %w", item.Spec.Name, err)
		}
	}
	if err := doc.checkOffers(); err != nil {
		return nil, err
	}
	if err := validateSignals(&doc); err != nil {
		return nil, err
	}
	return &doc, nil
}

func checkStacks(groups []Stack, stacks map[string]bool) error {
	for _, st := range groups {
		if st.ID == "" {
			return fmt.Errorf("stack group without id")
		}
		if st.Policy < 0 || st.Policy > 2 || st.Duration < 0 || st.ICD < 0 {
			return fmt.Errorf("invalid stack policy or time for %q", st.ID)
		}
		if st.Max < 1 || st.Max > 64 {
			return fmt.Errorf("stack group %q: max %d out of range", st.ID, st.Max)
		}
		if stacks[st.ID] {
			return fmt.Errorf("duplicate stack group %q", st.ID)
		}
		stacks[st.ID] = true
	}

	return validateStackCalls(groups)
}

func checkHooks(rules []Rule, stacks map[string]bool) error {
	for i, r := range rules {
		if r.Reactions != nil {
			for _, key := range *r.Reactions {
				valid := false
				for _, known := range reactionKeys {
					if known == key {
						valid = true
						break
					}
				}
				if !valid || r.Event != "reaction" {
					return fmt.Errorf("unsupported reaction filter %q", key)
				}
			}
		}
		if r.Listen != nil {
			if r.Event != "listen" {
				return fmt.Errorf("事件入口重复")
			}
			if err := r.Listen.check(); err != nil {
				return err
			}
		} else if !contains(eventNames, r.Event) {
			return fmt.Errorf("rule %d: unsupported event %q", i, r.Event)
		}
		switch r.Who {
		case "", "self", "active", "any", "sourceActive", "sourceBack", "background":
		default:
			return fmt.Errorf("rule %d: unsupported who %q", i, r.Who)
		}
		for _, c := range r.When {
			if err := validateCondition(c, stacks); err != nil {
				return fmt.Errorf("rule %d: %w", i, err)
			}
		}
		if err := validateActions(r.Do, stacks, 0); err != nil {
			return fmt.Errorf("rule %d: %w", i, err)
		}
	}
	return nil
}

func validateSpec(s *Spec) error {
	if s.ID == "" {
		return fmt.Errorf("missing id")
	}
	stacks := map[string]bool{}
	if err := checkStacks(s.Stacks, stacks); err != nil {
		return err
	}
	for _, r := range s.Reads {
		if err := r.checkRoute(); err != nil {
			return err
		}
		if err := validateExpr(r.Value, 0); err != nil {
			return fmt.Errorf("逐帧观察 %s: %w", r.Name, err)
		}
	}
	vars := map[string]bool{}
	for _, v := range s.Variables {
		if v.ID == "" || vars[v.ID] || v.Shared || v.PerCast || v.Max < 1 || v.Max > 100000000 || v.Initial < 0 || v.Initial > v.Max {
			return fmt.Errorf("挂载变量 %q 需要独立初值与上限", v.ID)
		}
		vars[v.ID] = true
	}
	for i, m := range s.Mods {
		if err := validateMod("mod", i, m); err != nil {
			return err
		}
	}
	if err := checkHooks(s.Rules, stacks); err != nil {
		return err
	}
	for i, m := range s.Mods {
		for _, c := range m.When {
			if err := validateCondition(c, stacks); err != nil {
				return fmt.Errorf("mod %d: %w", i, err)
			}
		}
	}
	for _, st := range s.Stacks {
		if err := validateActions(st.OnAdd, stacks, 0); err != nil {
			return fmt.Errorf("stack %q: %w", st.ID, err)
		}
	}
	effects := &Spec{Stacks: s.Stacks, Rules: s.Rules, Mods: s.Mods, Reads: s.Reads}
	if err := validateClosureGraph(effects); err != nil {
		return err
	}
	if err := checkBehavior(effects, vars, stacks, true); err != nil {
		return err
	}
	if s.Weapon != nil && s.Weapon.Substat != "" && !validStat(s.Weapon.Substat) {
		return fmt.Errorf("weapon: unknown substat %q", s.Weapon.Substat)
	}
	if s.Character != nil {
		if s.Character.Realm != nil {
			return fmt.Errorf("独占境界仅能绑定到自建角色的元素爆发")
		}
		if err := validateCharacter(s.Character); err != nil {
			return err
		}
	}
	return nil
}

func validateCharacter(c *CharacterSpec) error {
	if (c.Enter == nil) != (c.Leave == nil) {
		return fmt.Errorf("character: incomplete mode conditions")
	}
	if c.FirstTick < 0 || c.OverdriveFirstTick < 0 || c.Windup < 0 || c.BeamRate < 0 || c.MaxBeams < 0 || c.MaxBeamsC1 < 0 {
		return fmt.Errorf("character: negative timing or beam count")
	}
	vars := map[string]bool{"decode": true, "fagio": true, "shots": true, "maxBeams": true, "casting": true}
	for _, v := range c.Variables {
		if v.Team {
			return fmt.Errorf("角色变量 %q 不能访问挂载变量的共享空间", v.ID)
		}
		if v.Hidden && !v.Shared {
			return fmt.Errorf("只有跨技能共享变量可隐藏逐帧原值 %q", v.ID)
		}
		if v.PerCast && v.Shared {
			return fmt.Errorf("变量 %q 不可同时共享和每次施放重置", v.ID)
		}
		if (v.Real || v.PerCast) && vars[v.ID] {
			return fmt.Errorf("实数或每次施放变量 %q 不能重复或使用保留编号", v.ID)
		}
		if v.Real && (v.Max <= 0 || v.Max > 100000000 || v.Initial < -v.Max || v.Initial > v.Max) {
			return fmt.Errorf("实数变量 %q 需要 1 至一亿的上限，初值绝对值不得超过上限", v.ID)
		}
		if v.ID == "" {
			return fmt.Errorf("character: variable without id")
		}
		vars[v.ID] = true

	}
	stacks := map[string]bool{}
	if err := checkStacks(c.Stacks, stacks); err != nil {
		return err
	}
	for _, st := range c.Stacks {
		if err := validateActions(st.OnAdd, stacks, 0); err != nil {
			return err
		}
	}
	if err := checkHooks(c.Hooks, stacks); err != nil {
		return err
	}
	for _, r := range c.Hooks {
		if r.Listen != nil || contains([]string{"equip", "unequip", "piecesChanged"}, r.Event) {
			return fmt.Errorf("挂载事件 %s 需要装备上下文", r.Event)
		}
	}
	if err := checkBehavior(c, vars, stacks, false); err != nil {
		return err
	}
	if err := validateClosureGraph(c); err != nil {
		return err
	}
	if err := validateRealm(c, vars); err != nil {
		return err
	}
	for i := range c.Rules {
		r := &c.Rules[i]
		switch r.Event {
		case "listen":
			if r.Listen == nil {
				return fmt.Errorf("缺失监听定义")
			}
			if err := r.Listen.check(); err != nil {
				return err
			}
		case "change":
			if !vars[r.Key] {
				return fmt.Errorf("unknown resource %q", r.Key)
			}
		case "", "end", "cancel", "poiseBreak", "swap", "begin", "init", "damage", "hit", "preSkill", "preBurst", "preCharge", "preAttack", "arrive", "heal", "signal":
		default:
			return fmt.Errorf("invalid ability event %q", r.Event)
		}
		for _, d := range r.Intervals {
			if d < 1 {
				return fmt.Errorf("character rule %d: invalid interval", i)
			}
		}
		if r.Every < 0 || r.After < 0 {
			return fmt.Errorf("character rule %d: negative timing", i)
		}
		for _, cond := range r.While {
			if cond.Var != "" && !vars[cond.Var] {
				return fmt.Errorf("character rule %d: unknown variable %q", i, cond.Var)
			}
		}
		for _, a := range r.Do {
			if err := validateCharAction(a, vars, fmt.Sprintf("character rule %d", i)); err != nil {
				return err
			}
		}
	}
	for i := range c.Timeline {
		e := &c.Timeline[i]
		if e.Owner && e.World {
			return fmt.Errorf("定点事件 %s 不能同时使用角色时钟和战斗时钟", e.ID)
		}
		if (e.Owner || e.World) && (e.Clip != nil || e.Phase != "trigger" || e.Frame > 36000 || len(e.Actions) == 0) {
			return fmt.Errorf("角色或战斗帧事件 %s 仅支持定点回调", e.ID)
		}
		if e.Clip != nil {
			if err := validateClip(*e, vars); err != nil {
				return fmt.Errorf("动作区块 %s: %w", e.ID, err)
			}
		}
		if e.Window != "" && (e.Duration < 1 || (e.Window != "cancel" && e.Window != "resist" && e.Window != "vulnerable") || len(e.Actions) > 0 || e.Phase != "") {
			return fmt.Errorf("timeline event %d: invalid window", i)
		}
		if e.Count < 0 || e.Frame < 0 || e.Duration < 0 || e.Interval < 0 {
			return fmt.Errorf("timeline event %d: negative frame, duration or interval", i)
		}
		for _, cond := range e.Until {
			if !vars[cond.Var] {
				return fmt.Errorf("timeline event %d: unknown stop variable %q", i, cond.Var)
			}
		}
		for _, d := range e.Sequence {
			if d < 1 {
				return fmt.Errorf("timeline event %d: invalid interval sequence", i)
			}
		}
		switch e.Phase {
		case "", "trigger", "enter", "exit", "period", "cancel":
		default:
			return fmt.Errorf("timeline event %d: unknown phase %q", i, e.Phase)
		}
		for _, a := range e.Actions {
			if err := validateCharAction(a, vars, fmt.Sprintf("timeline event %d", i)); err != nil {
				return err
			}
		}
	}
	if err := validateMission(c); err != nil {
		return err
	}
	return validateStateLinks(c)
}

func validateCharAction(a CharAction, vars map[string]bool, where string) error {
	if a.Delay < 0 {
		return fmt.Errorf("%s: negative action delay", where)
	}
	for _, cond := range append(append([]VarCond{}, a.Test...), a.When...) {
		if (cond.Predicate == nil && !vars[cond.Var]) || (cond.AtLeastVar != "" && !vars[cond.AtLeastVar]) {
			return fmt.Errorf("%s: invalid condition on %q", where, cond.Var)
		}
	}
	switch a.Type {
	case "command":
		if err := validateCommand(a.Command); err != nil {
			return fmt.Errorf("%s: %w", where, err)
		}
		if a.Command.Op == "selfReact" {
			if val := a.Amount.Const; val != nil && !(*val >= .01 && *val <= 4) {
				return fmt.Errorf("%s · 节点 %s 的自身反应元素量须为 0.01 至 4 U", where, a.Node)
			}
			for _, arm := range a.programs() {
				for _, child := range arm {
					if err := validateCharAction(child, vars, where); err != nil {
						return err
					}
				}
			}
		}
	case "launch":
		if err := validateLaunch(a.Launch); err != nil {
			return fmt.Errorf("%s: %w", where, err)
		}
		if a.Launch.Version == 2 {
			if err := validateStrikeScopes(a); err != nil {
				return fmt.Errorf("%s: %w", where, err)
			}
		}
		for _, arm := range a.programs() {
			for _, v := range arm {
				if err := validateCharAction(v, vars, where); err != nil {
					return err
				}
			}
		}
	case "strikeWrite":
		if a.Key == "" || !contains([]string{"target", "cast", "cursor"}, a.Op) || validateExpr(a.Amount, 0) != nil {
			return fmt.Errorf("节点 %s 的计数写入无效", a.Node)
		}
	case "transition":
		if a.Op != "jump" && a.Op != "end" && a.Op != "cancel" || a.Op == "jump" && a.Key == "" {
			return fmt.Errorf("%s: invalid transition", where)
		}
	case "storePanel", "loadPanel", "registerConstruct", "relocateHost", "order", "vitality", "bodyAura", "repeat", "afterHit", "hitFlat", "hitRate", "hitIgnore", "hitStat", "hitTaken", "mitigate", "survive", "poise", "requestSwap", "effect", "spawn", "renew", "retime", "dismiss", "grant", "purge", "move", "objects", "eachMember", "shared", "consume", "wait", "branch", "sequence", "captureStats":
		if a.Type == "storePanel" || a.Type == "loadPanel" || a.Type == "registerConstruct" || a.Type == "relocateHost" {
			if err := validateLink(a); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "captureStats" && (a.Node == "" || len(a.Else) != 0 || a.Delay != 0) {
			return fmt.Errorf("%s: invalid snapshot scope", where)
		}
		if a.Type == "sequence" && (len(a.Then) == 0 || len(a.Else) != 0) {
			return fmt.Errorf("%s: invalid sequence arm", where)
		}
		if a.Type == "order" || a.Type == "vitality" || a.Type == "bodyAura" {
			if err := checkCompanionAction(a); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "repeat" || a.Type == "afterHit" || a.Type == "hitFlat" || a.Type == "hitRate" || a.Type == "hitIgnore" || a.Type == "hitStat" || a.Type == "hitTaken" || a.Type == "survive" || a.Type == "mitigate" || a.Type == "poise" {
			if err := validateTransaction(a); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "requestSwap" {
			if err := a.checkSwap(); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "grant" || a.Type == "purge" || a.Type == "move" || a.Type == "objects" || a.Type == "eachMember" {
			if err := checkFieldAction(a); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "spawn" || a.Type == "renew" || a.Type == "retime" || a.Type == "dismiss" {
			if err := validateObjectAction(a); err != nil {
				return fmt.Errorf("%s · 节点 %s: %w", where, a.Node, err)
			}
		}
		if a.Type == "shared" {
			if err := a.Operation.check(); err != nil {
				return fmt.Errorf("%s: %w", where, err)
			}
		}
		if a.Type == "consume" && (!vars[a.Var] || a.Second != "" && !vars[a.Second] || a.Var == a.Second || a.Value <= 0 || a.Delay > 36000 || a.Node == "") {
			return fmt.Errorf("%s: invalid resource request", where)
		}
		if a.Type == "wait" && a.Targets != nil {
			if err := a.Targets.check(0); err != nil {
				return fmt.Errorf("%s · 节点 %s 锁定落点: %w", where, a.Node, err)
			}
		}
		if a.Type == "wait" && (a.Delay == 0 && a.Op != "recast" || a.Delay > 36000 || !contains([]string{"cast", "owner", "skill", "recast", "character", "independent", "independentCharacter", "independentEnemy", "contact", "ownerCharacter"}, a.Op) || ((a.Op == "owner" || a.Op == "skill" || a.Op == "ownerCharacter") && a.Var == "") || len(a.Else) > 0) {
			return fmt.Errorf("%s: invalid delayed action", where)
		}
		for _, branch := range a.programs() {
			for _, child := range branch {
				if err := validateCharAction(child, vars, where); err != nil {
					return err
				}
			}
		}
	case "add", "set", "write":
		if !vars[a.Var] {
			return fmt.Errorf("%s: unknown variable %q", where, a.Var)
		}
	case "submit":
		if err := validateSubmission(a.Submit); err != nil {
			return fmt.Errorf("%s: %w", where, err)
		}
	case "window":
		if (a.Op != "cancel" && a.Op != "resist" && a.Op != "vulnerable") || a.Value < 1 || a.Value > 36000 {
			return fmt.Errorf("%s: invalid window", where)
		}
	case "tryCancel":
	case "hit":
		if a.Hit == nil {
			return fmt.Errorf("%s: hit without spec", where)
		}
	case "timeline":
		switch a.Op {
		case "start", "pause", "resume", "stop", "jump":
		default:
			return fmt.Errorf("%s: unknown timeline op %q", where, a.Op)
		}
	case "exit", "log", "state", "finishCap", "release":
	default:
		return fmt.Errorf("%s: unknown action %q", where, a.Type)
	}
	return nil
}
func validateMod(where string, i int, m Mod) error {
	if m.Signature != nil {
		if where != "capture" {
			return fmt.Errorf("构造修正需要绑定来源")
		}
		if err := m.checkSignature(); err != nil {
			return fmt.Errorf("构造修正 %s (%s): %w", m.Signature.Node, m.Signature.Path, err)
		}
	} else if m.Kind == "poiseReduction" {
		return fmt.Errorf("受到削韧降低需要声明端口签名")
	} else if m.Kind == "cooldown" {
		return fmt.Errorf("动作冷却修正需要声明端口签名")
	} else if m.Kind == "stamina" {
		return fmt.Errorf("动作体力消耗需要声明端口签名")
	} else if m.Kind == "shieldBonus" {
		return fmt.Errorf("护盾强效需要声明端口签名")
	} else if m.Kind == "healBonus" {
		return fmt.Errorf("受治疗修正需要声明端口签名")
	}
	switch m.Kind {
	case "port":
		if where != "capture" || m.Provide == nil {
			return fmt.Errorf("端口修正只能接入状态或独立绑定的修正槽")
		}
		if err := m.Provide.check(); err != nil {
			return err
		}
	case "poiseReduction":
		if m.Stat != "" || len(m.Tags) > 0 {
			return fmt.Errorf("受到削韧降低不读取面板属性或伤害标签")
		}
	case "healBonus", "shieldBonus":
	case "cooldown":
		if m.Stat != "" {
			return fmt.Errorf("动作冷却修正不使用面板属性")
		}
	case "stamina":
		if m.Stat != "" {
			return fmt.Errorf("动作体力消耗没有面板属性")
		}
	case "stat", "attack":
		if m.Signature != nil && m.Signature.Step == rules.StepFlat {
			break
		}
		if m.Stat == "" || !validStat(m.Stat) {
			return fmt.Errorf("%s %d: unknown stat %q", where, i, m.Stat)
		}
	case "react":
	default:
		return fmt.Errorf("%s %d: unknown kind %q", where, i, m.Kind)
	}
	for _, t := range m.Tags {
		if m.Kind == "cooldown" {
			if t != "skill" && t != "burst" && t != "special_skill" {
				return fmt.Errorf("动作冷却只接受战技、爆发或特殊战技，收到 %q", t)
			}
			continue
		}
		if m.Kind == "stamina" {
			if t != "charge" && t != "dash" {
				return fmt.Errorf("动作体力消耗需要重击或冲刺，收到 %q", t)
			}
			continue
		}
		if !contains(tagNames, t) && (m.Signature == nil || t == "any" || !contains(commandFilters, t)) {
			return fmt.Errorf("%s %d: unknown attack tag %q", where, i, t)
		}
	}
	if err := validateExpr(m.Value, 0); err != nil {
		return fmt.Errorf("%s %d: %w", where, i, err)
	}
	return nil
}

func validateActions(as []Action, stacks map[string]bool, depth int) error {
	if depth > 16 {
		return fmt.Errorf("actions nested too deep")
	}
	for i, a := range as {
		switch a.Type {
		case "behavior":
			if len(a.Behavior) == 0 {
				return fmt.Errorf("行为入口缺少执行流")
			}
		case "shared":
			if err := a.Operation.check(); err != nil {
				return fmt.Errorf("操作 %d: %w", i, err)
			}
			if err := validateActions(a.Do, stacks, depth+1); err != nil {
				return err
			}
			if err := validateActions(a.Else, stacks, depth+1); err != nil {
				return err
			}
		case "bindMod", "alterMod":
			if a.Targets != nil {
				if err := a.Targets.check(0); err != nil {
					return err
				}
			}
			if a.Type == "bindMod" {
				if err := a.Bind.check(); err != nil {
					return err
				}
			} else if err := a.Alter.check(); err != nil {
				return err
			}
		case "createBuff", "changeBuff":
			if a.Targets != nil {
				if err := a.Targets.check(0); err != nil {
					return err
				}
			}
			if err := validateClosureAction(a); err != nil {
				return err
			}
			if err := validateActions(a.Else, stacks, depth+1); err != nil {
				return err
			}
		case "choose":
			if a.Test == nil {
				return fmt.Errorf("branch %d missing test", i)
			}
			if err := validateExpr(*a.Test, 0); err != nil {
				return err
			}
			if err := validateActions(a.Do, stacks, depth+1); err != nil {
				return err
			}
			if err := validateActions(a.Else, stacks, depth+1); err != nil {
				return err
			}
		case "guard":
			if a.Guard == nil {
				return fmt.Errorf("missing guard")
			}
			if err := validateCondition(*a.Guard, stacks); err != nil {
				return err
			}
		case "unmount":
			if a.Ref == "" {
				return fmt.Errorf("missing modifier reference")
			}
		case "mount":
			if a.Buff == nil || a.Buff.Kind != "stat" || a.Buff.Key == "" {
				return fmt.Errorf("invalid stat modifier")
			}
			if err := validateMod("mount", i, *a.Buff); err != nil {
				return err
			}
		case "addStack", "resetStacks":
			if !stacks[a.Stack] {
				return fmt.Errorf("action %d: unknown stack %q", i, a.Stack)
			}
		case "buff":
			if a.Buff == nil {
				return fmt.Errorf("action %d: buff without definition", i)
			}
			if err := validateMod("buff", i, *a.Buff); err != nil {
				return err
			}
		case "status":
			if a.Status == "" {
				return fmt.Errorf("action %d: status without key", i)
			}
		case "cancelTask":
			if a.Ref == "" {
				return fmt.Errorf("task reference missing")
			}
		case "schedule":
			if a.Delay < 0 || a.Delay > 36000 {
				return fmt.Errorf("delay out of range")
			}
			if err := validateActions(a.Do, stacks, depth+1); err != nil {
				return fmt.Errorf("action %d: %w", i, err)
			}
		case "log":
		default:
			return fmt.Errorf("action %d: unknown type %q", i, a.Type)
		}
	}
	return nil
}

func validateCondition(c Condition, stacks map[string]bool) error {
	for _, check := range []*StackCheck{c.StackAtLeast, c.StackBelow} {
		if check != nil && !stacks[check.ID] {
			return fmt.Errorf("condition references unknown stack %q", check.ID)
		}
	}
	for _, t := range c.TagIn {
		if !contains(tagNames, t) {
			return fmt.Errorf("condition uses unknown attack tag %q", t)
		}
	}
	return nil
}

func validateExpr(e Expr, depth int) error { return validateExprScope(e, depth, nil) }

// Long, narrow motion expressions are valid. Limit expanded work as well
// as depth so a shared branch cannot cause exponential evaluation.
const maxExprDepth = 24
const maxExprTerms = 4096

func validateExprScope(e Expr, depth int, d *ClosureDef) error {
	left := maxExprTerms
	return checkExprTree(e, depth, d, &left)
}
func checkExprTree(e Expr, depth int, d *ClosureDef, left *int) error {
	*left--
	if *left < 0 {
		return fmt.Errorf("expression exceeds %d terms", maxExprTerms)
	}
	if depth > maxExprDepth {
		return fmt.Errorf("expression nested too deep")
	}
	if e.ReadMod != nil {
		if d != nil {
			return fmt.Errorf("闭包读取其他修正请使用捕获或实时输入")
		}
		if err := e.ReadMod.check(true, depth); err != nil {
			return err
		}
	}
	if e.Source != nil {
		if d != nil {
			return fmt.Errorf("闭包请使用捕获值或声明实时输入")
		}
		if err := e.Source.check(depth); err != nil {
			return err
		}
	}
	if len(e.Curve) > 0 || e.Sample != nil {
		if e.Sample == nil || depth >= maxExprDepth {
			return fmt.Errorf("缺少采样输入或表达式过深")
		}
		if len(e.Talent) > 0 {
			if len(e.Curve) > 0 || len(e.Talent) > 64 {
				return fmt.Errorf("天赋倍率表需有 1 至 64 项，不能与曲线混用")
			}
			if v := literal(e.Sample); v != nil && (*v < 1 || *v > 64 || float64(int(*v)) != *v) {
				return fmt.Errorf("天赋等级须为 1 至 64 的整数")
			}
		} else if len(e.Curve) < 2 || len(e.Curve) > 64 {
			return fmt.Errorf("invalid curve")
		}
		if err := checkExprTree(*e.Sample, depth+1, d, left); err != nil {
			return err
		}
	}
	if e.ResultIndex != nil {
		if err := checkExprTree(*e.ResultIndex, depth+1, d, left); err != nil {
			return err
		}
	}
	if e.Local != "" && (d == nil || !d.localAllowed(e.Local)) {
		return fmt.Errorf("invalid closure input %q", e.Local)
	}
	if d != nil && (e.Lookup != nil || e.Stack != "" || e.Pending != "" || e.Mounted != "") {
		return fmt.Errorf("undeclared closure input")
	}
	if e.Lookup != nil && !e.Lookup.valid() {
		return fmt.Errorf("invalid buff query")
	}

	if e.Op == "menu" {
		if len(e.Args) < 2 || len(e.Args) > 257 {
			return fmt.Errorf("菜单需要选择器及 1 到 256 个选项")
		}
	} else if e.Op != "" || len(e.Args) > 0 {
		if arity[e.Op] == 0 || len(e.Args) != arity[e.Op] {
			return fmt.Errorf("invalid expression %q with %d arguments", e.Op, len(e.Args))
		}
	}
	if e.Refine != nil && e.RefinePlus != nil {
		return fmt.Errorf("expression cannot use refine and refinePlus together")
	}
	if e.Then != nil || e.Else != nil {
		if e.Then == nil || e.Else == nil {
			return fmt.Errorf("conditional expression needs both branches")
		}
		for _, sub := range []Expr{*e.Then, *e.Else} {
			if err := checkExprTree(sub, depth+1, d, left); err != nil {
				return err
			}
		}
	}
	for _, group := range [][]Expr{e.Add, e.Mul, e.Min, e.Max, e.Args} {
		for _, sub := range group {
			if err := checkExprTree(sub, depth+1, d, left); err != nil {
				return err
			}
		}
	}
	return nil
}

func validStat(name string) bool { return statFor(name) >= 0 }

func contains(list []string, value string) bool {
	for _, v := range list {
		if v == value {
			return true
		}
	}
	return false
}

// Load reads one IR document. Callers only load once per process: the weapon and
// set constructors read this registry, and a second load would be a duplicate
// registration in the same run.
func Load(path string) error {
	data, err := os.ReadFile(path)
	if err != nil {
		return fmt.Errorf("blueprint: %w", err)
	}
	doc, err := Parse(data)
	if err != nil {
		return err
	}
	if err := installAvatars(doc.Avatars); err != nil {
		return err
	}
	for i := range doc.Items {
		item := &doc.Items[i]
		byKind := registry[item.Who]
		if byKind == nil {
			byKind = map[string]*Spec{}
			registry[item.Who] = byKind
		}
		if item.Kind == KindCharacter {
			item.Spec.Ability = item.Ability
		}
		kind := item.Kind
		if item.Kind == KindModifier || item.Pieces > 0 {
			kind += "/" + item.Spec.ID
		}
		byKind[kind] = &item.Spec
	}
	enemy.InstallPhase(doc.Enemy)
	enemy.InstallBehavior(doc.Behavior, doc.Enemy)
	rules.Install(doc.setup)
	rules.InstallElements(doc.elementSetup)
	loaded = doc
	return nil
}

func charSpecFor(who string) *Spec { return specFor(who, KindCharacter) }

func specFor(who string, kind string) *Spec {
	byKind := registry[who]
	if byKind == nil {
		return nil
	}
	return byKind[kind]
}

// Names returns the loaded blueprint names, used by tests and diagnostics.
func Names() []string {
	var out []string
	for _, byKind := range registry {
		for _, spec := range byKind {
			out = append(out, spec.Name)
		}
	}
	sort.Strings(out)
	return out
}

var (
	registry = map[string]map[string]*Spec{}
	loaded   *Document
)

// A callback must not re-enter its own group, even through a timer or branch.
func validateStackCalls(groups []Stack) error {
	byID := map[string][]Action{}
	for _, g := range groups {
		byID[g.ID] = g.OnAdd
	}
	state := map[string]int{}
	var walk func([]Action) error
	walk = func(as []Action) error {
		for _, a := range as {
			if a.Type == "addStack" {
				if state[a.Stack] == 1 {
					return fmt.Errorf("recursive stack callback %q", a.Stack)
				}
				if state[a.Stack] == 0 {
					state[a.Stack] = 1
					if err := walk(byID[a.Stack]); err != nil {
						return err
					}
					state[a.Stack] = 2
				}
			}
			if len(a.Behavior) > 0 {
				if err := inspectIR(reflect.ValueOf(a.Behavior), func(x any) error {
					if e, ok := x.(Action); ok && e.Type == "addStack" {
						return walk([]Action{e})
					}
					return nil
				}); err != nil {
					return err
				}
			}
			if err := walk(a.Do); err != nil {
				return err
			}
			if err := walk(a.Else); err != nil {
				return err
			}
		}
		return nil
	}
	for _, g := range groups {
		if err := walk([]Action{{Type: "addStack", Stack: g.ID}}); err != nil {
			return err
		}
	}
	return nil
}
