// RotationLab extension. AGPL-3.0-or-later.
package reactable

import "github.com/genshinsim/gcsim/pkg/core/info"

// Incoming attacks consume the actual gauge on the recipient. In particular
// do not re-apply the remainder as a new self-infusion: that would reset its
// decay and incorrectly notify listeners of another application.
func (r *Reactable) SpendIncomingAura(key info.ReactionModKey, amount info.Durability) {
	if amount > 0 && r.GetAuraDurability(key) > info.ZeroDur {
		r.reduceMod(key, amount)
	}
}
