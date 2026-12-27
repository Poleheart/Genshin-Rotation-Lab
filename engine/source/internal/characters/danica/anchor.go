package danica

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

const (
	anchorTime    = 25 * 60
	guardICD      = 16 * 60
	linkICD       = 90
	linkTravel    = 20
	guardHit      = 49
	guardRecovery = 78
	sweepName     = "涤尘准锚 · 荡除之志"
)

func (c *char) electro(name string, tag attacks.AttackTag, mult float64) info.AttackInfo {
	return info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: tag, Element: attributes.Electro, Durability: 25, StrikeType: attacks.StrikeTypeBlunt, ICDTag: attacks.ICDTagNone, Mult: mult, IgnoreInfusion: true}
}
func (c *char) conduct(name string, mult float64) info.AttackInfo {
	ai := c.electro(name, attacks.AttackTagDirectStellarConduct, mult)
	ai.Durability = 0
	ai.IgnoreDefPercent = 1
	return ai
}
func (c *char) circle(r float64) info.AttackPattern {
	return combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, r)
}
func (c *char) particle(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy || c.Core.F < c.particlesReady {
		return
	}
	c.particlesReady = c.Core.F + 16*60
	c.Core.QueueParticle(c.Base.Key.String(), 5, attributes.Electro, c.ParticleDelay)
}
func (c *char) resetSongs() {
	if c.Base.Cons < 2 {
		return
	}
	for i := range c.songs {
		c.songs[i] = 10
		c.Core.Player.ByIndex(i).SetTag("danica-song", 10)
	}
}
func (c *char) startAnchor() {
	c.entryUsed = true
	c.anchorID++
	id := c.anchorID
	c.anchorEnd = c.Core.F + anchorTime
	c.resetSongs()
	c.Core.Tasks.Add(func() {
		if id == c.anchorID {
			c.destroy()
		}
	}, anchorTime)
}
func (c *char) destroy() {
	c.anchorID++
	c.anchorEnd, c.points, c.sweeps, c.orderEnd = 0, 0, 0, 0
	c.mode = idle
	c.dismiss()
	c.clearResistance()
}
func (c *char) protect() {
	r := c.TalentLvlSkill()
	c.guardShield = &shield.Tmpl{ActorIndex: c.Index(), Target: -1, Name: "御卫护盾", Src: c.Core.F,
		ShieldType: shield.DanicaGuard, Ele: attributes.Electro, HP: c.TotalAtk()*shieldRate[r] + shieldFlat[r], Expires: c.anchorEnd}
	c.Core.Player.Shields.Add(c.guardShield)
}
func (c *char) dismiss() {
	prev := c.guardShield
	c.guardShield = nil
	if prev != nil {
		c.Core.Player.Shields.Dismiss(prev)
	}
}
func (c *char) onDamage(args ...any) {
	if !c.anchored() {
		return
	}
	h := args[1].(*info.AttackEvent)
	who := h.Info.ActorIndex
	if who != c.Core.Player.Active() {
		return
	}
	if c.Base.Cons >= 4 && c.Core.F >= c.teamReady && h.Info.AttackTag == attacks.AttackTagDirectStellarConduct && args[2].(float64) > 0 && c.Core.Player.Shields.Get(shield.DanicaGuard) != nil {
		c.teamReady = c.Core.F + 210
		for i, u := range c.Core.Player.Chars() {
			if i != who {
				u.AddEnergy("苦寒地的护持", 3)
			}
		}
	}
	if who == c.Index() || h.Info.Element != attributes.Electro && h.Info.Element != attributes.Cryo {
		return
	}
	// The charge and the coordinated strike have different internal cooldowns.
	if c.mode != cleaner && c.Core.F >= c.gainReady {
		c.gainReady = c.Core.F + 6
		c.points = min(100, c.points+50)
	}
	if c.Core.F < c.linkReady {
		return
	}
	// C0 capture, 60 fps: the first two launches are separated by
	// 113 frames, despite a sweep in between. Reserve the strike while
	// it travels, then count the 1.5 s cooldown from contact.
	c.linkReady = c.Core.F + c.linkFrames + linkICD
	ai := c.electro("准雷定锚 · 协同攻击", attacks.AttackTagElementalArt, linked[c.TalentLvlSkill()])
	ap := combat.NewCircleHitOnTarget(args[0].(info.Target), nil, 3)
	c.Core.QueueAttack(ai, ap, c.linkFrames, c.linkFrames)
}
func (c *char) refund() {
	if c.Base.Cons < 1 || c.Core.F < c.refundReady {
		return
	}
	c.refundReady = c.Core.F + 14*60
	c.AddEnergy("冰宫殿的奉侍", 20)
}
func (c *char) castGuard(early bool) {
	c.ActionLabel("涤尘准锚 · 护持之志", "护持")
	c.mode = protector
	c.points = 0
	c.startAnchor()
	if early {
		c.orderEnd = c.Core.F + 6*60
	}
	c.guardReady = c.Core.F + guardICD
	c.busyUntil = c.Core.F + c.guardLength()
	c.refund()
	// On swap the action begins now. The shield and damage appear together.
	id := c.anchorID
	c.Core.Tasks.Add(func() {
		if c.anchorID != id || c.mode != protector {
			return
		}
		c.protect()
		hit := c.conduct("涤尘准锚 · 护持之志", guard[c.TalentLvlSkill()])
		c.Core.QueueAttack(hit, c.circle(4.5), 0, 0, c.particle)
	}, guardHit)
}
func (c *char) Skill(p map[string]int) (action.Info, error) {
	if p["guard"] != 0 && c.earlyGuard() {
		c.castGuard(true)
		return animation(action.SkillState, c.guardLength()), nil
	}
	if c.canSweep() {
		return c.sweep(false)
	}
	c.entryUsed = true
	c.SetCD(action.ActionSkill, 18*60)
	ai := c.electro("涤尘准锚 · 召唤", attacks.AttackTagElementalArt, summon[c.TalentLvlSkill()])
	// The C0 trial's 2611 critical hit already benefits from A1.
	// Register the anchor before resolving damage on the same frame.
	// A second ordinary E deals damage without restarting the anchor.
	c.Core.Tasks.Add(func() {
		if !c.anchored() {
			c.startAnchor()
		}
		c.Core.QueueAttack(ai, c.circle(4.5), 0, 0, c.particle)
	}, 28)
	return animation(action.SkillState, 36), nil
}
func (c *char) sweep(order bool) (action.Info, error) {
	c.ActionLabel(sweepName, "荡除")
	mult := sweep[c.TalentLvlSkill()]
	if order {
		c.orderEnd = 0
		c.dismiss()
		c.resetSongs()
		mult *= 1.5
	}
	first := c.mode != cleaner
	c.mode = cleaner
	c.points = 0
	c.sweeps++
	c.refund()
	if first && c.Base.Cons >= 4 {
		c.protect()
	}
	c.tryFill()
	id := c.anchorID
	ai := c.conduct(sweepName, mult)
	// First transition to the cleaner stance has a different recovery.
	hit, recovery := 43, 85
	if first {
		hit, recovery = 45, 78
	}
	c.Core.QueueAttack(ai, c.circle(5), hit, hit, c.particle)
	if c.sweeps >= 5 {
		c.Core.Tasks.Add(func() {
			if id == c.anchorID {
				c.destroy()
			}
		}, hit+1)
	}
	return animation(action.SkillState, recovery), nil
}
