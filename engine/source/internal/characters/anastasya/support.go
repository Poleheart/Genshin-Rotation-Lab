package anastasya

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"math/bits"
)

func (c *char) receiveBlessing(held bool) {
	now := c.Core.F
	if c.learned() {
		c.medalEnd = now + 1200
	}
	if c.Base.Cons >= 2 {
		if held {
			c.ownBoostUntil = now + 900
		} else {
			c.teamCritUntil = now + 1800
		}
	}
	if c.Base.Cons >= 6 && now >= c.c6Ready {
		c.c6Ready = now + 900
		if held {
			c.c6SelfEnd = now + 1800
			c.c6Glory = true
		} else {
			c.c6TeamEnd = now + 1800
			c.c6Love = true
		}
	}
}

// Match the ownership of 荣勋, including the eight seconds after unlocking.
// Transfer the original medals, including the issuer's C1 attribute. A Cryo
// recipient can receive both ATK and EM from a mixed party. The two counts
// always add up to the number of medals providing CRIT DMG.
func (c *char) medals(i int, cryoMask uint8) (cold, other float64) {
	if !c.flag(c.medalEnd) {
		return 0, 0
	}
	count := len(c.Core.Player.Chars())
	if c.fullMedalShot && i == c.Index() {
		cold = float64(bits.OnesCount8(cryoMask))
		return cold, float64(count) - cold
	}
	sharing := c.flag(c.sharedUntil)
	donor := c.grants&(1<<i) != 0
	if sharing && donor && c.Base.Cons < 1 {
		return 0, 0
	}
	if cryoMask&(1<<i) != 0 {
		cold = 1
	} else {
		other = 1
	}
	if sharing && !donor {
		grants := uint8(c.grants)
		share := 1.0 / float64(max(1, count-bits.OnesCount8(grants)))
		if !c.wasGlory && c.Base.Cons >= 1 {
			share *= 3
		}
		cold += share * float64(bits.OnesCount8(grants&cryoMask))
		other += share * float64(bits.OnesCount8(grants&^cryoMask))
	}
	return cold, other
}
func (c *char) installSupport() {
	var cryoMask uint8
	for i, u := range c.Core.Player.Chars() {
		if u.Base.Element == attributes.Cryo {
			cryoMask |= 1 << i
		}
	}
	for i, unit := range c.Core.Player.Chars() {
		if c.learned() {
			bonus := make([]float64, attributes.EndStatType)
			unit.AddStatMod(character.StatMod{Base: modifier.NewBase("anastasya-medal", -1), AffectedStat: attributes.NoStat, Amount: func() []float64 {
				cold, other := c.medals(i, cryoMask)
				if cold+other == 0 {
					return nil
				}
				if c.Base.Cons >= 4 {
					cold *= 1.3
					other *= 1.3
				}
				bonus[attributes.CD] = .12 * (cold + other)
				if c.Base.Cons >= 1 {
					bonus[attributes.ATKP] = .15 * cold
					bonus[attributes.EM] = 60 * other
				}
				return bonus
			}})
		}
		unit.AddReactBonusMod(character.ReactBonusMod{Base: modifier.NewBase("anastasya-new-world", -1), Amount: func(ai info.AttackInfo) float64 {
			if c.flag(c.loveUntil) && ai.AttackTag.IsStellar() {
				return newWorldBonus[c.TalentLvlBurst()]
			}
			return 0
		}})
	}
	if c.Base.Cons < 2 {
		return
	}
	apply := func(a *info.AttackEvent) {
		a.Info.Elevation += .05
		if c.flag(c.teamCritUntil) {
			a.Snapshot.Stats[attributes.CD] += .50
		}
		if c.flag(c.c6TeamEnd) {
			a.Info.Elevation += .10
		}
		if c.flag(c.c6SelfEnd) && a.Info.ActorIndex == c.Index() {
			a.Info.Elevation += .20
		}
	}
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		h := args[1].(*info.AttackEvent)
		if h.Info.AttackTag.IsStellarDirect() {
			apply(h)
		}
	}, "anastasya-crit")
	c.Core.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
		h := args[1].(*info.AttackEvent)
		if h.Info.AttackTag.IsStellarReact() {
			apply(h)
		}
	}, "anastasya-crit")
}
