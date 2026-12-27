package dahlia

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

type shd struct {
	*shield.Tmpl
	c        *char
	deadline int
}

// Report the current hitlag-adjusted expiry instead of the sentinel -1.
// Removal is still queued by the character and becomes final on the next frame.
func (s *shd) Expiry() int {
	if s.Expires >= 0 {
		return s.Expires
	}
	return s.c.Core.F + max(0, s.deadline-s.c.EndFrameClock())
}

func (c *char) genShield() {
	c.shield = &shd{
		Tmpl: &shield.Tmpl{
			ActorIndex: c.Index(),
			Target:     -1,
			Src:        c.Core.F,
			Name:       "Radiant Psalter (Shield)",
			ShieldType: shield.DahliaBurst,
			HP:         c.shieldHP(),
			Ele:        attributes.Hydro,
			Expires:    -1, // QueueCharTask in Burst handles cuz hitlag affected
		},
		c:        c,
		deadline: c.EndFrameClock() + c.StatusDuration(burstFavonianFavor) + 1,
	}

	c.Core.Player.Shields.Add(c.shield)
}

func (c *char) removeShield() {
	if !c.hasShield() || c.shield == nil {
		return
	}

	c.shield.Expires = c.Core.F + 1 // +1f to be sure
	c.shield = nil
}

// If shield is broken and there are Benison stacks, create shield (after some delay)
func (s *shd) OnDamage(dmg float64, ele attributes.Element, bonus float64) (float64, bool) {
	taken, ok := s.Tmpl.OnDamage(dmg, ele, bonus)

	if !ok {
		s.c.tryRegenShield(burstShieldRegenerated)
	}
	return taken, ok
}

func (c *char) hasShield() bool {
	return c.Core.Player.Shields.Get(shield.DahliaBurst) != nil
}

func (c *char) shieldHP() float64 {
	return burstShieldPP[c.TalentLvlBurst()]*c.MaxHP() + burstShieldFlat[c.TalentLvlBurst()]
}

func (c *char) tryRegenShield(delay int) {
	// Breaking a shield schedules a replacement. A further Benison
	// earned during that window cannot reserve a second replacement.
	if c.regenPending || c.currentBenisonStacks <= 0 || c.StatusDuration(burstFavonianFavor) <= delay {
		return
	}
	round := c.favorRound
	c.regenPending = true
	c.Core.Tasks.Add(func() {
		if round != c.favorRound {
			return
		}
		c.regenPending = false
		if c.currentBenisonStacks <= 0 || c.hasShield() || !c.StatusIsActive(burstFavonianFavor) {
			return
		}
		c.currentBenisonStacks--
		c.genShield()
		c.c2()
	}, delay)
}
