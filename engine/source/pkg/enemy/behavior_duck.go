// RotationLab extension. AGPL-3.0-or-later.
package enemy

import "github.com/genshinsim/gcsim/pkg/core/attributes"

// The encounter assigns the boss slot 0 and the five devices slots 1..5.
// Slots are already known at bind time, before encounter.idx is initialized.
func duckling(e *Enemy, slot int) bool {
	return slot > 0 && e.lab != nil && e.lab.Rule == "duck"
}

func duckShot(m *BehaviorMove) bool {
	return m.Gate == "mechanism" && m.Shape == "shot" && m.Element == attributes.Electro
}

// The boss ticks before its devices. Permit up to three independent shots
// on this frame only. Rotate the first slot so recurring charges use all
// surviving devices without consuming a roll from the player's RNG.
func (b *behaviorState) orderVolley(e *Enemy) {
	c := e.Core
	n := min(devices, c.Combat.EnemyCount()-1)
	start := b.party.nextDuck
	for i, sent := 0, 0; i < n && sent < 3; i++ {
		slot := 1 + (start+i)%n
		t, ok := c.Combat.Enemy(slot).(*Enemy)
		if !ok || !duckling(t, slot) || t.behavior == nil || t.behavior.party != b.party || !t.behavior.readyToShoot(t) {
			continue
		}
		t.behavior.volleyAt = c.F
		b.party.nextDuck = slot % n
		sent++
	}
}

func (b *behaviorState) readyToShoot(e *Enemy) bool {
	if b.ready {
		if !b.canStart(e) || b.last == e.Core.F {
			return false
		}
	} else if b.profile.Delay > 0 || b.disabled(e) != "" {
		return false
	}
	dist := e.Pos().Distance(e.Core.Combat.Player().Pos())
	for i := range b.profile.Moves {
		m := &b.profile.Moves[i]
		if duckShot(m) && b.cool[i] <= e.Core.F && dist >= m.Min-walkTolerance && dist <= min(m.Max, b.profile.Sight)+walkTolerance {
			return true
		}
	}
	return false
}
