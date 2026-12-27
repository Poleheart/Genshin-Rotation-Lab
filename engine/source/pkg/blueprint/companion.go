package blueprint

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

// Optional capabilities on a summon. The lifetime, periodic schedule, membership
// and numeric health remain independent. Skills only hold a generation handle.
type CompanionSpec struct {
	Center                 *Objects `json:"center,omitempty"`
	Inputs                 nodeInputs
	Order, Finish, Contact []CharAction
}
type companionState struct {
	program            *CompanionSpec
	maximum, current   float64
	memory             bool
	payload            float64
	class              int
	shareClass         bool
	scenePickup        bool
	pickup             *gadget.Pickup
	radius             float64
	abilityTarget      bool
	pullWeight         int
	vortexImmune       bool
	body               *elementalBody
	offset             info.Point
	worldPosition      bool
	searchRadius       float64
	finishing, ordered bool
	ending             string
}

func (p *CompanionSpec) check() error {
	if p.Center != nil {
		if err := p.Center.check(0); err != nil {
			return err
		}
	}
	if len(p.Contact) > 0 && !p.Inputs.has("elementRadius") {
		return fmt.Errorf("元素接触回调需要设置受击半径")
	}
	limit := 10000.0
	if world := fixedStrikeInput(p.Inputs, "worldPosition", 0); world != nil {
		if *world == 0 {
			limit = 120
		} else if p.Center != nil {
			return fmt.Errorf("世界坐标与生成中心不能同时使用")
		}
	}
	return checkStrikeInputs(p.Inputs, map[string]strikeBound{
		"parallel": {0, 1, true}, "maxHP": {0, 1e12, false}, "hp": {0, 1e12, false}, "memory": {0, 1, true}, "payload": {-1e12, 1e12, false}, "objectClass": {0, 1e9, true}, "shareClass": {0, 1, true}, "scenePickup": {0, 1, true},
		"elementRadius": {0, 120, false}, "abilityTarget": {0, 1, true}, "pullWeight": {0, 10000, true}, "vortexImmune": {0, 1, true}, "offsetX": {-limit, limit, false}, "offsetY": {-limit, limit, false},
		"worldPosition": {0, 1, true}, "searchRadius": {0, 120, false},
	})
}
func (o *abilityOverride) newCompanion(a CharAction, p *CompanionSpec) *companionState {
	v := sampledInputs{p: o.port, inputs: p.Inputs, node: a.Node}
	maxHP := v.get("maxHP", 0, 0, 1e12, false)
	hp := v.get("hp", maxHP, 0, 1e12, false)
	memory := v.flag("memory", false)
	class := v.integer("objectClass", 0, 0, 1e9)
	shared := v.flag("shareClass", false)
	scene := v.flag("scenePickup", false)
	radius := v.get("elementRadius", 0, 0, 120, false)
	targetable := v.flag("abilityTarget", false)
	weight := v.integer("pullWeight", 0, 0, 10000)
	immune := v.flag("vortexImmune", false)
	payload := v.get("payload", 0, -1e12, 1e12, false)
	world := v.flag("worldPosition", false)
	search := v.get("searchRadius", 0, 0, 120, false)
	limit := 120.0
	if world {
		if p.Center != nil {
			bus(o.c).fail("节点 %s 世界坐标与生成中心不能同时使用", a.Node)
			return nil
		}
		limit = 10000
	}
	offset := info.Point{X: v.get("offsetX", 0, -limit, limit, false), Y: v.get("offsetY", 0, -limit, limit, false)}
	if v.bad {
		return nil
	}
	if weight > 0 && radius <= 0 {
		bus(o.c).fail("节点 %s 有牵引重量时需要正数的元素受击半径", a.Node)
		return nil
	}
	if targetable && radius <= 0 {
		bus(o.c).fail("节点 %s 开启可被技能选取时需要正数的元素受击半径", a.Node)
		return nil
	}
	if scene && radius > 0 {
		bus(o.c).fail("节点 %s 不能同时登记场景拾取物与元素受击体", a.Node)
		return nil
	}
	if scene && !shared {
		bus(o.c).fail("节点 %s 的场景拾取物需向队伍公开", a.Node)
		return nil
	}
	if shared && class == 0 {
		bus(o.c).fail("节点 %s 公开给队伍的召唤物需要非零分类编号", a.Node)
		return nil
	}
	if hp > maxHP || maxHP > 0 && hp == 0 {
		bus(o.c).fail("节点 %s 召唤物初始生命值 %g 超出 (0, %g]", a.Node, hp, maxHP)
		return nil
	}
	return &companionState{program: p, current: hp, maximum: maxHP, memory: memory, payload: payload, class: class, shareClass: shared, scenePickup: scene, radius: radius, abilityTarget: targetable, pullWeight: weight, vortexImmune: immune,
		offset: offset, worldPosition: world, searchRadius: search}
}
func checkCompanionAction(a CharAction) error {
	if a.Node == "" || !objectKey(a.Key) || a.Delay != 0 {
		return fmt.Errorf("召唤物操作需要有效的槽引用")
	}
	if a.Type == "bodyAura" {
		if !a.Inputs.has("element") || !a.Inputs.has("units") || !a.Inputs.has("duration") {
			return fmt.Errorf("受击体附着需要元素、元素量和持续帧")
		}
		return checkStrikeInputs(a.Inputs, map[string]strikeBound{"instance": {0, 2147483647, true}, "element": {0, float64(len(bodyKeys) - 1), true}, "units": {0, 4, false}, "duration": {0, 36000, true}, "retainElement": {0, 1, true}})
	}
	if a.Type == "vitality" {
		if err := validateExpr(a.Amount, 0); err != nil {
			return err
		}
	}
	return checkStrikeInputs(a.Inputs, map[string]strikeBound{"instance": {0, 2147483647, true}})
}
func (x *livingObject) finishing() bool { return x != nil && x.pet != nil && x.pet.finishing }
func (x *livingObject) beforeEnd(why string) {
	if x.pet == nil || len(x.pet.program.Finish) == 0 {
		return
	}
	x.pet.finishing = true
	x.pet.ending = why
	defer func() { x.pet.finishing = false }()
	defer x.trace("finishing", x.visibleLife(), 0)()
	x.run(x.pet.program.Finish)
}
func (x *livingObject) notifyBirth() {
	if !x.alive() || x.pet == nil {
		return
	}
	if x.pet.maximum > 0 {
		x.recordHP(x.where, x.node, "initial", 0, x.pet.current)
	}
	c := x.graph.c
	if c.Events.Observed(event.OnSummonBorn) {
		c.Events.Emit(event.OnSummonBorn, x.slot.actor, x.slot.key, x.instance, x.pet.memory)
	}
}
func (x *livingObject) recordHP(where origin, node, op string, from, to float64) {
	if t := x.graph.tape(); t != nil {
		line := x.graph.at(where, "vitality", x.label)
		line.Node = node
		line.Slot = x.slot.key
		line.Instance = x.instance
		line.Mount = x.mountPath()
		line.Cause = x.originSeq
		line.State = op
		line.Port = "hp"
		line.Unit = "hp"
		line.Before = labtrace.N(from)
		line.After = labtrace.N(to)
		line.Value = labtrace.N(to - from)
		t.Put(line)
	}
}
func (x *livingObject) changeHP(where origin, node, op string, delta float64) {
	pet := x.pet
	from := pet.current
	pet.current = max(0, min(pet.maximum, from+delta))
	x.recordHP(where, node, op, from, pet.current)
	if pet.current == 0 {
		x.close("depleted")
	}
}
func (o *abilityOverride) companionAction(a CharAction, src int) {
	x := o.currentObject(a.Key)
	v := sampledInputs{p: o.port, inputs: a.Inputs, node: a.Node}
	id := v.integer("instance", 0, 0, 2147483647)
	if v.bad {
		return
	}
	invalid := !x.alive() || x.pet == nil || x.finishing() ||
		a.Inputs.has("instance") && x.instance != id ||
		o.contextObject != nil && o.contextObject.slot == x.slot && o.contextObject != x
	if !invalid {
		if a.Type == "order" {
			invalid = len(x.pet.program.Order) == 0 || x.pet.ordered
		} else if a.Type == "bodyAura" {
			invalid = x.pet.body == nil || !x.pet.body.IsAlive()
		} else {
			invalid = x.pet.maximum <= 0
		}
	}
	if invalid {
		if t := o.tape(); t != nil {
			line := o.at(a.Addr, "skip", "召唤物无效、已更替或没有对应能力")
			line.Slot = a.Key
			line.Node = a.Node
			line.Port = "else"
			t.Put(line)
		}
		o.actions(a.Else, src)
		return
	}
	if a.Type == "order" {
		func() {
			x.pet.ordered = true
			defer func() { x.pet.ordered = false }()
			defer x.trace("command", x.visibleLife(), x.visibleLife())()
			x.run(x.pet.program.Order)
		}()
	} else {
		if a.Type == "bodyAura" {
			if x.pet.body.infuse(o, a, &v) {
				o.actions(a.Then, src)
			}
			return
		}
		d := o.eval(a.Amount)
		if math.IsNaN(d) || math.Abs(d) > 1e12 {
			o.port.bus.fail("节点 %s 召唤物生命变化无效", a.Node)
			return
		}
		x.changeHP(a.Addr, a.Node, "change", d)
	}
	o.actions(a.Then, src)
}
