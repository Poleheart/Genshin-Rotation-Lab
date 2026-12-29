// RotationLab extension. AGPL-3.0-or-later.
package avatar

import (
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

type incomingBody interface {
	info.Reactable
	SpendIncomingAura(info.ReactionModKey, info.Durability)
}

// Resolve against the character struck, never a team-wide aura. Calling
// TryOverload/TryAddEC here would attribute the attack to this character,
// borrow their level/EM and launch an outgoing attack against the enemies.
func (p *Player) hostileContact(atk *info.AttackEvent, who int) {
	p.splitAuras()
	body, ok := p.memberAuras[who].(incomingBody)
	if !ok {
		return
	}
	x := atk.Hostile.Element
	el := atk.Info.Element
	units := info.Durability(x.Units * 25)
	if units <= info.ZeroDur || selfAuraKey(el) == info.ReactionModKeyInvalid {
		return
	}
	apply := func() {
		// Skip the normal application pass on the receiver's allies. Only
		// the struck actor gets the new aura, with the native external tax.
		hit := info.AttackEvent{Info: info.AttackInfo{Element: el, Durability: units, FromEnemy: true, ActorIndex: who, SourceIsSim: true}}
		body.AttachOrRefill(&hit)
		x.Applied = float64(body.GetAuraDurability(selfAuraKey(el))) / 25
	}
	try := func(prior a.Element, name string, consume, amp float64) bool {
		key := selfAuraKey(prior)
		before := body.GetAuraDurability(key)
		if before <= info.ZeroDur {
			return false
		}
		x.Prior, x.Before, x.Name = prior.String(), float64(before)/25, name
		if consume > 0 {
			body.SpendIncomingAura(key, units*info.Durability(consume))
		}
		x.After = float64(body.GetAuraDurability(key)) / 25
		if amp > 0 {
			x.Amplify = amp
			atk.Info.Amped = true
			atk.Info.AmpMult = amp
			atk.Info.AmpType = info.ReactionTypeMelt
			if name == "蒸发" {
				atk.Info.AmpType = info.ReactionTypeVaporize
			}
		}
		if name == "超导" {
			p.superconductUntil[who] = p.Core.F + 720
		}
		if name == "感电" {
			apply()
		}
		return true
	}
	// A single direct hit consumes one compatible body aura. Charged pulses
	// consume both gauges later on their own per-recipient clock.
	switch el {
	case a.Pyro:
		if try(a.Hydro, "蒸发", .5, 1.5) || try(a.Cryo, "融化", 2, 2) || try(a.Electro, "超载", 1, 0) {
			return
		}
	case a.Hydro:
		if try(a.Pyro, "蒸发", 2, 2) || try(a.Cryo, "冻结", 1, 0) || try(a.Electro, "感电", 0, 0) {
			return
		}
	case a.Cryo:
		if try(a.Pyro, "融化", .5, 1.5) || try(a.Hydro, "冻结", 1, 0) || try(a.Electro, "超导", 1, 0) {
			return
		}
	case a.Electro:
		if try(a.Pyro, "超载", 1, 0) || try(a.Cryo, "超导", 1, 0) || try(a.Hydro, "感电", 0, 0) {
			return
		}
	}
	apply()
}

// Charged pulses stop when either aura has been cleared or the affected
// character leaves the field. No outstanding pulse jumps to the next actor.
func (p *Player) IncomingCharged(who int, spend bool, report *info.HostileElement) bool {
	if p.Core.Player.Active() != who || who < 0 || who >= len(p.memberAuras) {
		return false
	}
	body, ok := p.memberAuras[who].(incomingBody)
	if !ok || body.GetAuraDurability(info.ReactionModKeyHydro) <= info.ZeroDur ||
		body.GetAuraDurability(info.ReactionModKeyElectro) <= info.ZeroDur {
		return false
	}
	if spend {
		body.SpendIncomingAura(info.ReactionModKeyHydro, 10)
		body.SpendIncomingAura(info.ReactionModKeyElectro, 10)
		if report != nil {
			prior, current := info.ReactionModKeyHydro, info.ReactionModKeyElectro
			if report.Prior == a.Electro.String() {
				prior, current = current, prior
			}
			report.After = float64(body.GetAuraDurability(prior)) / 25
			report.Applied = float64(body.GetAuraDurability(current)) / 25
		}
	}
	return true
}
