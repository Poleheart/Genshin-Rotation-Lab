package tighnari

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var skillFrames []int

const (
	skillRelease           = 15
	particleICDKey         = "tighnari-particle-icd"
	vijnanasuffusionStatus = "vijnanasuffusion"
	wreatharrows           = "wreatharrows"
)

func init() {
	skillFrames = frames.InitAbilSlice(30)
	skillFrames[action.ActionAttack] = 20
	skillFrames[action.ActionAim] = 20
	skillFrames[action.ActionBurst] = 22
	skillFrames[action.ActionDash] = 23
	skillFrames[action.ActionJump] = 23
	skillFrames[action.ActionSwap] = 21
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	travel, ok := p["travel"]
	if !ok {
		travel = 5
	}

	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Vijnana-Phala Mine",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Dendro,
		Durability: 25,
		Mult:       skill[c.TalentLvlSkill()],
	}
	area := combat.NewCircleHit(c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget(), nil, 6)
	c.Core.QueueAttack(ai, area, skillRelease, skillRelease+travel, c.particleCB)

	c.SetCDWithDelay(action.ActionSkill, 12*60, 13)

	c.Core.Tasks.Add(func() {
		c.AddStatus(vijnanasuffusionStatus, 12*60, false)
		c.SetTag(wreatharrows, 3)
	}, 13)

	if c.Core.Combat.Lures.Enabled {
		c.Core.Combat.Lures.Register(c.Index(), "识蕴领域", area.Shape.Pos(), c.Core.F, skillRelease+travel, 8*60)
		c.Core.Combat.Scene.Field(c.Index(), "识蕴领域", area, skillRelease+travel, skillRelease+travel+8*60-1)
	}
	// Every mine keeps its original landing point even if the primary target moves.
	c.Core.Tasks.Add(func() { c.mineField(area.Shape.Pos()) }, skillRelease+travel)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillFrames[action.ActionAim], // earliest cancel
		State:           action.SkillState,
	}, nil
}

func (c *char) particleCB(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	if c.StatusIsActive(particleICDKey) {
		return
	}
	c.AddStatus(particleICDKey, 0.3*60, true)

	count := 3.0
	if c.Core.Rand.Float64() < 0.5 {
		count = 4
	}
	c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Dendro, c.ParticleDelay)
}
