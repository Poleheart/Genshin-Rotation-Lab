// RotationLab. AGPL-3.0-or-later.
package labextra

import (
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	strategy = "lohen-strategy"
	rideHigh = "lohen-rank"
	blade    = "lohen-blade"
	refund   = "lohen-refund"
)

type lohenState struct {
	joy, joyReady, rankReady, bladeReady, stretchReady, particleReady int
	contestReady                                                      map[int]int
	stretch                                                           bool
}

func (c *model) maxSlashes() int {
	if c.Base.Cons >= 6 {
		return 5
	}
	return 3
}
func (c *model) contestCap() int {
	if c.Base.Cons >= 1 {
		return 300
	}
	return 100
}
func (c *model) contest(override int) int {
	if override > 0 {
		return min(override, c.contestCap())
	}
	if !c.StatusIsActive(strategy) {
		return 0
	}
	return c.points
}
func (c *model) stratagemResources() map[string]float64 {
	joy, stage := 0, 0
	if c.StatusIsActive(strategy) {
		joy, stage = c.joy, c.stage
	}
	return map[string]float64{"欢悦": float64(joy), "争胜": float64(c.contest(0)), "已接续段数": float64(stage), "奇谋剩余帧": float64(max(0, c.StatusDuration(strategy))), "乘兴剩余帧": float64(max(0, c.StatusDuration(rideHigh)))}
}
func partyStat(w *character.CharWrapper, key string, stat a.Stat, value float64, duration int) {
	m := make([]float64, a.EndStatType)
	m[stat] = value
	w.AddStatMod(character.StatMod{Base: modifier.NewBaseWithHitlag(key, duration), AffectedStat: stat, Amount: func() []float64 { return m }})
}
func (c *model) initStratagem() {
	c.contestReady = map[int]int{}
	c.Core.Player.AddPoiseMod(c.Index(), strategy, func() float64 {
		if c.StatusIsActive(strategy) {
			return .5
		}
		return 0
	})
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
		if args[0].(int) == c.Index() {
			c.DeleteStatus(strategy)
			c.joy, c.points, c.stage, c.stretch = 0, 0, 0, false
		}
	}, "lohen-exit")
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		if !c.StatusIsActive(strategy) {
			return
		}
		i := args[1].(*info.AttackEvent).Info.ActorIndex
		dmg := args[2].(float64)
		if i < 0 || i >= len(c.Core.Player.Chars()) || i == c.Index() || c.Core.F < c.contestReady[i] || dmg <= 0 {
			return
		}
		c.contestReady[i] = c.Core.F + 6
		base := c.NonExtraStat(a.BaseATK)
		delta := 1
		if dmg >= 10*base {
			delta = 20
		}
		if c.Base.Ascension >= 1 && dmg >= 30*base {
			delta += 60
		}
		if c.Base.Cons >= 1 {
			delta *= 5
		}
		c.points = min(c.contestCap(), c.points+delta)
	}, "lohen-contest")
	if c.Base.Ascension < 4 {
		return
	}
	for ev := event.ReactionEventStartDelim + 1; ev < event.ReactionEventEndDelim; ev++ {
		els := info.ReactionBonusElements(ev)
		if els[0] != a.Cryo && els[1] != a.Cryo {
			continue
		}
		c.Core.Events.Subscribe(ev, func(args ...any) {
			if !c.StatusIsActive(strategy) {
				return
			}
			for _, v := range args {
				at, ok := v.(*info.AttackEvent)
				if !ok || at == nil {
					continue
				}
				i := at.Info.ActorIndex
				if i < 0 || i >= len(c.Core.Player.Chars()) || i == c.Index() {
					return
				}
				for _, u := range []*character.CharWrapper{c.Core.Player.Chars()[c.Index()], c.Core.Player.Chars()[i]} {
					partyStat(u, "lohen-a4", a.ATKP, .15, 480)
				}
				return
			}
		}, "lohen-ice")
	}
}
func (c *model) enterStrategy() {
	c.joy, c.points, c.stretch = 0, 0, false
	c.AddStatus(strategy, int(c.value(1, 12)*60), true)
	if c.Core.F >= c.rankReady {
		c.rankReady = c.Core.F + 1080
		duration := 540
		for _, u := range c.Core.Player.Chars() {
			if u.Index() != c.Index() && max(u.TalentLvlAttack(), u.TalentLvlSkill(), u.TalentLvlBurst()) >= c.TalentLvlSkill() {
				duration += 360
				break
			}
		}
		c.AddStatus(rideHigh, duration, false)
	}
	if c.Base.Cons >= 4 {
		if c.Energy < c.EnergyMax {
			c.AddEnergy("lohen-c4", 15)
		} else {
			c.AddStatus(refund, 900, false)
		}
	}
}
func (c *model) stratagemNormal(cb info.AttackCB) {
	if cb.Target.Type() != info.TargettableEnemy || !c.StatusIsActive(strategy) {
		return
	}
	if c.Core.F >= c.particleReady {
		c.particleReady = c.Core.F + 120
		c.Core.QueueParticle(c.id, 1, c.el, c.ParticleDelay)
	}
	if c.Core.F >= c.joyReady && c.stage < c.maxSlashes() {
		c.joyReady = c.Core.F + 6
		row := 13
		if cb.AttackEvent.Info.AttackTag == t.AttackTagExtra {
			row = 14
		}
		c.joy = min(100, c.joy+int(c.value(1, row)))
	}
	if c.StatusDuration(blade) > 0 {
		c.DeleteStatus(blade)
		c.hit("破邪之刃", t.AttackTagNone, a.Cryo, 5, 0, 0)
		for _, u := range c.Core.Player.Chars() {
			if u.Index() != c.Index() {
				partyStat(u, "lohen-c2", a.EM, 200, 480)
			}
		}
	}
}
func (c *model) stratagemSpend(skill bool, amount int) {
	if c.IsHexerei && c.Core.Player.GetHexereiCount() >= 2 && amount*2 >= c.contestCap() {
		values := make([]float64, a.EndStatType)
		values[a.DmgP] = .4
		c.AddAttackMod(character.AttackMod{Base: modifier.NewBaseWithHitlag("lohen-hexerei", 360),
			Amount: func(at *info.AttackEvent, _ info.Target) []float64 {
				if at.Info.AttackTag == t.AttackTagNormal || at.Info.AttackTag == t.AttackTagExtra {
					return values
				}
				return nil
			}})
	}
	if c.StatusIsActive(strategy) {
		if c.Base.Cons >= 2 && c.Core.F >= c.bladeReady {
			c.bladeReady = c.Core.F + 240
			c.AddStatus(blade, 240, false)
		}
		if c.Base.Cons >= 6 {
			if skill && c.stretch && c.Core.F >= c.stretchReady {
				c.ExtendStatus(strategy, 75)
				c.stretchReady = c.Core.F + 420
			}
			c.stretch = true
			c.joy = 100
			return
		}
	}
	if skill {
		c.joy = 0
	}
	c.points = 0
}
func (c *model) iceCut(skill bool, mult float64, empowered bool, cb info.AttackCBFunc) {
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: "元素爆发", AttackTag: t.AttackTagElementalBurst, ICDTag: t.ICDTagElementalBurst,
		ICDGroup: t.ICDGroupDefault, StrikeType: t.StrikeTypeDefault, Element: a.Cryo, Durability: 25, IgnoreInfusion: true, Mult: mult}
	if skill {
		ai.Abil, ai.AttackTag, ai.ICDTag = "镂骨彻心", t.AttackTagElementalArt, t.ICDTagElementalArt
	}
	snap := c.Snapshot(&ai)
	if empowered && c.Base.Cons >= 6 {
		snap.Stats[a.CD] += 1.75
	}
	c.Core.QueueAttackWithSnap(ai, snap, combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 2.5), 0, cb)
}
func (c *model) slash(override int) {
	// Commit once on the first enemy hit, irrespective of target count.
	locked, amount := false, 0
	for i := range 4 {
		c.Core.Tasks.Add(func() {
			if !locked {
				amount = c.contest(override)
			}
			mult := c.value(1, 17) * (1 + float64(amount)*c.value(1, 18))
			c.iceCut(true, mult, true, func(cb info.AttackCB) {
				if !locked && cb.Target.Type() == info.TargettableEnemy {
					locked = true
					c.stratagemSpend(true, amount)
				}
			})
		}, 12+i*6)
	}
}
func (c *model) verdict(override int) {
	active := c.StatusIsActive(strategy)
	if active {
		c.ExtendStatus(strategy, 99)
		if c.Base.Cons >= 4 {
			c.points = c.contestCap()
			override = 0
		}
	}
	amount := c.contest(override)
	c.stratagemSpend(false, amount)
	if c.StatusDuration(refund) > 0 {
		c.DeleteStatus(refund)
		c.Core.Tasks.Add(func() { c.AddEnergy("lohen-c4", 15) }, 6)
	}
	mult := c.value(2, 1) * (1 + float64(amount)*c.value(2, 2))
	for i := range 6 {
		c.Core.Tasks.Add(func() { c.iceCut(false, mult, active, nil) }, 45+i*6)
	}
}
