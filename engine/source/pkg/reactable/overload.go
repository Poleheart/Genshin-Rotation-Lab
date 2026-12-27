package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (r *Reactable) TryOverload(a *info.AttackEvent) bool {
	if a.Info.Durability < info.ZeroDur {
		return false
	}
	var consumed info.Durability
	switch a.Info.Element {
	case attributes.Electro:
		// must have pyro; pyro cant coexist (for now) so ok to ignore count?
		if r.GetAuraDurability(info.ReactionModKeyPyro) < info.ZeroDur && r.GetAuraDurability(info.ReactionModKeyBurning) < info.ZeroDur {
			return false
		}
		// reduce; either gone or left; don't care how much actually reacted
		consumed = r.reduce(attributes.Pyro, a.Info.Durability, 1)
		r.burningCheck()
	case attributes.Pyro:
		// must have electro; gotta be careful with ec?
		if r.GetAuraDurability(info.ReactionModKeyElectro) < info.ZeroDur {
			return false
		}
		consumed = r.reduce(attributes.Electro, a.Info.Durability, 1)
	default:
		// should be here
		return false
	}
	a.Info.Durability -= consumed
	a.Info.Durability = max(a.Info.Durability, 0)
	a.Reacted = true

	// trigger event before attack is queued. this gives time for other actions to modify it
	r.core.Events.Emit(event.OnOverload, r.self, a)
	r.queueOverload(a, 2.75)
	return true
}

func (r *Reactable) queueOverload(a *info.AttackEvent, power float64) {
	// 0.1s gcd on overload attack
	if r.overloadGCD == -1 || r.core.F >= r.overloadGCD {
		r.overloadGCD = r.core.F + r.core.Elements.Frames("overload", "icd", 6)
		// trigger an overload attack
		atk := info.AttackInfo{
			ActorIndex:       a.Info.ActorIndex,
			DamageSrc:        r.self.Key(),
			Abil:             string(info.ReactionTypeOverload),
			AttackTag:        attacks.AttackTagOverloadDamage,
			ICDTag:           attacks.ICDTagOverloadDamage,
			ICDGroup:         attacks.ICDGroupReactionB,
			StrikeType:       attacks.StrikeTypeBlunt,
			PoiseDMG:         r.core.Elements.Param("overload", "poise", 90),
			Element:          attributes.Pyro,
			IgnoreDefPercent: 1,
		}
		char := r.core.Player.ByIndex(a.Info.ActorIndex)
		em := char.Stat(attributes.EM)
		flatdmg, snap := r.core.TransformDamage(char, atk, em, r.self.Key())
		atk.FlatDmg = power * flatdmg
		r.core.QueueAttackWithSnap(atk, snap, combat.NewCircleHitOnTarget(r.self, nil, r.core.Elements.Param("overload", "radius", 3)), r.core.Elements.Frames("overload", "delay", 1))
	}
}
