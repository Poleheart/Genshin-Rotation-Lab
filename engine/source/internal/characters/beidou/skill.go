package beidou

import (
	"fmt"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/avatar"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

var (
	skillFrames       []int
	skillHitlagStages = []float64{.09, .09, .15}
	skillRadius       = []float64{6, 7, 8}
)

const (
	skillHitmark   = 23
	particleICDKey = "beidou-particle-icd"
)

func init() {
	skillFrames = frames.InitAbilSlice(45)
	skillFrames[action.ActionAttack] = 44
	skillFrames[action.ActionDash] = 24
	skillFrames[action.ActionJump] = 24
	skillFrames[action.ActionSwap] = 44
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	// 0 for base dmg, 1 for 1x bonus, 2 for max bonus
	hold := min(180, max(0, p["hold"]))
	release := skillHitmark + hold
	override, fixed := p["counter"]
	c.guardStart, c.guardEnd, c.stage = c.Core.F, c.Core.F+release, 0
	if fixed && override >= 0 {
		// Deterministic stage for authored rotations. Extra contacts cannot
		// promote a deliberately selected stage.
		c.guardEnd = c.guardStart
		override = min(2, override)
		c.release(override, release)
		c.Core.Tasks.Add(func() {
			if override == 2 {
				c.a4()
			}
		}, release)
	} else {
		c.Core.Tasks.Add(func() {
			if c.stage == 2 {
				c.a4()
			}
			c.release(c.stage, 0)
		}, release)
	}
	if target, ok := c.Core.Combat.Player().(*avatar.Player); ok {
		target.ApplyCharacterAura(c.Index(), attributes.Electro, 25, 120)
	}
	c.Core.Player.Shields.Add(&shield.Tmpl{
		ActorIndex: c.Index(),
		Target:     c.Index(),
		Src:        c.Core.F,
		ShieldType: shield.BeidouThunderShield,
		Name:       "Tidecaller (Shield)",
		HP:         shieldPer[c.TalentLvlSkill()]*c.MaxHP() + shieldBase[c.TalentLvlSkill()],
		Ele:        attributes.Electro,
		Expires:    c.Core.F + release, // last until hitmark
	})

	c.SetCDWithDelay(action.ActionSkill, 450, 4+hold)

	return action.Info{
		Frames:          func(next action.Action) int { return skillFrames[next] + hold },
		AnimationLength: skillFrames[action.InvalidAction] + hold,
		CanQueueAfter:   skillFrames[action.ActionDash] + hold, // earliest cancel
		State:           action.SkillState,
	}, nil
}

func (c *char) release(counter, delay int) {
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Tidecaller",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeBlunt,
		PoiseDMG:           float64(100 * (counter + 1)),
		Element:            attributes.Electro,
		Durability:         50,
		Mult:               skillbase[c.TalentLvlSkill()] + skillbonus[c.TalentLvlSkill()]*float64(counter),
		HitlagFactor:       0.01,
		HitlagHaltFrames:   skillHitlagStages[counter] * 60,
		CanBeDefenseHalted: true,
	}
	if counter > 0 {
		ai.Abil += fmt.Sprintf(" (Level %v)", counter)
	}
	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, skillRadius[counter]),
		delay,
		delay,
		c.makeParticleCB(counter),
	)

	// add shield
}

func (c *char) makeParticleCB(counter int) info.AttackCBFunc {
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if c.StatusIsActive(particleICDKey) {
			return
		}
		c.AddStatus(particleICDKey, 0.4*60, true)

		// 2 if no hit, 3 if 1 hit, 4 if perfect
		c.Core.QueueParticle(c.Base.Key.String(), 2+float64(counter), attributes.Electro, c.ParticleDelay)
	}
}
