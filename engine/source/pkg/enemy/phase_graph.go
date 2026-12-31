// Enemy blueprints are immutable for the lifetime of a run. Only phaseState
// (one per combat target) owns counters, shields and reinforcement slots.
package enemy

import (
	"fmt"
	"math"
	"sort"
	"strings"
	"unicode/utf8"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/event"
)

type PhaseProgram struct {
	Behaviors []BehaviorProfile `json:"behaviors,omitempty"`
	Scene     *SceneProgram     `json:"scene,omitempty"`
	Version   int               `json:"version"`
	ID        string            `json:"id"`
	Name      string            `json:"name"`
	HP        float64           `json:"hp"`
	Events    []PhaseEvent      `json:"events"`
}
type PhaseEvent struct {
	Move    string        `json:"move,omitempty"`
	Ref     string        `json:"ref,omitempty"`
	Node    string        `json:"node"`
	On      string        `json:"on"`
	Form    int           `json:"form,omitempty"`
	Every   int           `json:"every,omitempty"`
	Tag     string        `json:"tag,omitempty"`
	At      float64       `json:"at,omitempty"`
	Actions []PhaseAction `json:"actions"`
}
type PhaseAction struct {
	Ward  *SceneWard  `json:"ward,omitempty"`
	Ref   string      `json:"ref,omitempty"`
	Node  string      `json:"node"`
	Op    string      `json:"op"`
	Name  string      `json:"name,omitempty"`
	Value *PhaseValue `json:"value,omitempty"`
	X     *PhaseValue `json:"x,omitempty"`
	Y     *PhaseValue `json:"y,omitempty"`
	Count *PhaseValue `json:"count,omitempty"`
	Limit *PhaseValue `json:"limit,omitempty"`
	Rate  *PhaseValue `json:"rate,omitempty"`
	Key   string      `json:"key,omitempty"`
}
type PhaseValue struct {
	Ref   string      `json:"ref,omitempty"`
	Key   string      `json:"key,omitempty"`
	Op    string      `json:"op"`
	Value float64     `json:"value,omitempty"`
	A     *PhaseValue `json:"a,omitempty"`
	B     *PhaseValue `json:"b,omitempty"`
}

const phaseLimit = 999999999

func validPhaseName(s string) bool {
	return strings.TrimSpace(s) != "" && utf8.RuneCountInString(s) <= 80 && !strings.ContainsAny(s, "\n\r\x00")
}
func phaseBound(x, low, high float64) bool { return x >= low && x <= high }
func (v *PhaseValue) check(depth int, budget *int) bool {
	return v.checkScope(depth, budget, false)
}

func (v *PhaseValue) checkScope(depth int, budget *int, strategy bool) bool {
	if v == nil || v.Ref != "" || depth > 32 || *budget <= 0 {
		return false
	}
	*budget--
	if v.Op == "counter" {
		return validPhaseName(v.Key) && v.A == nil && v.B == nil && v.Value == 0
	}
	if v.Key != "" {
		return false
	}
	if strategy && v.A == nil && v.B == nil && v.Value == 0 {
		if _, ok := (candidateHistory{}).read(v.Op); ok {
			return true
		}
	}
	switch v.Op {
	case "literal":
		return v.A == nil && v.B == nil && phaseBound(v.Value, -phaseLimit, phaseLimit)
	case "distance", "taunted", "focusDistance", "homeDistance", "facingError", "moveAge", "movePart", "moveLost", "moveAbsorbed", "moveConnected", "moveDodged", "moveMissed", "moveAura", "moveReacted", "moveAmplify", "moveExtra", "moveFreeze", "moveICD", "enemyX", "enemyY", "targetX", "targetY", "targetHP", "targetMaxHP", "targetSlot", "hp", "maxHP", "shield", "before", "lost", "absorbed", "arkhe", "frame", "stage", "index", "stageAge", "live", "taken", "transitions", "unitAge", "party":
		return v.A == nil && v.B == nil && v.Value == 0
	case "add", "multiply", "subtract", "divide", "min", "max", "gt", "gte", "lt", "lte", "eq", "neq":
		return v.Value == 0 && v.A.checkScope(depth+1, budget, strategy) && v.B.checkScope(depth+1, budget, strategy)
	}
	return false
}

