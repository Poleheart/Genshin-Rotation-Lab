package aloy

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

var skillFrames []int

const skillRelease = 20 // release frame for the Bomb, travel comes on top, bomb_delay comes on top afterwards

func init() {
	skillFrames = frames.InitAbilSlice(66) // E -> Swap
	skillFrames[action.ActionAttack] = 47  // E -> N1
	skillFrames[action.ActionBurst] = 48   // E -> Q
	skillFrames[action.ActionJump] = 47    // E -> J
	skillFrames[action.ActionDash] = 49    // E -> D
}

const (
	rushingIceKey      = "rushingice"
	rushingIceDuration = 600
)

// Bomblets represent contacts at the recorded target position. Their
// damage is independent of the shared six-frame coil acquisition limit.
func (c *char) Skill(p map[string]int) (action.Info, error) {
	if c.detonate != nil {
		c.detonate()
	}
	travel, ok := p["travel"]
	if !ok {
		travel = 5
	}
	travel = max(0, min(travel, 36000))
	bomblets, ok := p["bomblets"]
	if !ok {
		bomblets = 2
	}
	bomblets = max(0, min(bomblets, 6))
	delay := max(0, min(p["bomb_delay"], 36000))
	spacing, ok := p["bomb_interval"]
	if !ok {
		spacing = 6
	}
	spacing = max(0, min(spacing, 36000))

	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Freeze Bomb",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Cryo,
		Durability: 25,
		Mult:       skillMain[c.TalentLvlSkill()],
	}
	// TODO: accurate snapshot timing, assumes snapshot on release and not on hit/bomb creation
	c.Core.QueueAttack(
		ai,
		combat.NewCircleHit(c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget(), nil, 4),
		skillRelease,
		skillRelease+travel,
		c.makeParticleCB(), c.coilStacks,
	)

	// Bomblets snapshot on cast
	ai = info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Chillwater Bomblets",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagElementalArt,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeDefault,
		Element:            attributes.Cryo,
		Durability:         25,
		Mult:               skillBomblets[c.TalentLvlSkill()],
		CanBeDefenseHalted: true,
		IsDeployable:       true,
	}

	// Queue up bomblets
	if bomblets > 0 {
		ap := combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 2)
		c.Core.Tasks.Add(func() {
			snap := c.Snapshot(&ai)
			left := bomblets
			pop := func() {
				if left == 0 {
					return
				}
				left--
				if left == 0 {
					c.detonate = nil
				}
				c.Core.QueueAttackWithSnap(ai, snap, ap, 0, c.coilStacks)
			}
			c.detonate = func() {
				for left > 0 {
					pop()
				}
			}
			for i := 1; i <= bomblets; i++ {
				after := travel + delay + spacing*i
				if after == 0 {
					pop()
				} else {
					c.Core.Tasks.Add(pop, after)
				}
			}
		}, skillRelease)
	}
	c.SetCDWithDelay(action.ActionSkill, 20*60, 19)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillRelease,
		State:           action.SkillState,
	}, nil
}

func (c *char) makeParticleCB() info.AttackCBFunc {
	done := false
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if done {
			return
		}
		done = true
		c.Core.QueueParticle(c.Base.Key.String(), 5, attributes.Cryo, c.ParticleDelay)
	}
}

// Handles coil stacking and associated effects, including triggering rushing ice
func (c *char) coilStacks(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	// The debuff applies to each target, even during Rushing Ice or coil ICD.
	if e, ok := a.Target.(info.Enemy); ok {
		reduction := 12 + min(3, c.TalentLvlSkill()/3)
		e.AddEnemyATKMod(info.EnemyATKMod{Base: modifier.NewBase("aloy-frozen-wilds", 360), Value: -float64(reduction) / 100})
	}
	if c.coilICDExpiry > c.Core.F {
		return
	}
	// Can't gain coil stacks while in rushing ice
	if c.StatusIsActive(rushingIceKey) {
		return
	}
	c.coils++
	c.coilICDExpiry = c.Core.F + 6

	c.Core.Log.NewEvent("coil stack gained", glog.LogCharacterEvent, c.Index()).
		Write("stacks", c.coils)

	c.a1()

	if c.coils == 4 {
		c.coils = 0
		c.rushingIce()
	}
}

// Handles rushing ice state
func (c *char) rushingIce() {
	c.iceStart = c.Core.F
	c.AddStatus(rushingIceKey, rushingIceDuration, true)
	c.Core.Player.AddWeaponInfuse(c.Index(), "aloy-rushing-ice", attributes.Cryo, 600, true, attacks.AttackTagNormal)

	// Rushing ice NA bonus
	val := make([]float64, attributes.EndStatType)
	val[attributes.DmgP] = skillRushingIceNABonus[c.TalentLvlSkill()]
	c.AddAttackMod(character.AttackMod{
		Base: modifier.NewBaseWithHitlag("aloy-rushing-ice", rushingIceDuration),
		Amount: func(atk *info.AttackEvent, _ info.Target) []float64 {
			if atk.Info.AttackTag == attacks.AttackTagNormal {
				return val
			}
			return nil
		},
	})

	c.a4()
}

// Add coil mod at the beginning of the sim
// Can't be made dynamic easily as coils last until 30s after when Aloy swaps off field
func (c *char) coilMod() {
	val := make([]float64, attributes.EndStatType)
	c.AddAttackMod(character.AttackMod{
		Base: modifier.NewBase("aloy-coil-stacks", -1),
		Amount: func(atk *info.AttackEvent, _ info.Target) []float64 {
			if atk.Info.AttackTag == attacks.AttackTagNormal && c.coils > 0 {
				val[attributes.DmgP] = skillCoilNABonus[c.coils-1][c.TalentLvlSkill()]
				return val
			}
			return nil
		},
	})
}
