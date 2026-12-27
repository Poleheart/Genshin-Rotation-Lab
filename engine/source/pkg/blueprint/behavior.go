package blueprint

import (
	"fmt"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A behavior has one event endpoint, one effect store and one execution
// context. Character actions and mounted effects keep their native entry
// points. Neither adapter subscribes a second time or restarts the host.
func (p *endpoint) program() *abilityOverride {
	if p == nil {
		return nil
	}
	if p.ability != nil {
		return p.ability
	}
	if p.gear != nil {
		return p.gear.behavior
	}
	return nil
}
func (p *endpoint) effects() *instance {
	if p == nil {
		return nil
	}
	if p.ability != nil {
		return p.ability.effects
	}
	return p.gear
}
func (in *instance) initStacks() {
	for _, st := range in.spec.Stacks {
		in.groups[st.ID] = &groupState{def: st, generation: make([]uint64, st.Max), born: make([]uint64, st.Max), until: make([]int, st.Max), slots: make([][]*buffInstance, st.Max)}
	}
}
func (o *abilityOverride) effectStore() *instance {
	if o.effects == nil {
		s := &Spec{ID: "skill." + o.ability, Name: o.name}
		if o.spec != nil {
			s.Addr = o.spec.Addr
			s.Stacks = o.spec.Stacks
			s.Exports = o.spec.Exports
		}
		o.effects = &instance{port: o.port, c: o.c, owner: o.owner, spec: s, groups: map[string]*groupState{}, behavior: o, refine: o.owner.Weapon.Refine, profile: o.owner.Weapon}
		o.effects.initStacks()
	}
	return o.effects
}
func (in *instance) program() *abilityOverride {
	if in.behavior == nil {
		o := &abilityOverride{effects: in, port: in.port, c: in.c, owner: in.owner, Character: in.owner.Character,
			spec: &CharacterSpec{Addr: in.spec.Addr, Variables: in.spec.Variables}, name: in.spec.Name, ability: in.port.id,
			impact: &impactState{applications: make(map[seriesKey]auraSeries)}}
		o.reset()
		in.behavior = o
		o.initMountValues()
	}
	return in.behavior
}
func (x *livingObject) mountPath() string {
	if m := x.slot.mount; m != nil {
		return "object/" + m.port.id + "/" + x.slot.key
	}
	return "object/" + x.slot.key
}
func (o *abilityOverride) gearMount() *instance {
	if o.port == nil {
		return nil
	}
	return o.port.gear
}

func (in *instance) enterBehavior(actions []CharAction, atk *info.AttackEvent, layer *layerRef) {
	o := in.program()
	if o.c.GraphErr != nil {
		return
	}
	if o.actionDepth >= 32 {
		bus(o.c).fail("挂载 %s 的事件回调超过 32 层，请检查自身命中或治疗触发", in.port.id)
		return
	}
	prev, old := o.hook, o.layer
	defer func() { o.hook = prev; o.layer = old }()
	o.layer = layer
	if m := in.port.msg; m != nil {
		o.hook = &actorEvent{attack: m.attack, target: m.target.t, damage: m.args["amount"]}
	} else if in.trigger != nil {
		o.hook = in.trigger
	} else if atk != nil {
		o.hook = &actorEvent{attack: atk}
	}
	o.actions(actions, o.src)
}
func (o *abilityOverride) applyEffect(a CharAction) bool {
	in := o.effectStore()
	action := *a.Effect
	if action.Type == "schedule" {
		action.Do = []Action{{Type: "behavior", Behavior: a.Then, Addr: a.Addr}}
	}
	var atk *info.AttackEvent
	if o.hook != nil {
		atk = o.hook.attack
	}
	return in.runOne(&action, atk, o.layer)
}

// Stop private objects in creation order, including child clocks and
// member grants. A leave/end callback cannot recreate a closing mount.
func (in *instance) stopBehavior() {
	o := in.behavior
	if o == nil {
		return
	}
	list := []*livingObject{}
	for _, x := range o.world().slots {
		if x.graph == o {
			list = append(list, x)
		}
	}
	sort.Slice(list, func(i, j int) bool { return list[i].instance < list[j].instance })
	for _, x := range list {
		x.close("dismissed")
	}
	o.owned = nil
	o.releaseMountValues()
	o.generation++
	o.src++
}

type frameObserver struct {
	port *endpoint
	read *Readout
}

func (p *endpoint) observe(reads []Readout, nativePanel bool) {
	for i := range reads {
		r := &reads[i]
		// Keep unconnected skill readouts on the existing actor path.
		if !nativePanel || r.Targets != nil || r.Label != "" {
			p.bus.observers = append(p.bus.observers, frameObserver{p, r})
		}
	}
}

// Evaluate display routes only while sampling the end-of-frame panel.
// An empty selection displays nothing, a disconnected socket means owner.
func (o frameObserver) matches(index int) bool {
	if o.port.closed || o.port.gear != nil && o.port.gear.detached {
		return false
	}
	if o.read.Targets == nil {
		return o.port.owner.Index() == index
	}
	for _, member := range o.port.selectObjects(o.read.Targets) {
		if member.h != nil && member.h.Index() == index {
			return true
		}
	}
	return false
}

// Registration order also resolves duplicate display names without hiding
// another readout or a built-in character resource.
func (b *signalBus) LabMountValues(index int, values map[string]float64) map[string]float64 {
	for _, o := range b.observers {
		if !o.matches(index) {
			continue
		}
		if values == nil {
			values = make(map[string]float64)
		}
		name := o.read.Label
		if name == "" {
			name = o.read.Name
		}
		label := name
		for i := 2; ; i++ {
			if _, exists := values[label]; !exists {
				break
			}
			label = fmt.Sprintf("%s · %d", name, i)
		}
		values[label] = o.port.eval(o.read.Value)
	}
	return values
}

// The team namespace belongs to the simulation. Character resources with a
// matching ID and private variables on another mount never enter this table.
type mountValue struct {
	cell                *sharedCell
	max, initial, users int
}

func (o *abilityOverride) initMountValues() {
	for _, v := range o.spec.Variables {
		if !v.Team && !v.Real {
			continue
		}
		if o.shared == nil {
			o.shared = make(map[string]*sharedCell)
		}
		cell := &sharedCell{real: v.Real, value: float64(v.Initial)}
		if v.Team {
			b := o.port.bus
			if b.teamValues == nil {
				b.teamValues = make(map[string]*mountValue)
			}
			slot := b.teamValues[v.ID]
			if slot == nil {
				if v.Initial == 0 && (v.Max == 4 || v.Real) {
					cell.team = o.c
					cell.slot = v.ID
				}
				slot = &mountValue{cell: cell, max: v.Max, initial: v.Initial}
				b.teamValues[v.ID] = slot
			}
			if slot.max != v.Max || slot.initial != v.Initial || slot.cell.real != v.Real {
				b.fail("同队挂载变量 %s 的初值、上限或精度与已有声明不一致", v.ID)
				return
			}
			slot.users++
			cell = slot.cell
		}
		o.shared[v.ID] = cell
	}
}
func (o *abilityOverride) releaseMountValues() {
	for _, v := range o.spec.Variables {
		if !v.Team {
			continue
		}
		b := o.port.bus
		if slot := b.teamValues[v.ID]; slot != nil && slot.cell == o.shared[v.ID] {
			slot.users--
			if slot.users == 0 {
				delete(b.teamValues, v.ID)
			}
		}
	}
	o.shared = nil
}
