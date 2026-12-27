package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (r *Reactable) TryBurning(a *info.AttackEvent) bool {
	if a.Info.Durability < info.ZeroDur {
		return false
	}

	dendroDur := r.GetAuraDurability(info.ReactionModKeyDendro)

	// adding pyro or dendro just adds to durability
	switch a.Info.Element {
	case attributes.Pyro:
		// if there's no existing pyro/burning or dendro/quicken then do nothing
		if r.GetAuraDurability(info.ReactionModKeyDendro) < info.ZeroDur && r.GetAuraDurability(info.ReactionModKeyQuicken) < info.ZeroDur {
			return false
		}
		// add to pyro durability
		// r.attachOrRefillNormalEle(ModifierPyro, a.Info.Durability)
	case attributes.Dendro:
		// if there's no existing pyro/burning or dendro/quicken then do nothing
		if r.GetAuraDurability(info.ReactionModKeyPyro) < info.ZeroDur && r.GetAuraDurability(info.ReactionModKeyBurning) < info.ZeroDur {
			return false
		}
		dendroDur = max(dendroDur, a.Info.Durability*0.8)
		// add to dendro durability
		// r.attachOrRefillNormalEle(ModifierDendro, a.Info.Durability)
	default:
		return false
	}
	// a.Reacted = true

	return r.queueBurn(a, dendroDur, .25)
}

func (r *Reactable) queueBurn(a *info.AttackEvent, dendroDur info.Durability, power float64) bool {
	if r.GetAuraDurability(info.ReactionModKeyBurningFuel) < info.ZeroDur {
		r.attachBurningFuel(max(dendroDur, r.GetAuraDurability(info.ReactionModKeyQuicken)), 1, a.Info.ActorIndex)
		r.attachBurning(a.Info.ActorIndex)

		r.core.Events.Emit(event.OnBurning, r.self, a)
		r.calcBurningDmg(a, power)

		if r.burningTickSrc == -1 {
			r.burningTickSrc = r.core.F
			if t, ok := r.self.(Enemy); ok {
				// queue up burning ticks
				t.QueueEnemyTask(r.nextBurningTick(r.core.F, 1, t), r.core.Elements.Frames("burn", "interval", 15))
			}
		}
		return true
	}
	// overwrite burning fuel and recalc burning dmg
	if a.Info.Element == attributes.Dendro {
		r.attachBurningFuel(a.Info.Durability, info.Durability(r.core.Elements.Param("burn", "tax", .8)), a.Info.ActorIndex)
	}
	r.calcBurningDmg(a, power)

	return false
}

func (r *Reactable) attachBurningFuel(dur, mult info.Durability, src int) {
	// burning fuel always overwrites
	r.removeMod(info.ReactionModKeyBurningFuel)
	r.SetAuraDurability(info.ReactionModKeyBurningFuel, mult*dur, src)
	decayRate := mult * dur / (info.Durability(r.core.Elements.Param("burn", "slope", 6))*dur + info.Durability(r.core.Elements.Frames("burn", "base", 420)))
	decayRate = max(decayRate, info.Durability(r.core.Elements.Param("burn", "loss", 10)/60.))
	r.DecayRate[info.ReactionModKeyBurningFuel] = decayRate
}

func (r *Reactable) calcBurningDmg(a *info.AttackEvent, power float64) {
	atk := info.AttackInfo{
		ActorIndex:       a.Info.ActorIndex,
		DamageSrc:        r.self.Key(),
		Abil:             string(info.ReactionTypeBurning),
		AttackTag:        attacks.AttackTagBurningDamage,
		ICDTag:           attacks.ICDTagBurningDamage,
		ICDGroup:         attacks.ICDGroupBurning,
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Pyro,
		Durability:       info.Durability(r.core.Elements.Param("burn", "gauge", 25)),
		IgnoreDefPercent: 1,
	}
	char := r.core.Player.ByIndex(a.Info.ActorIndex)
	em := char.Stat(attributes.EM)
	flatdmg, snap := r.core.TransformDamage(char, atk, em, r.self.Key())
	atk.FlatDmg = power * flatdmg
	r.burningAtk = atk
	r.burningSnapshot = snap
}

func (r *Reactable) nextBurningTick(src, counter int, t Enemy) func() {
	return func() {
		if r.burningTickSrc != src {
			// source changed, do nothing
			return
		}
		// burning SHOULD be active still, since if not we would have
		// called cleanup and set source to -1
		if r.GetAuraDurability(info.ReactionModKeyBurningFuel) < info.ZeroDur || r.GetAuraDurability(info.ReactionModKeyBurning) < info.ZeroDur {
			return
		}
		// so burning is active, which means both auras must still have value > 0, so we can do dmg
		if counter != 9 {
			// skip the 9th tick because hyv spaghetti
			ai := r.burningAtk
			ap := combat.NewCircleHitOnTarget(r.self, nil, r.core.Elements.Param("burn", "radius", 1))
			r.core.QueueAttackWithSnap(
				ai,
				r.burningSnapshot,
				ap,
				0,
			)
			// self damage
			ai.Abil += info.SelfDamageSuffix
			ap.SkipTargets[info.TargettablePlayer] = false
			ap.SkipTargets[info.TargettableEnemy] = true
			ap.SkipTargets[info.TargettableGadget] = true
			r.core.QueueAttackWithSnap(
				ai,
				r.burningSnapshot,
				ap,
				0,
			)
		}
		counter++
		// queue up next tick
		t.QueueEnemyTask(r.nextBurningTick(src, counter, t), r.core.Elements.Frames("burn", "interval", 15))
	}
}

// burningCheck purges modifiers if burning no longer active
func (r *Reactable) burningCheck() {
	if r.GetAuraDurability(info.ReactionModKeyBurning) < info.ZeroDur && r.GetAuraDurability(info.ReactionModKeyBurningFuel) > info.ZeroDur {
		// no more burning ticks
		r.burningTickSrc = -1
		// remove burning fuel
		r.removeMod(info.ReactionModKeyBurningFuel)
	}
}
