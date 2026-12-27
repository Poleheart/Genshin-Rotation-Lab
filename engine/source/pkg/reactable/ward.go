package reactable

import "github.com/genshinsim/gcsim/pkg/core/info"

// LendWardAura provides a floor only while resolving one incoming attack.
// A shield must neither consume a party slot permanently nor erase a larger
// aura contributed by a character. Charge depletion is accounted separately.
func (r *Reactable) LendWardAura(mod info.ReactionModKey, amount info.Durability) func() {
	if amount <= info.ZeroDur || r.GetAuraDurability(mod) >= amount {
		return nil
	}
	prev := r.Durability[mod][0]
	decay := r.DecayRate[mod]
	r.Durability[mod][0] = amount
	r.live |= 1 << mod
	return func() {
		now := r.Durability[mod][0]
		if now <= amount {
			r.Durability[mod][0] = max(0, prev-(amount-now))
		}
		if r.GetAuraDurability(mod) <= info.ZeroDur {
			r.live &^= 1 << mod
			r.DecayRate[mod] = 0
		} else if r.DecayRate[mod] == 0 {
			r.DecayRate[mod] = decay
		}
	}
}
