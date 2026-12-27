package yoimiya

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/enemy"
)

var burstFrames []int

const (
	burstHitmark = 75
	abDebuff     = "aurous-blaze"
	abIcdKey     = "aurous-blaze-icd"
)

func init() {
	burstFrames = frames.InitAbilSlice(113) // Q -> N1
	burstFrames[action.ActionSkill] = 112   // Q -> E
	burstFrames[action.ActionDash] = 111    // Q -> D
	burstFrames[action.ActionJump] = 112    // Q -> J
	burstFrames[action.ActionSwap] = 109    // Q -> Swap
}

func (c *char) Burst(p map[string]int) (action.Info, error) {
	// assume it does skill dmg at end of it's animation
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Aurous Blaze (Initial)",
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     attacks.ICDTagElementalBurst,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeBlunt,
		PoiseDMG:   220,
		Element:    attributes.Pyro,
		Durability: 50,
		Mult:       burst[c.TalentLvlBurst()],
	}

	if c.Base.Ascension >= 4 {
		layers := 0
		if c.StatusIsActive(a1Key) {
			layers = c.a1Stacks
		}
		c.Core.Tasks.Add(func() { c.a4(layers) }, burstHitmark)
	}

	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 6),
		0,
		burstHitmark,
		c.applyAB, // callback to apply Aurous Blaze
		c.makeC2CB(),
	)

	// add cooldown to sim
	c.SetCD(action.ActionBurst, 15*60)
	// use up energy
	c.ConsumeEnergy(5)

	c.abApplied = false

	return action.Info{
		Frames:          frames.NewAbilFunc(burstFrames),
		AnimationLength: burstFrames[action.InvalidAction],
		CanQueueAfter:   burstFrames[action.ActionSwap], // earliest cancel
		State:           action.BurstState,
	}, nil
}

func (c *char) applyAB(a info.AttackCB) {
	// marker an opponent after first hit
	// ignore the bouncing around for now (just assume it's always target 0)
	// icd of 2s, removed if down

	// do nothing if ab already applied on enemy
	if c.abApplied {
		return
	}

	trg, ok := a.Target.(*enemy.Enemy)
	// The initial burst settles before its mark. Skip a defeated slot.
	if !ok || !info.Undefeated(trg) {
		return
	}
	c.abApplied = true

	duration := 600
	if c.Base.Cons >= 1 {
		duration = 840
	}
	trg.AddStatus(abDebuff, duration, true) // apply Aurous Blaze
}

// A new holder inherits both clocks. A defeated encounter slot may remain
// in the scene for damage reporting, but must not receive the mark again.
func (c *char) transferBlaze(from *enemy.Enemy) {
	if !from.StatusIsActive(abDebuff) {
		return
	}
	if c.Base.Cons >= 1 {
		c.c1()
	}
	left, gate := from.StatusExpiry(abDebuff)-c.Core.F, from.StatusExpiry(abIcdKey)-c.Core.F
	from.DeleteStatus(abDebuff)
	from.DeleteStatus(abIcdKey)
	if left <= 0 {
		return
	}
	var best info.Enemy
	var distance float64
	for _, t := range c.Core.Combat.Enemies() {
		e, ok := t.(info.Enemy)
		if !ok || e.Key() == from.Key() || !info.Undefeated(e) {
			continue
		}
		d := e.Pos().Distance(from.Pos())
		if best == nil || d < distance || d == distance && e.Key() < best.Key() {
			best = e
			distance = d
		}
	}
	if best != nil {
		best.AddStatus(abDebuff, left, true)
		if gate > 0 {
			best.AddStatus(abIcdKey, gate, true)
		}
	}
}

func (c *char) burstHook() {
	c.Core.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		if e, ok := args[0].(*enemy.Enemy); ok {
			c.transferBlaze(e)
		}
	}, "yoimiya-transfer")
	// check on attack landed for target 0
	// if aurous active then trigger dmg if not on cd
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		ae := args[1].(*info.AttackEvent)
		trg, ok := args[0].(*enemy.Enemy)
		// ignore if not an enemy
		if !ok {
			return
		}
		// ignore if debuff not on enemy
		if !trg.StatusIsActive(abDebuff) {
			return
		}
		// ignore for self
		if ae.Info.ActorIndex == c.Index() || args[2].(float64) <= 0 {
			return
		}
		// ignore if on icd
		if trg.StatusIsActive(abIcdKey) {
			return
		}
		// ignore if wrong tags
		switch ae.Info.AttackTag {
		case attacks.AttackTagNormal:
		case attacks.AttackTagExtra:
		case attacks.AttackTagPlunge:
		case attacks.AttackTagElementalArt:
		case attacks.AttackTagElementalArtHold:
		case attacks.AttackTagElementalBurst:
		default:
			return
		}
		// do explosion, set icd
		ai := info.AttackInfo{
			ActorIndex: c.Index(),
			Abil:       "Aurous Blaze (Explode)",
			AttackTag:  attacks.AttackTagElementalBurst,
			ICDTag:     attacks.ICDTagElementalBurst,
			ICDGroup:   attacks.ICDGroupDefault,
			StrikeType: attacks.StrikeTypeBlunt,
			PoiseDMG:   60,
			Element:    attributes.Pyro,
			Durability: 25,
			Mult:       burstExplode[c.TalentLvlBurst()],
		}
		c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(trg, nil, 3), 0, 1, c.makeC2CB())

		trg.AddStatus(abIcdKey, 120, true) // trigger Aurous Blaze ICD

		// C4
		if c.Base.Cons >= 4 {
			c.ReduceActionCooldown(action.ActionSkill, 72)
		}
	}, "yoimiya-burst-check")

	c.Core.Events.Subscribe(event.OnPlayerHPDrain, func(_ ...any) {
		if c.CurrentHPRatio() <= 0 {
			for _, x := range c.Core.Combat.Enemies() {
				if t, ok := x.(info.Enemy); ok {
					t.DeleteStatus(abDebuff)
					t.DeleteStatus(abIcdKey)
				}
			}
		}
	}, "yoimiya-died")
}
