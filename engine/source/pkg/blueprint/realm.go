package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// A realm declaration belongs to a burst, not to an arbitrary action in its
// timeline. Admission is checked before emitting OnBurst or consuming energy.
type RealmSpec struct {
	Inputs                           nodeInputs
	Addr                             origin `json:"-"`
	Node, Key, Name, Group, Resource string
	Cost, Duration                   int
	Start, End                       []CharAction
}

func validateRealm(c *CharacterSpec, vars map[string]bool) error {
	d := c.Realm
	if d == nil {
		return nil
	}
	if d.Node == "" || d.Key == eachSlot || !objectKey(d.Key) || !objectKey(d.Name) || !objectKey(d.Group) || d.Duration < 1 || d.Duration > maxActionFrames {
		return fmt.Errorf("独占境界的对象槽、名称、互斥组或持续帧无效")
	}
	if d.Resource != "" || d.Cost != 0 {
		ok := false
		for _, v := range c.Variables {
			if v.ID == d.Resource && v.Shared && d.Cost > 0 && v.Max >= d.Cost {
				ok = true
			}
		}
		if !ok {
			return fmt.Errorf("境界 %s 的专属资源必须是已声明的角色共享变量，消耗为正且不能超过上限", d.Name)
		}
	}
	for _, body := range [][]CharAction{d.Start, d.End} {
		for _, a := range body {
			if err := validateCharAction(a, vars, "独占境界 "+d.Name); err != nil {
				return err
			}
		}
	}
	return nil
}
func (a *customActor) realmGraph() *abilityOverride {
	o := a.graphs["burst"]
	if o == nil || o.spec.Realm == nil {
		return nil
	}
	return o
}
func (o *abilityOverride) realmConflict() (*livingObject, string, int, int) {
	d := o.spec.Realm
	world := o.world()
	if x := world.exclusive[d.Group]; x.alive() {
		return x, "领域互斥", 0, 0
	}
	if x := world.slots[o.objectSlot(d.Key)]; x.alive() {
		return x, "对象槽已占用", 0, 0
	}
	v := sampledInputs{p: o.port, inputs: d.Inputs, node: d.Node}
	duration := v.integer("duration", d.Duration, 1, maxActionFrames)
	cost := d.Cost
	if d.Resource != "" {
		lim := o.maxVar[d.Resource]
		if lim < 1 {
			lim = 100000000
		}
		cost = v.integer("cost", cost, 1, lim)
	}
	if v.bad {
		return nil, "境界参数无效", 0, 0
	}
	if d.Resource != "" && o.number(d.Resource) < float64(cost) && !o.c.Player.HasBurstPermit(o.owner.Index()) {
		return nil, "专属资源不足", duration, cost
	}
	return nil, "", duration, cost
}
func (a *customActor) ActionReady(k action.Action, p map[string]int) (bool, action.Failure) {
	if k == action.ActionSkill {
		if active, cd := a.skillFollowup(p); active {
			if cd > 0 {
				return false, action.SkillCD
			}
			return true, action.NoFailure
		}
	}
	if k == action.ActionBurst {
		// Read a custom resource before OnBurst and before spending any
		// cooldown. A queued burst can become affordable while waiting.
		if o := a.graphs["burst"]; o != nil && o.spec.Motion != nil && o.spec.Motion.Inputs.has("burstReady") &&
			!a.Core.Flags.IgnoreBurstEnergy &&
			!a.Core.Player.HasBurstPermit(a.Index()) && o.motionFrame(p, "burstReady", 1, 1) == 0 {
			return false, action.InsufficientEnergy
		}
		// A denied realm cannot spend energy or sample its follow-up motion.
		realm := a.realmGraph()
		if realm != nil {
			if _, why, _, _ := realm.realmConflict(); why != "" {
				return false, action.GraphBlocked
			}
		}
		cost, follow, valid := a.burstPayment(p)
		if !valid {
			return false, action.GraphBlocked
		}
		if realm != nil && realm.spec.Realm.Resource != "" {
			if !follow && a.Charges(k) <= 0 {
				return false, action.BurstCD
			}
			return true, action.NoFailure
		}
		if !a.Core.Flags.IgnoreBurstEnergy && !a.Core.Player.HasBurstPermit(a.Index()) && a.Energy < cost {
			return false, action.InsufficientEnergy
		}
		if !follow && a.Charges(k) <= 0 {
			return false, action.BurstCD
		}
		return true, action.NoFailure
	}
	return a.Character.ActionReady(k, p)
}

// A replacement of another action, e.g. the charged attack, can wrap this
// actor. Forward the optional hook without depending on the concrete wrapper.
func (o *abilityOverride) LabCommitBurst() bool {
	if g, ok := o.Character.(interface{ LabCommitBurst() bool }); ok {
		return g.LabCommitBurst()
	}
	return true
}
func (a *customActor) LabCommitBurst() bool {
	o := a.realmGraph()
	if o == nil {
		return true
	}
	d := o.spec.Realm
	world := o.world()
	if old := world.exclusive[d.Group]; old != nil && !old.alive() {
		old.close("expired")
	}
	o.settleSlot(o.objectSlot(d.Key))
	old, why, duration, cost := o.realmConflict()
	if why != "" {
		note := fmt.Sprintf("未施放%s · %s", d.Name, why)
		line := observation{Address: d.Addr, Kind: "object", State: "blocked", Actor: o.owner.Index(), Node: d.Node, Provider: d.Group, Slot: d.Key, Key: d.Name}
		if old != nil {
			left := old.until - o.c.F
			note += fmt.Sprintf(" · 队员%d「%s」占用，剩余 %d 帧", old.slot.actor+1, old.label, left)
			line.Owner = labtrace.I(old.slot.actor)
			line.Instance = old.instance
			line.Cause = old.originSeq
			line.Value = labtrace.N(left)
			line.Unit = "frames"
			line.Mount = "object/" + old.slot.key
		} else {
			note += fmt.Sprintf(" · %s %g/%d", d.Resource, o.number(d.Resource), cost)
		}
		line.Note = note
		if t := o.tape(); t != nil {
			defer t.Push(line)()
		}
		if o.c.Log != nil {
			o.c.Log.NewEvent(note, glog.LogCharacterEvent, o.owner.Index()).Write("object_event", "blocked").Write("object_group", d.Group).Write("object_instance", line.Instance)
		}
		return false
	}
	x := o.createObject(d.Key, d.Name, d.Group, d.Node, d.Addr, o.src+1, duration)
	if x == nil {
		return false
	}
	o.pendingRealm = x
	x.end = d.End
	defer x.trace("claim", 0, duration)()
	x.arm()
	if d.Resource != "" && !o.c.Player.HasBurstPermit(o.owner.Index()) {
		o.storeNumber(d.Resource, -float64(cost), true)
	}
	return true
}
func (o *abilityOverride) enterRealm() {
	x := o.pendingRealm
	if x == nil {
		return
	}
	o.pendingRealm = nil
	if !x.alive() {
		return
	}
	x.inputs = o.inputs // motion parameters are ready after admission
	defer x.trace("enter", 0, x.until-o.c.F)()
	x.run(o.spec.Realm.Start)
}
