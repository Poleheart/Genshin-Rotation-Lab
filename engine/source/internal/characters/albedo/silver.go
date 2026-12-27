package albedo

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	silverWindow  = "albedo-generate"
	solarBonus    = "albedo-solar-bonus"
	silverBonus   = "albedo-silver-bonus"
	silverJump    = "albedo-silver-jump"
	enhancedBloom = "albedo-empowered-blossoms"
)

type silverIsotoma struct {
	pos   info.Point
	until int
}

func (c *char) pairs() bool { return c.IsHexerei && c.Core.Player.GetHexereiCount() >= 2 }
func (c *char) silverCount() int {
	n := 0
	for _, s := range c.silver {
		if c.Core.F < s.until {
			n++
		}
	}
	return n
}
func (c *char) castIsotoma() {
	if !c.IsHexerei {
		return
	}
	if c.Base.Cons >= 1 {
		d := make([]float64, attributes.EndStatType)
		d[attributes.DEFP] = .50
		c.AddStatMod(character.StatMod{Base: modifier.NewBaseWithHitlag("albedo-c1-defense", 1200), AffectedStat: attributes.DEFP, Amount: func() []float64 { return d }})
	}
	if c.pairs() {
		c.AddStatus(silverWindow, 1200, false)
	}
}

func (c *char) createSilver(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy || !c.StatusIsActive(silverWindow) {
		return
	}
	slot := c.nextSilver
	if c.silverCount() < 2 && c.Core.F < c.silver[slot].until {
		slot = 1 - slot
	}
	c.silver[slot] = silverIsotoma{a.Target.Pos(), c.Core.F + 600}
	c.nextSilver = 1 - slot
	c.AddStatus(silverBonus, 1200, true)
}

func (c *char) blossomRange(t info.Target) bool {
	if c.skillActive {
		return t.IsWithinArea(c.skillArea)
	}
	if c.CurrentHP() <= 0 {
		return false
	}
	// Only one silver inherits the field. Use the latest surviving one.
	for _, i := range []int{1 - c.nextSilver, c.nextSilver} {
		s := c.silver[i]
		if c.Core.F < s.until {
			return t.IsWithinArea(combat.NewCircleHitOnTarget(s.pos, nil, 10))
		}
	}
	return false
}

func (c *char) breakSilver() {
	if !c.IsHexerei || c.Base.Cons < 6 || c.silverCount() == 0 {
		return
	}
	c.silver = [2]silverIsotoma{}
	c.AddStatus(enhancedBloom, 1200, true)
	c.c2stacks = 4
	c.AddStatus(c2key, 1800, true)
}

func (c *char) offFieldBlossoms() {
	if !c.IsHexerei || c.Base.Cons < 2 || c.Core.Player.Active() == c.Index() || c.c2stacks < 4 || !c.StatusIsActive(c2key) {
		return
	}
	c.c2stacks = 0
	c.DeleteStatus(c2key)
	c.a4()
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: "Fatal Blossom (C2)", AttackTag: attacks.AttackTagElementalBurst, ICDTag: attacks.ICDTagElementalBurst,
		ICDGroup: attacks.ICDGroupDefault, StrikeType: attacks.StrikeTypeBlunt, Element: attributes.Geo, Durability: 25, PoiseDMG: 30, UseDef: true, Mult: 3}
	if c.StatusIsActive(enhancedBloom) {
		ai.FlatDmg = 2.5 * c.TotalDef(false)
	}
	ap := combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 3)
	for i := range 3 {
		c.Core.QueueAttack(ai, ap, 0, 70+5*i)
	}
}

func (c *char) initAlchemy() {
	if !c.IsHexerei {
		return
	}
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(_ ...any) { c.offFieldBlossoms() }, "albedo-silver-c2")
	c.Core.Events.Subscribe(event.OnCastOrigin, func(args ...any) {
		if c.Base.Cons < 4 || args[1].(action.Action) != action.ActionJump {
			return
		}
		p := c.Core.Combat.Player()
		for i, s := range c.silver {
			if c.Core.F >= s.until || p.Pos().Distance(s.pos) > 3 {
				continue
			}
			c.silver[i].until = 0
			a := c.Core.Player.ActiveChar()
			a.AddStatus(player.JumpAssistPrefix+silverJump, 2, false)
			a.AddStatus(silverJump, 180, false)
			break
		}
	}, "albedo-silver-jump")
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		a := args[1].(*info.AttackEvent)
		if a.Info.ActorIndex < 0 || a.Info.ActorIndex >= len(c.Core.Player.Chars()) {
			return
		}
		who := c.Core.Player.Chars()[a.Info.ActorIndex]
		if a.Info.IsPlungeImpact() && who.StatusIsActive(silverJump) {
			a.Snapshot.Stats[attributes.DmgP] += .3
		}
		switch a.Info.AttackTag {
		case attacks.AttackTagNormal, attacks.AttackTagExtra, attacks.AttackTagPlunge, attacks.AttackTagElementalArt, attacks.AttackTagElementalArtHold, attacks.AttackTagElementalBurst:
		default:
			return
		}
		scale := 0.
		if c.StatusIsActive(solarBonus) {
			scale += .00004
		}
		if who.IsHexerei && c.StatusIsActive(silverBonus) {
			scale += .00010
		}
		if scale > 0 {
			a.Snapshot.Stats[attributes.DmgP] += min(3000., c.TotalDef(false)) * scale
		}
	}, "albedo-isotoma-bonus")
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		a := args[1].(*info.AttackEvent)
		if !a.Info.IsPlungeImpact() || a.Info.ActorIndex < 0 || a.Info.ActorIndex >= len(c.Core.Player.Chars()) || args[2].(float64) <= 0 {
			return
		}
		who := c.Core.Player.Chars()[a.Info.ActorIndex]
		if who.StatusDuration(silverJump) > 6 {
			who.AddStatus(silverJump, 6, false)
		}
	}, "albedo-silver-land")
}
