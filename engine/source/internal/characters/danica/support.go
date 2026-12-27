package danica

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	electroShred = "danica-electro-shred"
	cryoShred    = "danica-cryo-shred"
	extraShred   = "danica-radiant-shred"
)

func (c *char) clearResistance() {
	if c.Base.Ascension < 1 {
		return
	}
	for _, target := range c.Core.Combat.Enemies() {
		if e, ok := target.(info.Enemy); ok {
			e.DeleteResistMod(electroShred)
			e.DeleteResistMod(cryoShred)
			e.DeleteResistMod(extraShred)
		}
	}
}

// Refresh at contact, including on a field transition between hits.
func (c *char) resistance(e info.Enemy) {
	nearby := e.IsWithinArea(c.circle(10))
	bright := nearby && c.radiant()
	set := func(key string, ele attributes.Element, amount float64, on bool) {
		if on == e.ResistModIsActive(key) {
			return
		}
		if !on {
			e.DeleteResistMod(key)
			return
		}
		e.AddResistMod(info.ResistMod{Base: modifier.NewBase(key, c.anchorEnd-c.Core.F), Ele: ele, Value: -amount})
	}
	set(electroShred, attributes.Electro, .15, nearby)
	set(extraShred, attributes.Electro, .15, bright)
	set(cryoShred, attributes.Cryo, .30, bright)
}
func (c *char) installPassives() {
	if c.Base.Ascension >= 4 {
		stats := make([]float64, attributes.EndStatType)
		c.AddStatMod(character.StatMod{Base: modifier.NewBase("danica-servant", -1), AffectedStat: attributes.NoStat, Amount: func() []float64 {
			stats[attributes.ATKP], stats[attributes.AtkSpd] = 0, 0
			switch c.mode {
			case protector:
				stats[attributes.ATKP] = .2
			case cleaner:
				stats[attributes.AtkSpd] = .2 * float64(min(c.sweeps, 3))
			default:
				return nil
			}
			return stats
		}})
	}
	for i, u := range c.Core.Player.Chars() {
		stats := make([]float64, attributes.EndStatType)
		u.AddStatMod(character.StatMod{Base: modifier.NewBase("danica-protection", -1), AffectedStat: attributes.ATK, Extra: true, Amount: func() []float64 {
			if c.mode != protector || !c.live(c.burstEnd) {
				return nil
			}
			stats[attributes.ATK] = c.guardBonus
			if c.Base.Cons >= 1 {
				stats[attributes.ATK] *= 2
			}
			return stats
		}})
		u.AddReactBonusMod(character.ReactBonusMod{Base: modifier.NewBase("danica-conduct", -1), Amount: func(ai info.AttackInfo) float64 {
			if ai.AttackTag != attacks.AttackTagDirectStellarConduct {
				return 0
			}
			if c.mode == protector && c.Base.Cons >= 6 && i == c.Core.Player.Active() {
				return min(.4, c.TotalAtk()*.0001)
			}
			if c.mode == cleaner && c.live(c.burstEnd) && i == c.Index() && ai.Abil == sweepName {
				value := sweepBonus[c.TalentLvlBurst()]
				if c.Base.Cons >= 1 {
					value *= 2.2
				}
				return value
			}
			return 0
		}})
	}
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		if c.anchored() && c.Base.Ascension >= 1 {
			c.resistance(args[0].(info.Enemy))
		}
		if c.Base.Cons >= 2 {
			c.modifyConduct(args[1].(*info.AttackEvent))
		}
	}, "danica-conduct")
}
func (c *char) modifyConduct(h *info.AttackEvent) {
	if h.Info.AttackTag != attacks.AttackTagDirectStellarConduct {
		return
	}
	i := h.Info.ActorIndex
	if i < 0 || i >= len(c.songs) {
		return
	}
	if c.songs[i] > 0 {
		n, mult := 1, .8
		if c.mode == cleaner && i == c.Index() {
			n, mult = min(2, c.songs[i]), 5
		}
		c.songs[i] -= n
		c.Core.Player.ByIndex(i).SetTag("danica-song", c.songs[i])
		h.Info.FlatDmg += mult * c.TotalAtk()
	}
	if c.Base.Cons < 6 || !c.anchored() {
		return
	}
	h.Info.Elevation += .15
	if c.mode == cleaner && i == c.Index() && h.Info.Abil == sweepName {
		scale := min(4., c.TotalAtk()/500)
		h.Snapshot.Stats[attributes.CR] += .025 * scale
		h.Snapshot.Stats[attributes.CD] += .25 * scale
	}
}

func (c *char) tryFill() {
	if c.mode == cleaner && c.live(c.burstEnd) && !c.filled {
		c.filled = true
		c.points = 100
	}
}

// First visible Electro damage after the burst input in the C0 trial.
var burstMarks = []int{104, 114, 125, 137, 166}

func (c *char) Burst(p map[string]int) (action.Info, error) {
	if p["tutorial"] < 0 || p["tutorial"] > 1 {
		return action.Info{}, fmt.Errorf("达妮卡的教学切换参数 tutorial 只能为 0 或 1")
	}
	if p["tutorial"] == 1 {
		// The second training objective starts on input, before the first
		// hit. Only an explicit training replay resets her equipment-independent
		// state. Keep the actual enemy, its auras, the field and the original
		// damage calculation for all five hits.
		if !c.anchored() || c.mode != protector {
			return action.Info{}, fmt.Errorf("教学切换需要先进入女仆·御前护卫形态。普通战斗请留空 tutorial")
		}
		c.ActionLabel("净世卫仪 · 试用教学切换", "教学Q")
		c.destroy()
		c.burstEnd, c.guardReady, c.linkReady, c.particlesReady = 0, 0, 0, 0
		c.ResetActionCooldown(action.ActionSkill)
		c.ConsumeEnergy(7)
		c.Core.Tasks.Add(func() { c.AddEnergy("试用教学切换", c.EnergyMax) }, 7)
	} else {
		c.ConsumeEnergy(7)
		c.SetCD(action.ActionBurst, 18*60)
		if c.radiant() {
			// The conversion uses the unconverted ATK at cast time. Later buffs
			// must not change this grant or feed it back into the next cast.
			base := c.SelectStat(true, attributes.BaseATK, attributes.ATKP, attributes.ATK)
			level := c.TalentLvlBurst()
			c.guardBonus = min(guardTeamLimit[level], guardTeamRate[level]*base.TotalATK())
			c.burstEnd = c.Core.F + 20*60
			c.filled = false
			c.tryFill()
		}
	}
	r := c.TalentLvlBurst()
	for i, at := range burstMarks {
		c.Core.Tasks.Add(func() {
			mult, extra := burstMid[r], 0.
			switch i {
			case 0:
				mult, extra = burstFirst[r], burstFirstConduct[r]
			case 4:
				mult, extra = burstEnd[r], burstEndConduct[r]
			}
			regular := c.electro("净世卫仪", attacks.AttackTagElementalBurst, mult)
			// Only the first, third and fifth ordinary hits apply Electro.
			// They have independent application, including against a fresh
			// target. The two extra Stellar hits carry no gauge.
			if i%2 == 1 {
				regular.Durability = 0
			}
			c.Core.QueueAttack(regular, c.circle(6), 0, 0)
			if extra > 0 && c.radiant() {
				c.Core.QueueAttack(c.conduct("净世卫仪 · 星超导", extra), c.circle(6), 0, 0)
			}
		}, at)
	}
	// The remaining spear hits are independent of the on-field animation.
	if c.quick {
		return animation(action.BurstState, 104), nil
	}
	return animation(action.BurstState, 182), nil
}
