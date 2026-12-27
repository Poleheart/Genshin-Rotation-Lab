package anemo

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/internal/template/vacuum"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	burstHitmarks = []int{96, 94}
	burstFrames   [][]int
)

func init() {
	burstFrames = make([][]int, 2)

	// Male
	burstFrames[0] = frames.InitAbilSlice(110) // Q -> N1
	burstFrames[0][action.ActionSkill] = 109   // Q -> E
	burstFrames[0][action.ActionDash] = 96     // Q -> D
	burstFrames[0][action.ActionJump] = 96     // Q -> J
	burstFrames[0][action.ActionSwap] = 100    // Q -> Swap

	// Female
	burstFrames[1] = frames.InitAbilSlice(105) // Q -> N1
	burstFrames[1][action.ActionSkill] = 104   // Q -> E
	burstFrames[1][action.ActionDash] = 90     // Q -> D
	burstFrames[1][action.ActionJump] = 90     // Q -> J
	burstFrames[1][action.ActionSwap] = 95     // Q -> Swap
}

func (c *Traveler) Burst(p map[string]int) (action.Info, error) {
	// first hit at 94, then 30 frames between hits. 9 anemo hits total
	// yes the game description scams you on the duration
	duration := burstHitmarks[c.gender] + 30*8

	c.Core.Status.Add("amcburst", duration)

	c.qAbsorb = attributes.NoElement
	c.qICDTag = attacks.ICDTagNone
	// Starting at the original primary target makes a zero advance equivalent
	// to a stationary, obstructed tornado. Later hits never track a new target.
	const first, span = 94, 30 * 8
	player := c.Core.Combat.Player()
	anchor := c.Core.Combat.PrimaryTarget().Pos()
	direction := info.CalcDirection(player.Pos(), anchor)
	advance := float64(min(50, max(0, p["advance"])))
	at := func(elapsed int) info.Point {
		return anchor.Add(direction.Scale(advance * float64(min(span, max(0, elapsed))) / span))
	}
	box := func(elapsed int, back, size float64) info.AttackPattern {
		start := at(elapsed).Sub(direction.Scale(back))
		a := info.AttackPattern{Shape: info.NewRectangle(start, size, size, direction)}
		a.SkipTargets[info.TargettablePlayer] = true
		return a
	}
	initial := combat.NewBoxHitOnTarget(player, info.Point{Y: -1.5}, 2.5, 2.5)
	sample := func(elapsed int) info.AttackPattern {
		if advance == 0 || elapsed < first {
			return initial
		}
		return box(elapsed-first, 1.5, 2.5)
	}
	pull := vacuum.Field{Radius: 5, Inner: 1, Strength: 7, Attenuation: .5}
	vacuum.Start(c.Core, first+1, span, at, pull.UpTo(100))

	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Gust Surge",
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     attacks.ICDTagElementalArtAnemo,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Anemo,
		Durability: 25,
		Mult:       burstDot[c.TalentLvlBurst()],
	}
	snap := c.Snapshot(&ai)

	aiAbs := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Gust Surge (Absorbed)",
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.NoElement,
		Durability: 50,
		Mult:       burstAbsorbDot[c.TalentLvlBurst()],
	}

	snapAbs := c.Snapshot(&aiAbs)

	var cb info.AttackCBFunc
	if c.Base.Cons >= 6 {
		cb = c6cb(attributes.Anemo)
	}

	for i := range 9 {
		apAbs := box(i*30, 1, 2.5)
		c.Core.QueueAttackWithSnap(ai, snap, box(i*30, 1.5, 3), first+30*i, cb)

		c.Core.Tasks.Add(func() {
			if c.qAbsorb != attributes.NoElement {
				aiAbs.Element = c.qAbsorb
				var cbAbs info.AttackCBFunc
				if c.Base.Cons >= 6 {
					cbAbs = c6cb(c.qAbsorb)
				}
				c.Core.QueueAttackWithSnap(aiAbs, snapAbs, apAbs, 0, cbAbs)
			}
			// check if infused
		}, first+30*i)
	}

	c.Core.Tasks.Add(c.absorbCheckQ(c.Core.F, 0, duration/18, sample), 39)

	c.SetCD(action.ActionBurst, 15*60)
	c.ConsumeEnergy(3)

	// TODO: Fill these out later
	return action.Info{
		Frames:          frames.NewAbilFunc(burstFrames[c.gender]),
		AnimationLength: burstFrames[c.gender][action.InvalidAction],
		CanQueueAfter:   burstFrames[c.gender][action.ActionDash], // earliest cancel
		State:           action.BurstState,
	}, nil
}

func (c *Traveler) absorbCheckQ(src, count, maxcount int, sample func(int) info.AttackPattern) func() {
	return func() {
		if count == maxcount {
			return
		}
		c.qAbsorb = c.Core.Combat.AbsorbCheck(c.Index(), sample(c.Core.F-src), attributes.Cryo, attributes.Pyro, attributes.Hydro, attributes.Electro)
		switch c.qAbsorb {
		case attributes.Cryo:
			c.qICDTag = attacks.ICDTagElementalBurstCryo
		case attributes.Pyro:
			c.qICDTag = attacks.ICDTagElementalBurstPyro
		case attributes.Electro:
			c.qICDTag = attacks.ICDTagElementalBurstElectro
		case attributes.Hydro:
			c.qICDTag = attacks.ICDTagElementalBurstHydro
		case attributes.NoElement:
			// otherwise queue up
			c.Core.Tasks.Add(c.absorbCheckQ(src, count+1, maxcount, sample), 18)
		}
	}
}
