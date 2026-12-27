package character

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// SkillDistance distinguishes omitted estimates from an explicitly stationary
// cast. The UI declares limits too, but text rotations bypass the editor.
func (c *Character) SkillDistance(p map[string]int, key string, fallback, maxCM int) float64 {
	cm, ok := p[key]
	if !ok {
		cm = fallback
	}
	return float64(min(max(0, cm), maxCM)) / 100
}

// Rush starts a straight, speed-scaled segment. A negative contact radius
// means the caster can pass through enemies. Touching never deals damage by
// itself. The ability supplies its own hit time, range and particle callbacks.
func (c *Character) Rush(p map[string]int, meters float64, delay, frames int, contact float64) *core.SkillPath {
	return c.AimedRush(p, meters, delay, frames, contact, 0)
}

// AimedRush rotates the horizontal projection clockwise for a positive angle.
func (c *Character) AimedRush(p map[string]int, meters float64, delay, frames int, contact float64, degrees int) *core.SkillPath {
	if meters == 0 {
		return nil
	}
	return c.Core.TravelBySkill(c.Index(), core.SkillTravel{
		Delta: c.Core.Combat.Player().Direction().Scale(meters * c.MovementScale()),
		Angle: float64(min(180, max(-180, degrees))), Delay: delay, Frames: frames, Stop: contact >= 0, Radius: max(0, contact),
		Report: !info.HasMovementOverride(p),
	})
}

// SweepLength controls only the damage volume. Reported and simulated
// travel never implicitly extend the damage beyond this length.
func (c *Character) SweepLength(p map[string]int, fallback int) float64 {
	return max(0.01, c.SkillDistance(p, "reach_cm", fallback, 2000))
}

// QueueArrivalHit matches the blueprint "ownerImpact" center. Only the pose
// is sampled on impact. Preserve the cast frame and any already captured stats.
func (c *Character) QueueArrivalHit(ai info.AttackInfo, saved *info.Snapshot, frames int, area func(info.Target) info.AttackPattern, callbacks ...info.AttackCBFunc) {
	pattern := area(c.Core.Combat.Player())
	pattern.AtImpact = area
	if saved != nil {
		c.Core.QueueAttackWithSnap(ai, *saved, pattern, frames, callbacks...)
		return
	}
	c.Core.QueueAttack(ai, pattern, frames, frames, callbacks...)
}