// ValidatePhase checks the compiled document even when no desktop editor
// participated in the run. Reject invalid graphs instead of silently running
// an infinite practice target.
func ValidatePhase(p *PhaseProgram) error {
	if p == nil {
		return nil
	}
	if p.Version != 1 || !validPhaseName(p.ID) || !validPhaseName(p.Name) || !phaseBound(p.HP, 1, phaseLimit) || len(p.Events) > 64 {
		return fmt.Errorf("敌人蓝图版本、名称、生命值上限或入口数量无效")
	}
	if err := validateProfiles(p.Behaviors); err != nil {
		return err
	}
	for _, ev := range p.Events {
		if ev.Move == "" {
			continue
		}
		switch ev.On {
		case "moveStart", "moveLock", "moveEvade", "moveMiss", "moveCancel", "moveEnd", "moveHit":
		default:
			return fmt.Errorf("敌人事件 %s 不能筛选招式", ev.Node)
		}
		found := false
		for _, actor := range p.Behaviors {
			for _, m := range actor.Moves {
				if m.Node == ev.Move {
					found = true
				}
			}
		}
		if !found {
			return fmt.Errorf("敌人事件 %s 引用了不存在的招式 %s", ev.Node, ev.Move)
		}
	}
	if p.Scene != nil {
		for _, actor := range p.Behaviors {
			if actor.Slot > len(p.Scene.Units) {
				return fmt.Errorf("敌人行为 %s 超出遭遇成员槽位", actor.Node)
			}
		}
		return p.validateScene()
	}
	budget, count, reinforcements := 4096, 0, 0
	var pool bool
	seen := map[string]bool{}
	unique := func(id string) bool {
		if !validPhaseName(id) || seen[id] {
			return false
		}
		seen[id] = true
		return true
	}
	for _, ev := range p.Events {
		if ev.Ref != "" || !unique(ev.Node) || len(ev.Actions) == 0 {
			return fmt.Errorf("敌人入口 %q 重复或缺少动作", ev.Node)
		}
		valid := false
		if err := validatePhaseEntry(ev); err != nil {
			return err
		}
		switch ev.On {
		case "moveStart", "moveLock", "moveEvade", "moveMiss", "moveCancel", "moveEnd", "moveHit", "clock", "unitClock", "enter", "depart", "change", "arrival", "defeat", "fall", "memoryBorn", "memoryEnd":
			valid = true
		case "start", "break", "arkhe":
			valid = ev.At == 0
		case "frame":
			valid = phaseBound(ev.At, 0, 10800) && math.Trunc(ev.At) == ev.At
		case "cross":
			valid = ev.At > 0 && ev.At < 100
		}
		if !valid {
			return fmt.Errorf("敌人入口 %s 的触发条件无效", ev.Node)
		}
		for i, a := range ev.Actions {
			count++
			if a.Ward != nil || a.Ref != "" || !unique(a.Node) || count > 256 {
				return fmt.Errorf("敌人动作 %q 编号重复或动作总数过多", a.Node)
			}
			if newPhaseOp(a.Op) {
				if a.Op == "spawn" {
					pool = true
				}
				if err := checkPhaseOp(a, &budget); err != nil {
					return err
				}
				continue
			}
			if a.Count != nil || a.Limit != nil || a.Rate != nil || a.Key != "" {
				return fmt.Errorf("敌人动作 %s 含多余的参数", a.Node)
			}
			number, position, named := false, false, false
			low, high := 0., float64(phaseLimit)
			switch a.Op {
			case "stage":
				named = true
			case "shield", "heal":
				number = true
			case "immune":
				number = true
				high = 10800
			case "move":
				position = true
			case "reinforce":
				number, position, named = true, true, true
				low = 1
				reinforcements++
				if reinforcements > 4 {
					return fmt.Errorf("每个首领最多预留 4 个增援位置")
				}
			case "dispel", "withdraw":
			case "leave":
				if i+1 < len(ev.Actions) {
					return fmt.Errorf("退场 %s 后不能继续执行", a.Node)
				}
			case "require":
				number = true
				low = -phaseLimit
			default:
				return fmt.Errorf("敌人动作 %s 未知 %q", a.Node, a.Op)
			}
			if (named && !validPhaseName(a.Name)) || (!named && a.Name != "") || number != (a.Value != nil) || position != (a.X != nil) || position != (a.Y != nil) {
				return fmt.Errorf("敌人动作 %s 缺少参数或携带多余参数", a.Node)
			}
			for _, v := range []*PhaseValue{a.Value, a.X, a.Y} {
				if v == nil {
					continue
				}
				if !v.check(0, &budget) {
					return fmt.Errorf("敌人动作 %s 的数值表达式无效或过大", a.Node)
				}
				if v.Op != "literal" {
					continue
				}
				if v == a.Value {
					if !phaseBound(v.Value, low, high) || a.Op == "immune" && math.Trunc(v.Value) != v.Value {
						return fmt.Errorf("敌人动作 %s 数值越界", a.Node)
					}
				} else if !phaseBound(v.Value, -100, 100) {
					return fmt.Errorf("敌人动作 %s 坐标越界", a.Node)
				}
			}
		}
	}
	if pool && reinforcements > 0 {
		return fmt.Errorf("同一首领不能混用一次性增援和循环增援")
	}
	return nil
}

