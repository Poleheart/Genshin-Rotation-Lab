// RotationLab extension. AGPL-3.0-or-later.
package enemy

import "github.com/genshinsim/gcsim/pkg/core/info"

// A timed encounter keeps defeated slots for statistics and paired revivals.
// Reject them before the contact callback spends a hit, not just inside
// HandleAttack after ordinal and normal-hit bookkeeping have already begun.
func (e *Enemy) AttackWillLand(pattern info.AttackPattern) (bool, string) {
	if e.lab != nil && e.lab.dead {
		return false, "target dead"
	}
	return e.Target.AttackWillLand(pattern)
}
