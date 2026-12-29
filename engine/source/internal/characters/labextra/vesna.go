// RotationLab. AGPL-3.0-or-later.
package labextra

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

const (
	formation   = "vesna-formation"
	shiftWindow = "vesna-shift"
)

type vesnaState struct {
	banked, windReady int
	discipline        [6]int
	cursor            int
}

func (c *model) formations() int {
	if c.Base.Cons >= 1 {
		return 6
	}
	return 5
}
func (c *model) canWindSlash() bool {
	if c.StatusDuration(shiftWindow) > 0 {
		return true
	}
	return c.StatusIsActive(formation) && c.stage < c.formations() && (c.points >= 6 || (c.stage == 2 && c.Base.Cons >= 1))
}
func (c *model) disciplineStacks() int {
	count := 0
	for _, until := range c.discipline {
		if until > c.Core.F {
			count++
		}
	}
	return count
}
func (c *model) disciplineGain() {
	if c.Base.Ascension < 1 {
		return
	}
	c.discipline[c.cursor] = c.Core.F + 1200
	c.cursor = (c.cursor + 1) % 6
}
func (c *model) formationResources() map[string]float64 {
	remaining, step := c.banked, 0
	if c.StatusIsActive(formation) {
		remaining, step = c.points, c.stage
	}
	return map[string]float64{
		"剑气": float64(remaining / 6), "风翎进度": float64(remaining % 6), "整肃": float64(c.disciplineStacks()), "已接续段数": float64(step),
		"巡风列装剩余帧": float64(max(0, c.StatusDuration(formation))), "变移剩余帧": float64(max(0, c.StatusDuration(shiftWindow))),
	}
}
func (c *model) initFormation() {
	c.Core.Flags.Custom[reactable.StellarSwirlEnableKey] = 1
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
		if args[0].(int) == c.Index() {
			c.DeleteStatus(formation)
			c.points, c.stage = 0, 0
			c.discipline = [6]int{}
			c.cursor = 0
		}
	}, "vesna-swap")
	c.Core.Player.AddPoiseMod(c.Index(), formation, func() float64 {
		if c.StatusIsActive(formation) {
			return .5
		}
		return 0
	})
	// The bonus applies to each participant in a reaction, and to direct
	// Stellar Swirl. Re-evaluate ATK on each hit, including the C2 bonus.
	for _, ev := range []event.Event{event.OnEnemyHit, event.OnSpecialReactionAttack} {
		c.Core.Events.Subscribe(ev, func(args ...any) {
			ai := &args[1].(*info.AttackEvent).Info
			want := t.AttackTagDirectStellarSwirl
			if ev == event.OnSpecialReactionAttack {
				want = t.AttackTagReactionStellarSwirl
			}
			if ai.AttackTag != want {
				return
			}
			ai.BaseDmgBonus += min(c.TotalAtk()*.00007, .14)
			if c.Base.Cons >= 6 && ai.ActorIndex == c.Index() {
				ai.Elevation += .20
			}
		}, "vesna-stellar")
	}
	if c.Base.Cons >= 1 {
		c.AddReactBonusMod(character.ReactBonusMod{Base: modifier.NewBase("vesna-c1", -1), Amount: func(ai info.AttackInfo) float64 {
			if c.StatusIsActive(formation) && (ai.AttackTag == t.AttackTagDirectStellarSwirl || ai.AttackTag == t.AttackTagReactionStellarSwirl) {
				return .2
			}
			return 0
		}})
	}
	if c.Base.Ascension >= 4 {
		matched := 0
		for _, w := range c.Core.Player.Chars() {
			if w.Base.Element == a.Cryo || w.Base.Element == a.Anemo {
				matched++
			}
		}
		scale := 1.
		if c.Base.Cons >= 4 {
			scale = 3
		}
		bonus := make([]float64, a.EndStatType)
		bonus[a.ATKP] = float64(matched) * .06 * scale
		bonus[a.EM] = float64(len(c.Core.Player.Chars())-matched) * 25 * scale
		c.AddStatMod(character.StatMod{Base: modifier.NewBase("vesna-winter", -1), AffectedStat: a.NoStat,
			Amount: func() []float64 {
				if c.StatusIsActive(reactable.RadianceSwirlKey) {
					return bonus
				}
				return nil
			}})
	}
	if c.Base.Ascension >= 1 && c.Base.Cons >= 2 {
		full := make([]float64, a.EndStatType)
		full[a.ATKP] = .4
		c.AddStatMod(character.StatMod{Base: modifier.NewBase("vesna-c2", -1), AffectedStat: a.ATKP, Amount: func() []float64 {
			if c.disciplineStacks() == 6 {
				return full
			}
			return nil
		}})
	}
}
func (c *model) windParticle(cb info.AttackCB) {
	if c.Core.F < c.windReady || cb.Target.Type() != info.TargettableEnemy {
		return
	}
	c.windReady = c.Core.F + 150
	c.Core.QueueParticle(c.id, 1, a.Anemo, c.ParticleDelay)
}

