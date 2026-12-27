package aino

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var burstFrames []int

const (
	burstStart   = 123
	burstKey     = "aino-q"
	burstMarkKey = "aino-burst-mark"
)

func init() {
	burstFrames = frames.InitAbilSlice(60) // Q -> W
	burstFrames[action.ActionAttack] = 55  // Q -> N1
	burstFrames[action.ActionCharge] = 55  // Q -> CA
	burstFrames[action.ActionSkill] = 55   // Q -> E
	burstFrames[action.ActionDash] = 56    // Q -> D
	burstFrames[action.ActionJump] = 56    // Q -> J
	burstFrames[action.ActionSwap] = 54    // Q -> Swap
}

func (c *char) Burst(p map[string]int) (action.Info, error) {
	tickrate, radius, icdGroup, icdTag := c.a1BurstEnhance()
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Cool Your Jets Ducky",
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     icdTag,
		ICDGroup:   icdGroup,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Hydro,
		Durability: 25,
		Mult:       burst[c.TalentLvlBurst()],
	}

	point := c.Core.Combat.Player().Pos()
	burstArea := combat.NewCircleHitOnTarget(point, nil, 10)
	// The old device keeps working until the new one is deployed.
	start := c.Core.F + burstStart
	c.duckNext = start

	for i := 0; i < 14.2*60; i += tickrate {
		c.Core.Tasks.Add(func() {
			if i == 0 {
				c.duckActive = start
				c.duckOrigin = point
				c.AddStatus(burstKey, 14*60, false)
			}
			// A replacement owns the whole deployment frame, even when the
			// previous shot was queued first. Do not consume a second draw.
			if start != c.duckActive || (i != 0 && c.Core.F == c.duckNext) {
				return
			}
			c.waterShots++
			enemy := c.Core.Combat.RandomEnemyWithinArea(
				burstArea,
				func(e info.Enemy) bool {
					return !e.StatusIsActive(burstMarkKey)
				},
			)
			var pos info.Point
			if enemy != nil {
				pos = enemy.Pos()
				enemy.AddStatus(burstMarkKey, 0.8*60, true) // same enemy can't be targeted again for 0.8s
			} else {
				pos = info.CalcRandomPointFromCenter(burstArea.Shape.Pos(), 1.5, 9, c.Core.Rand)
			}
			ai.FlatDmg = c.a4Dmg()
			// Approximate ten-frame flight to a fixed impact point.
			c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(pos, nil, radius), 0, 10)
		}, i+burstStart)
	}

	c.SetCD(action.ActionBurst, 13.5*60)
	c.ConsumeEnergy(5)

	c.c1OnSkillBurst()
	c.c6OnBurst()
	return action.Info{
		Frames:          frames.NewAbilFunc(burstFrames),
		AnimationLength: burstFrames[action.InvalidAction],
		CanQueueAfter:   burstFrames[action.ActionSwap], // earliest cancel
		State:           action.BurstState,
	}, nil
}
