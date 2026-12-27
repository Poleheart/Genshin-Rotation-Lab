package venti

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// C1:
// Fires 2 additional arrows per Aimed Shot, each dealing 33% of the original arrow's DMG.
func (c *char) c1(ai info.AttackInfo, hitmark, travel int) {
	ai.Abil += " (C1)"
	ai.Mult /= 3.0
	for range 2 {
		c.Core.QueueAttack(
			ai,
			combat.NewBoxHit(
				c.Core.Combat.Player(),
				c.Core.Combat.PrimaryTarget(),
				info.Point{Y: -0.5},
				0.1,
				1,
			),
			hitmark,
			hitmark+travel,
		)
	}
}

// C2:
// Skyward Sonnet decreases opponents' Anemo RES and Physical RES by 12% for 10s.
// Opponents launched by Skyward Sonnet suffer an additional 12% Anemo RES and Physical RES decrease while airborne.
// Elevation is supplied per cast. A fixed target cannot be launched.
// The enhanced constellation replaces both parts with one 24% decrease.
func (c *char) makeC2CB(airborne int) info.AttackCBFunc {
	airborne = min(max(airborne, 0), 600)
	return func(a info.AttackCB) {
		if c.Base.Cons < 2 {
			return
		}
		e, ok := a.Target.(*enemy.Enemy)
		if !ok {
			return
		}

		shred := -0.12
		if c.IsHexerei {
			shred = -0.24
		}
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag("venti-c2-anemo", 600),
			Ele:   attributes.Anemo,
			Value: shred,
		})
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag("venti-c2-phys", 600),
			Ele:   attributes.Physical,
			Value: shred,
		})
		if c.IsHexerei || airborne == 0 || combat.PullWeight(e) <= 0 {
			return
		}
		e.AddResistMod(info.ResistMod{
			Base: modifier.NewBase("venti-c2-lift-anemo", airborne),
			Ele:  attributes.Anemo, Value: -.12,
		})
		e.AddResistMod(info.ResistMod{
			Base: modifier.NewBase("venti-c2-lift-physical", airborne),
			Ele:  attributes.Physical, Value: -.12,
		})
	}
}

// C4:
// When Venti picks up an Elemental Orb or Particle, he receives a 25% Anemo DMG Bonus for 10s.
func (c *char) c4() {
	c.c4bonus = make([]float64, attributes.EndStatType)
	c.c4bonus[attributes.AnemoP] = 0.25
	c.Core.Events.Subscribe(event.OnParticleReceived, func(args ...any) {
		// only trigger if Venti catches the particle
		if c.IsHexerei || c.Core.Player.Active() != c.Index() {
			return
		}
		// apply C4 to Venti
		c.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag("venti-c4", 600),
			AffectedStat: attributes.AnemoP,
			Amount: func() []float64 {
				return c.c4bonus
			},
		})
	}, "venti-c4")
}

// C6:
// Targets who take DMG from Wind's Grand Ode have their Anemo RES decreased by 20%.
// If an Elemental Absorption occurred, then their RES towards the corresponding Element is also decreased by 20%.
func (c *char) c6(ele attributes.Element) func(a info.AttackCB) {
	return func(a info.AttackCB) {
		e, ok := a.Target.(*enemy.Enemy)
		if !ok {
			return
		}
		if c.IsHexerei {
			e.AddStatus(criticalKey, 600, true)
		}
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag("venti-c6-"+ele.String(), 600),
			Ele:   ele,
			Value: -0.20,
		})
	}
}