// The initial hit, burst and first hit of the C6 follow-up have independent
// application. All other swords and feathers share a time-only timer.
func (c *model) windHit(name string, delay int, normal, stellar float64, independent, burst bool) {
	c.Core.Tasks.Add(c.BindNormal(func() {
		ai := info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: t.AttackTagElementalArt,
			ICDTag: t.ICDTagElementalArt, ICDGroup: t.ICDGroupOnceTwoSeconds, Element: a.Anemo,
			Durability: 25, IgnoreInfusion: true, Mult: normal, StrikeType: t.StrikeTypeDefault}
		var particle info.AttackCBFunc = c.windParticle
		if independent {
			ai.ICDTag = t.ICDTagNone
			ai.ICDGroup = t.ICDGroupDefault
		}
		if burst {
			ai.AttackTag = t.AttackTagElementalBurst
			particle = nil
		}
		if stellar > 0 {
			if c.StatusIsActive(reactable.RadianceSwirlKey) {
				ai.Mult = stellar
				ai.AttackTag = t.AttackTagDirectStellarSwirl
				ai.IgnoreDefPercent = 1
				ai.Durability = 0
				ai.Abil += "（星扩散）"
			}
			ai.Mult *= 1 + .10*float64(c.disciplineStacks())
		}
		c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 2.5), 0, 0, particle)
	}), delay)
}
func (c *model) windFeathers(n, first int) {
	for i := range n {
		delay := first + 4*i
		c.Core.Tasks.Add(func() {
			if c.StatusIsActive(formation) {
				c.points = min(30, c.points+1)
			}
		}, delay)
		c.windHit("风翎", delay, c.value(1, 10), 0, false, false)
	}
}
func (c *model) vesnaShift() {
	c.DeleteStatus(shiftWindow)
	c.windHit("翔风剑 · 变移", 11, 1.5, 0, true, false)
	c.windHit("变移 · 灵剑", 16, 2, 2, false, false)
	if c.StatusIsActive(formation) {
		c.windFeathers(3, 18)
	}
}
func (c *model) vesnaSkill() action.Info {
	rate := func(row int) float64 { return c.value(1, row) }
	if c.StatusDuration(shiftWindow) > 0 {
		c.vesnaShift()
		return motion(action.SkillState, 31)
	}
	if !c.canWindSlash() {
		c.stage, c.points, c.banked = 0, min(30, c.banked+12), 0
		c.discipline = [6]int{}
		c.cursor = 0
		if c.Base.Cons >= 2 {
			for range 6 {
				c.disciplineGain()
			}
		}
		c.AddStatus(formation, int(rate(12)*60), true)
		c.SetCD(action.ActionSkill, int(rate(14)*60))
		c.windHit("元素战技", 18, rate(1), 0, true, false)
		return motion(action.SkillState, 43)
	}
	if !(c.stage == 2 && c.Base.Cons >= 1) {
		c.points -= 6
	}
	c.stage++
	c.disciplineGain()
	switch c.stage {
	case 1, 2:
		c.windHit("翔风剑", 14, rate(c.stage+1), 0, false, false)
		if c.stage == 2 {
			c.windHit("灵剑", 24, rate(4), rate(5), false, false)
		}
	default:
		if c.Base.Cons >= 6 {
			c.AddStatus(shiftWindow, 300, false)
		}
		for i := range 4 {
			c.windHit("翔风剑 · 灵剑", 10+i*5, rate(6), rate(7), false, false)
		}
		c.windHit("灵剑 · 终结", 33, rate(8), rate(9), false, false)
		if c.stage >= c.formations() {
			c.DeleteStatus(formation)
			c.points = 0
		}
	}
	return motion(action.SkillState, 45)
}
func (c *model) vesnaBurst() {
	c.disciplineGain()
	if c.StatusIsActive(formation) {
		c.points = min(30, c.points+6)
	} else {
		c.banked = min(30, c.banked+6)
	}
	c.windHit("致礼·献予女皇陛下", 45, c.value(2, 1), c.value(2, 2), true, true)
}