type phaseDefinition struct {
	waves  bool
	routes map[string][]PhaseEvent
	*PhaseProgram
	cross    []PhaseEvent
	frames   map[int][]PhaseEvent
	reserves []string
}

// All iterations share this read-only plan, just like the equipment registry.
var activePhases *phaseDefinition

func compilePhase(p *PhaseProgram) *phaseDefinition {
	if p == nil {
		return nil
	}
	d := &phaseDefinition{PhaseProgram: p, frames: make(map[int][]PhaseEvent), routes: make(map[string][]PhaseEvent)}
	for _, ev := range p.Events {
		d.routes[ev.On] = append(d.routes[ev.On], ev)
		if ev.On == "cross" {
			d.cross = append(d.cross, ev)
		} else if ev.On == "frame" {
			f := int(ev.At)
			d.frames[f] = append(d.frames[f], ev)
		}
		for _, a := range ev.Actions {
			if a.Op == "spawn" && !d.waves {
				d.waves = true
				d.reserves = []string{"", "", "", ""}
			}
			if a.Op == "reinforce" {
				d.reserves = append(d.reserves, a.Node)
			}
		}
	}
	sort.SliceStable(d.cross, func(i, j int) bool { return d.cross[i].At > d.cross[j].At })
	return d
}
func InstallPhase(p *PhaseProgram) { activePhases = compilePhase(p) }

// Bind after the configuration has allocated target IDs and before selecting
// the initial target. Reserved IDs also exist in the stats arrays. They are
// never recycled and cannot capture an old projectile after despawning.
func BindPhases(c *core.Core) error {
	if err := activePhases.bind(c); err != nil {
		return err
	}
	for index, target := range c.Combat.Enemies() {
		if e, ok := target.(*Enemy); ok && e.lab != nil && e.lab.Rule != "duck" {
			e.lab.bindSlot(index)
		}
	}
	if err := bindDucks(c); err != nil {
		return err
	}
	return bindBehavior(c, installedBehavior)
}
func (d *phaseDefinition) bind(c *core.Core) error {
	if d == nil {
		return nil
	}
	if d.Scene != nil {
		return d.bindScene(c)
	}
	all := c.Combat.Enemies()
	per := 1 + len(d.reserves)
	count := len(all) / per
	if c.Flags.DamageMode || spec.Rule != "" || count < 1 || count > 5 || count*per != len(all) {
		return fmt.Errorf("敌人蓝图与原生遭遇、目标数或增援预留位置冲突")
	}
	c.Combat.PhaseTargets = true
	for i := 0; i < count; i++ {
		e := all[i].(*Enemy)
		s := &phaseState{def: d, index: i, name: d.Name, stage: 1, label: "第一阶段", maxHP: d.HP, hp: d.HP, crossed: make(map[string]bool)}
		e.phase = s
		s.connect(e)
		for j, node := range d.reserves {
			slot := count + i*len(d.reserves) + j
			r := all[slot].(*Enemy)
			r.Alive = false
			r.phase = &phaseState{def: d, index: slot, owner: e, source: node, name: "增援", label: "待命"}
			s.reserves = append(s.reserves, r)
		}
	}
	// The first ordinary combat tick is F1. Process entry and F0 before
	// character begin hooks and before the recorder takes the F0 snapshot.
	c.Events.Subscribe(event.OnInitialize, func(...any) {
		for _, target := range all[:count] {
			e := target.(*Enemy)
			e.phase.tick(e)
			if c.GraphErr != nil {
				return
			}
		}
	}, "enemy-blueprint-start")
	return nil
}
