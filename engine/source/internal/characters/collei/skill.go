package collei

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

const (
	skillKey     = "collei-skill"
	skillRelease = 20
	skillReturn  = 157
)

var (
	skillHitmarks = []int{34, 138}
	skillFrames   []int
)

func init() {
	skillFrames = frames.InitAbilSlice(68)
	skillFrames[action.ActionAttack] = 65
	skillFrames[action.ActionAim] = 65
	skillFrames[action.ActionSkill] = 67
	skillFrames[action.ActionDash] = 54
	skillFrames[action.ActionJump] = 53
	skillFrames[action.ActionSwap] = 66
}

// throwPoint is sampled at cast start. The two brush contacts and the
// stationary burst are independent of subsequent character movement.
func (c *char) throwPoint(cm int) info.Point {
	player := c.Core.Combat.Player()
	return player.Pos().Add(player.Direction().Scale(float64(max(0, min(cm, 1500))) / 100))
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	// The game has ICD as AttackTagElementalArt, ICDTagElementalArt,
	// ICDGroupColleiBoomerangForward, and ICDGroupColleiBoomerangBack. However,
	// we believe this is unnecessary, so just use ICDTagNone.
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Floral Brush",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeSlash,
		Element:            attributes.Dendro,
		Durability:         25,
		Mult:               skill[c.TalentLvlSkill()],
		CanBeDefenseHalted: true,
		IsDeployable:       true,
	}
	var c6Cb func(a info.AttackCB)
	if c.Base.Cons >= 6 {
		c6Triggered := false
		c6Cb = func(a info.AttackCB) {
			if c6Triggered || a.Target.Type() != info.TargettableEnemy {
				return
			}
			c6Triggered = true
			c.c6(a.Target)
		}
	}
	particleCB := c.makeParticleCB()
	points := [...]info.Point{c.throwPoint(p["aim_cm"]), c.throwPoint(p["return_cm"])}
	for i, hitmark := range skillHitmarks {
		c.Core.QueueAttack(
			ai,
			combat.NewCircleHitOnTarget(points[i], nil, 2),
			skillRelease,
			hitmark,
			c6Cb,
			particleCB,
		)
	}

	c.sproutShouldExtend = false
	c.sproutShouldProc = c.Base.Cons >= 2 && c.Base.Ascension >= 1
	if c.sproutShouldProc {
		// C2 checks reactions starting with the cast, including the windup.
		c.AddStatus(skillKey, skillReturn, false)
	} else {
		c.Core.Tasks.Add(func() {
			c.AddStatus(skillKey, skillReturn-skillRelease, false)
		}, skillRelease)
	}
	c.Core.Tasks.Add(func() {
		if !c.sproutShouldProc {
			return
		}
		src := c.Core.F
		c.sproutSrc = src
		duration := 180
		if c.sproutShouldExtend {
			duration += 180
		}
		c.AddStatus(sproutKey, duration, true)
		ai := c.a1AttackInfo()
		snap := c.Snapshot(&ai)
		c.QueueCharTask(func() {
			c.a1Ticks(src, snap)
		}, sproutHitmark)
	}, skillReturn)

	c.SetCDWithDelay(action.ActionSkill, 720, 20)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillFrames[action.ActionJump], // earliest cancel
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
		c.Core.QueueParticle(c.Base.Key.String(), 3, attributes.Dendro, c.ParticleDelay)
	}
}
