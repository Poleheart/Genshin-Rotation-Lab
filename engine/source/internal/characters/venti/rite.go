package venti

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	stormKey    = "venti-stormeye"
	secretKey   = "venti-secret-rite"
	breezeKey   = "venti-wherever-a-breeze-blows"
	extendICD   = "venti-extension-icd"
	homingICD   = "venti-homing-icd"
	criticalKey = "venti-c6-stormeye"
)

func (c *char) rite() bool { return c.IsHexerei && c.Core.Player.GetHexereiCount() >= 2 }

// Test eligibility at event time, after all native and blueprint party
// members have finished declaring their traits.
func (c *char) initOde() {
	if !c.IsHexerei {
		return
	}
	swirl := func(args ...any) {
		if !c.StatusIsActive(stormKey) || !c.rite() {
			return
		}
		if _, ok := args[0].(*enemy.Enemy); !ok {
			return
		}
		a := args[1].(*info.AttackEvent)
		u := c.Core.Player.ActiveChar()
		if a.Info.ActorIndex != u.Index() {
			return
		}
		bonus := make([]float64, attributes.EndStatType)
		bonus[attributes.DmgP] = .5
		u.AddStatMod(character.StatMod{Base: modifier.NewBaseWithHitlag(secretKey, 240), AffectedStat: attributes.DmgP, Amount: func() []float64 { return bonus }})
		c.AddStatus(secretKey+"-storm", 240, true)
	}
	for _, ev := range []event.Event{event.OnSwirlElectro, event.OnSwirlPyro, event.OnSwirlCryo, event.OnSwirlHydro, event.OnStellarSwirl} {
		c.Core.Events.Subscribe(ev, swirl, secretKey)
	}
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		e, ok := args[0].(*enemy.Enemy)
		if !ok {
			return
		}
		a := args[1].(*info.AttackEvent)
		if a.Info.ActorIndex != c.Index() {
			return
		}
		if a.Info.AttackTag == attacks.AttackTagElementalBurst && c.StatusIsActive(secretKey+"-storm") {
			a.Info.Mult *= 1.35
		}
		if c.Base.Cons >= 6 && e.StatusIsActive(criticalKey) {
			a.Snapshot.Stats[attributes.CD] += 1
		}
	}, secretKey)
}

func (c *char) castBonus(burst bool) {
	if !c.IsHexerei {
		return
	}
	if burst && c.Base.Cons >= 2 {
		c.ResetActionCooldown(action.ActionSkill)
		c.AddStatus(breezeKey, 900, true)
	}
	if c.Base.Cons < 4 {
		return
	}
	buff := make([]float64, attributes.EndStatType)
	buff[attributes.AnemoP] = .25
	for _, u := range c.Core.Player.Chars() {
		u.AddStatMod(character.StatMod{Base: modifier.NewBaseWithHitlag("venti-c4", 600), AffectedStat: attributes.AnemoP, Amount: func() []float64 {
			if u.Index() == c.Index() || u.Index() == c.Core.Player.Active() {
				return buff
			}
			return nil
		}})
	}
}

func (c *char) openEye() {
	c.odeExtensions = 0
	c.Core.Tasks.Add(func() { c.AddStatus(stormKey, 480, false) }, burstStart)
	if c.Base.Ascension >= 4 {
		var closeEye func()
		closeEye = func() {
			if left := c.StatusDuration(stormKey); left > 0 {
				c.Core.Tasks.Add(closeEye, left)
				return
			}
			c.a4()
		}
		c.Core.Tasks.Add(closeEye, 480+burstStart)
	}
}

func (c *char) windsunderHit(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	if c.StatusIsActive(stormKey) && c.odeExtensions < 2 && !c.StatusIsActive(extendICD) {
		c.AddStatus(extendICD, 6, false)
		c.odeExtensions++
		c.ExtendStatus(stormKey, 60)
		c.ReduceActionCooldown(action.ActionBurst, -30)
	}
	if c.Base.Cons >= 2 && c.Core.Rand.Float64() < .25 {
		c.AddStatus(breezeKey, 900, true)
	}
}

func (c *char) windsunder(ai info.AttackInfo, hitmark, travel int) {
	ai.Abil = "Windsunder Arrow"
	ai.Element = attributes.Anemo
	ai.ICDTag = attacks.ICDTagNormalAttack
	ai.Mult *= 1.6 + .1*float64(c.TalentLvlAttack())
	src := c.Core.Combat.Player()
	c.Core.QueueAttack(ai, combat.NewBoxHitOnTarget(src, nil, 1, 20), hitmark, hitmark+travel, c.windsunderHit)
	if c.Base.Cons < 1 {
		return
	}
	ai.Abil = "Windsunder Arrow (C1)"
	ai.Mult *= .2
	c.Core.Tasks.Add(c.BindNormal(func() {
		if c.StatusIsActive(homingICD) {
			return
		}
		c.AddStatus(homingICD, 15, false)
		for range 2 {
			c.Core.QueueAttack(ai, combat.NewBoxHit(src, c.Core.Combat.PrimaryTarget(), info.Point{Y: -.5}, .1, 1), 0, travel)
		}
	}), hitmark)
}
