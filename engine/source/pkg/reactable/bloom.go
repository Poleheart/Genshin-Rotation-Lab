package reactable

import (
	"github.com/genshinsim/gcsim/internal/template/dendrocore"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

const LunarBloomEnableKey = "lunarbloom-enabled"

func (r *Reactable) TryBloom(a *info.AttackEvent) bool {
	// can be hydro bloom, dendro bloom, or quicken bloom
	if a.Info.Durability < info.ZeroDur {
		return false
	}
	var consumed info.Durability
	switch a.Info.Element {
	case attributes.Hydro:
		// this part is annoying. bloom will happen if any of the dendro like aura is present
		// so we gotta check for all 3...
		switch {
		case r.GetAuraDurability(info.ReactionModKeyDendro) > info.ZeroDur:
		case r.GetAuraDurability(info.ReactionModKeyQuicken) > info.ZeroDur:
		case r.GetAuraDurability(info.ReactionModKeyBurningFuel) > info.ZeroDur:
		default:
			return false
		}
		// reduce only check for one element so have to call twice to check for quicken as well
		consumed = r.reduce(attributes.Dendro, a.Info.Durability, 0.5)
		f := r.reduce(attributes.Quicken, a.Info.Durability, 0.5)
		if f > consumed {
			consumed = f
		}
	case attributes.Dendro:
		if r.GetAuraDurability(info.ReactionModKeyHydro) < info.ZeroDur {
			return false
		}
		consumed = r.reduce(attributes.Hydro, a.Info.Durability, 2)
	default:
		return false
	}
	a.Info.Durability -= consumed
	a.Info.Durability = max(a.Info.Durability, 0)
	a.Reacted = true
	_, lunarBloomEnabled := r.core.Flags.Custom[LunarBloomEnableKey]
	if lunarBloomEnabled {
		if t := r.core.Trace; t != nil {
			defer t.Push(labtrace.Entry{Kind: "reaction", Key: "月绽放", Actor: a.Info.ActorIndex, Target: labtrace.I(int(r.self.Key())), Address: labtrace.Address{Asset: "native/lunar"}, Node: "lunarBloom"})()
		}
		r.LunarBloom()
	}
	r.addBloomGadget(a)

	bloomEvent := event.OnBloom
	if lunarBloomEnabled {
		bloomEvent = event.OnLunarBloom
	}

	r.core.Events.Emit(bloomEvent, r.self, a)
	return true
}

// this function should only be called after a catalyze reaction (queued to the end of current frame)
// this reaction will check if any hydro exists and if so trigger a bloom reaction
func (r *Reactable) tryQuickenBloom(a *info.AttackEvent) {
	if r.GetAuraDurability(info.ReactionModKeyQuicken) < info.ZeroDur {
		// this should be a sanity check; should not happen realistically unless something wipes off
		// the quicken immediately (same frame) after catalyze
		return
	}
	if r.GetAuraDurability(info.ReactionModKeyHydro) < info.ZeroDur {
		return
	}
	avail := r.GetAuraDurability(info.ReactionModKeyQuicken)
	consumed := r.reduce(attributes.Hydro, avail, 2)
	r.reduceMod(info.ReactionModKeyQuicken, consumed)

	_, lunarBloomEnabled := r.core.Flags.Custom[LunarBloomEnableKey]
	if lunarBloomEnabled {
		if t := r.core.Trace; t != nil {
			defer t.Push(labtrace.Entry{Kind: "reaction", Key: "月绽放", Actor: a.Info.ActorIndex, Target: labtrace.I(int(r.self.Key())), Address: labtrace.Address{Asset: "native/lunar"}, Node: "lunarBloom"})()
		}
		r.LunarBloom()
	}
	r.addBloomGadget(a)

	bloomEvent := event.OnBloom
	if lunarBloomEnabled {
		bloomEvent = event.OnLunarBloom
	}

	r.core.Events.Emit(bloomEvent, r.self, a)
}

func (r *Reactable) addBloomGadget(a *info.AttackEvent) {
	r.core.Tasks.Add(func() {
		t := dendrocore.New(r.core, r.self.Shape(), a)
		r.core.Combat.AddGadget(t)
		r.core.Log.NewEvent(
			"dendro core spawned",
			glog.LogElementEvent,
			a.Info.ActorIndex,
		).
			Write("src", t.Src()).
			Write("expiry", r.core.F+t.Duration).
			Write("core_id", t.Key()).Write("ability", a.Info.Abil).Write("target", r.self.Key())
		r.core.Events.Emit(event.OnDendroCore, t, a)
		t.RecordBirth(int(r.self.Key()))
	}, r.core.Elements.Frames("core", "spawn", dendrocore.Delay))
}
