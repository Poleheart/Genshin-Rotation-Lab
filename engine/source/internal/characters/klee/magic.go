package klee

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

const fireworks = "kleeq"

var sparks = [...]string{a1SparkKey, "klee-spark-2", "klee-spark-3"}

func (c *char) magic() bool { return c.IsHexerei && c.Core.Player.GetHexereiCount() >= 2 }

func (c *char) ResetNormalCounter() {
	if c.Base.Ascension >= 1 && c.magic() && c.StatusIsActive(fireworks) {
		return
	}
	c.Character.ResetNormalCounter()
}

func (c *char) awardSpark() {
	if c.Base.Ascension < 1 {
		return
	}
	for i, s := range sparks {
		if i > 0 && !c.IsHexerei {
			return
		}
		if !c.StatusIsActive(s) {
			c.AddStatus(s, 1800, true)
			return
		}
	}
}

func (c *char) oldestSpark() string {
	selected := ""
	for _, s := range sparks {
		if c.StatusIsActive(s) && (selected == "" || c.StatusDuration(s) < c.StatusDuration(selected)) {
			selected = s
		}
	}
	return selected
}

func (c *char) initBadges() {
	if c.Base.Cons >= 1 {
		c.c1Chance = .1
	}
	if !c.IsHexerei {
		return
	}
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		if !c.magic() || args[2].(float64) <= 0 {
			return
		}
		a := args[1].(*info.AttackEvent)
		if a.Info.ActorIndex != c.Index() {
			return
		}
		// Each damage type refreshes only its own badge.
		switch a.Info.AttackTag {
		case attacks.AttackTagNormal:
			c.AddStatus("klee-normal-badge", 1200, true)
		case attacks.AttackTagElementalArt:
			c.AddStatus("klee-skill-badge", 1200, true)
		case attacks.AttackTagElementalBurst:
			c.AddStatus("klee-burst-badge", 1200, true)
		}
	}, "klee-badges")
}

func (c *char) strike(delay int) {
	ai := info.AttackInfo{
		ActorIndex: c.Index(), Abil: "Charge", AttackTag: attacks.AttackTagExtra, ICDTag: attacks.ICDTagNone,
		ICDGroup: attacks.ICDGroupDefault, StrikeType: attacks.StrikeTypeBlunt, PoiseDMG: 180,
		Element: attributes.Pyro, Durability: 25, Mult: charge[c.TalentLvlAttack()],
	}
	key := c.oldestSpark()
	if key != "" && c.IsHexerei {
		ai.Abil = "Boom-Boom Strike"
		count := 0
		for _, s := range []string{"klee-normal-badge", "klee-skill-badge", "klee-burst-badge"} {
			if c.StatusIsActive(s) {
				count++
			}
		}
		ai.Mult *= [...]float64{1, 1.15, 1.30, 1.50}[count]
	}
	snap := c.Snapshot(&ai)
	if key != "" {
		snap.Stats[attributes.DmgP] += .50
		if c.Base.Cons < 6 || !c.magic() || c.Core.Rand.Float64() >= .50 {
			c.DeleteStatus(key)
		}
	}
	c.Core.QueueAttackWithSnap(ai, snap, combat.NewCircleHit(c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget(), nil, 3), delay, c.makeA4CB())
}

func (c *char) tryStrike(stage, travel int) {
	if !c.magic() || !c.StatusIsActive(fireworks) || c.oldestSpark() == "" {
		return
	}
	if stage != 2 && (c.Base.Cons < 6 || c.Core.Rand.Float64() >= .40) {
		return
	}
	c.strike(chargeHitmark - chargeSnapshot + travel)
}
