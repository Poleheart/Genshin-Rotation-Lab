package rosaria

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
	skillHitmark   = 24
	particleICDKey = "rosaria-particle-icd"
)

func init() {
	skillFrames = frames.InitAbilSlice(51)
	skillFrames[action.ActionDash] = 38
	skillFrames[action.ActionJump] = 40
	skillFrames[action.ActionSwap] = 50
}

// Place Rosaria on the far side only if there is enough range to clear
// the whole hurtbox. Radius is a fallback for targets without a size class.
// An explicit nobehind overrides the estimate. Warping adds no mileage.
func (c *char) confess(p map[string]int) bool {
	player, target := c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget()
	if c.Core.Player.Active() != c.Index() || target == nil || !target.IsAlive() {
		return false
	}
	body, ok := target.Shape().(*info.Circle)
	if !ok {
		return false
	}
	front, explicit := p["nobehind"]
	canPass := front != 1
	if !explicit {
		canPass = body.Radius() <= 2
	}
	limit := c.SkillDistance(p, "rush_cm", 600, 1000)
	if limit == 0 {
		return canPass
	}
	delta := target.Pos().Sub(player.Pos())
	d := delta.Magnitude()
	if d <= 1e-7 || d > limit {
		return false
	}
	clearance := body.Radius() + .4
	behind := canPass && d+clearance <= limit
	step := min(limit, max(0, d-clearance))
	if behind {
		step = d + clearance
	}
	c.Core.MovePlayerBySkill(player.Pos().Add(delta.Scale(step/d)), false)
	if !c.Core.Flags.DisableSkillMovement {
		c.Core.Player.FaceSkillTarget(c.Core.Combat)
	}
	return behind
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	// No ICD to the 2 hits
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Ravaging Confession (Hit 1)",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeSpear,
		Element:            attributes.Cryo,
		Durability:         25,
		Mult:               skill[0][c.TalentLvlSkill()],
		HitlagHaltFrames:   0.06 * 60,
		HitlagFactor:       0.01,
		CanBeDefenseHalted: false,
	}

	var behind bool
	c.Core.Tasks.Add(func() { behind = c.confess(p) }, skillHitmark-1)
	var a1CB info.AttackCBFunc
	if onBackstab := c.makeA1CB(); onBackstab != nil {
		a1CB = func(a info.AttackCB) {
			if behind {
				onBackstab(a)
			}
		}
	}
	c1CB := c.makeC1CB()
	c4CB := c.makeC4CB()

	c.QueueArrivalHit(ai, nil, skillHitmark, func(player info.Target) info.AttackPattern {
		return combat.NewBoxHitOnTarget(player, info.Point{Y: -1}, 2, 4)
	}, a1CB, c1CB, c4CB)

	// Rosaria E is dynamic, so requires a second snapshot
	// TODO: check snapshot timing here
	ai = info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Ravaging Confession (Hit 2)",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeSlash,
		Element:            attributes.Cryo,
		Durability:         25,
		Mult:               skill[1][c.TalentLvlSkill()],
		HitlagHaltFrames:   0.09 * 60,
		HitlagFactor:       0.01,
		CanBeDefenseHalted: true,
	}
	c.QueueCharTask(func() {
		// second hit is 14 frames after the first (if we exclude hitlag)
		c.Core.QueueAttack(
			ai,
			combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 0.5}, 2.8),
			0,
			0,
			c.particleCB, // Particles are emitted after the second hit lands
			c1CB,
			c4CB,
		)
	}, skillHitmark+14)

	c.SetCDWithDelay(action.ActionSkill, 360, 23)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillFrames[action.ActionDash], // earliest cancel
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
	c.AddStatus(particleICDKey, 0.6*60, true)
	c.Core.QueueParticle(c.Base.Key.String(), 3, attributes.Cryo, c.ParticleDelay)
}
