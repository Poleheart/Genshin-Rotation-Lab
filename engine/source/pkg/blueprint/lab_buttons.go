// RotationLab extension. AGPL-3.0-or-later.
package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Read the unmodified button, never sample a previous cast's transient inputs
// or reject a graph intended for an explicit argument the user has not entered.
func (a *customActor) LabButtons(b *info.ButtonState) {
	b.Custom = true
	a.Character.LabButtons(b)
	if follow, cd := a.followupState(true, nil); follow {
		if a.hasSpecialCharges() || a.hasParallelCD() {
			a.Character.LabAlternateSkill(b)
		} else {
			b.MaxCharges = 1
		}
		if cd > 0 && b.MaxCharges == 1 {
			b.Charges = 0
		}
	}
	if follow, cd := a.followupState(false, nil); follow {
		if cd == 0 && b.Charges == 0 {
			b.Charges = 1
		}
		if cd > 0 {
			b.SkillBlock = "战技冷却中"
		}
	}
	o := a.graphs["burst"]
	if o == nil || o.port == nil {
		return
	}
	prev := o.inputs
	o.inputs = nil
	defer func() { o.inputs = prev }()
	fallback := func(string, string, float64) {}
	if m := o.spec.Motion; m != nil {
		v := sampledInputs{p: o.port, inputs: m.Inputs, node: m.Node, reject: fallback}
		b.BurstCost = v.get("energyCost", b.BurstCost, 0, a.EnergyMax, false)
		if v.flag("burstFollowup", false) {
			b.BurstCD = 0
		}
		if !b.IgnoreEnergy && !v.flag("burstReady", true) {
			b.BurstBlock = "爆发资源不足"
		}
	}
	if d := o.spec.Realm; d != nil {
		w := o.world()
		if w.exclusive[d.Group].alive() {
			b.BurstBlock = "领域互斥"
		} else if w.slots[o.objectSlot(d.Key)].alive() {
			b.BurstBlock = "对象槽已占用"
		}
		if d.Resource != "" {
			v := sampledInputs{p: o.port, inputs: d.Inputs, node: d.Node, reject: fallback}
			b.Resource, b.Value, b.Limit = d.Resource, o.number(d.Resource), float64(o.maxVar[d.Resource])
			lim := b.Limit
			if lim < 1 {
				lim = 100000000
			}
			b.BurstCost = v.get("cost", float64(d.Cost), 1, lim, true)
			b.IgnoreEnergy = a.Core.Player.HasBurstPermit(a.Index())
			if !b.IgnoreEnergy && b.Value < b.BurstCost && b.BurstBlock == "" {
				b.BurstBlock = "专属资源不足"
			}
		}
	}
}

func (o *abilityOverride) LabButtons(b *info.ButtonState) {
	if reader, ok := o.Character.(info.ButtonReader); ok {
		reader.LabButtons(b)
	}
}
