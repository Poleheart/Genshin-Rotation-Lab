package lynette

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/internal/template/vacuum"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	skillPressFrames   []int
	skillHoldEndFrames []int
)

const (
	skillCD = 12 * 60

	skillPressHitmark        = 28
	skillPressAlignedHitmark = 58
	skillPressC6Start        = 17
	skillPressCDStart        = 26

	skillHoldShadowsignStart    = 17
	skillHoldShadowsignInterval = 0.1 * 60
	skillHoldEndHitmark         = 16
	skillHoldEndAlignedHitmark  = 44
	skillHoldEndC6Start         = 14 - 9 // 9f before cd start
	skillHoldEndCDStart         = 14

	particleICDKey = "lynette-particle-icd"
	particleICD    = 0.6 * 60
	particleCount  = 4

	skillAlignedICDKey = "lynette-aligned-icd"
	skillAlignedICD    = 10 * 60

	skillAbil = "Enigmatic Feint"
)

func init() {
	// Tap E
	skillPressFrames = frames.InitAbilSlice(58) // E -> Walk
	skillPressFrames[action.ActionAttack] = 43
	skillPressFrames[action.ActionSkill] = 44
	skillPressFrames[action.ActionBurst] = 45
	skillPressFrames[action.ActionDash] = 44
	skillPressFrames[action.ActionJump] = 43
	skillPressFrames[action.ActionSwap] = 42

	// Hold E
	skillHoldEndFrames = frames.InitAbilSlice(41) // Hold E -> Walk
	skillHoldEndFrames[action.ActionAttack] = 29
	skillHoldEndFrames[action.ActionSkill] = 29
	skillHoldEndFrames[action.ActionBurst] = 29
	skillHoldEndFrames[action.ActionDash] = 28
	skillHoldEndFrames[action.ActionJump] = 31
	skillHoldEndFrames[action.ActionSwap] = 27
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	hold := p["hold"]
	if hold > 0 {
		if hold > 150 {
			hold = 150
		}
		// min duration in e state: ~35f
		// max duration in e state: ~184f
		// -> offset of 34f to 1 <= hold <= 150
		return c.skillHold(hold + 34), nil
	}
	return c.skillPress(), nil
}

func (c *char) skillPress() action.Info {
	// press attack and aligned attack
	c.QueueCharTask(func() {
		c.Core.QueueAttack(
			c.skillAI,
			combat.NewBoxHitOnTarget(c.Core.Combat.Player(), info.Point{Y: -0.5}, 1.8, 4.5),
			0,
			0,
			c.particleCB,
			c.makeSkillHealAndDrainCB(),
		)
		c.skillAligned(skillPressAlignedHitmark - skillPressHitmark) // TODO: unsure about when the check for aligned cd happens
	}, skillPressHitmark)

	c.QueueCharTask(c.c6, skillPressC6Start)

	c.SetCDWithDelay(action.ActionSkill, skillCD, skillPressCDStart)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillPressFrames),
		AnimationLength: skillPressFrames[action.InvalidAction],
		CanQueueAfter:   skillPressFrames[action.ActionSwap],
		State:           action.SkillState,
	}
}

func (c *char) skillHold(duration int) action.Info {
	// Track a single opponent per cast. Release takes its own snapshot
	// before the attack callbacks run. Missing or lost marks are legal.
	var mark info.Target
	released := false
	var scan func()
	scan = func() {
		if released {
			return
		}
		mark = nil
		best := 8.0
		p := c.Core.Combat.Player().Pos()
		for _, e := range c.Core.Combat.Enemies() {
			if !e.IsAlive() {
				continue
			}
			d := e.Pos().Distance(p)
			if d < best || d == best && mark == nil {
				best = d
				mark = e
			}
		}
		c.QueueCharTask(scan, skillHoldShadowsignInterval)
	}
	c.QueueCharTask(scan, skillHoldShadowsignStart)
	c.QueueCharTask(func() {
		released = true
		if mark != nil {
			from, dest := c.Core.Combat.Player().Pos(), mark.Pos()
			d := dest.Distance(from)
			if !mark.IsAlive() || d > 8 {
				mark = nil
			} else if d > 2 {
				c.Core.MovePlayerBySkill(dest.Add(from.Sub(dest).Scale(2/d)), false)
			}
		}
		pull := func(a info.AttackCB) {
			if c.Base.Cons < 1 || mark == nil || a.Target != mark {
				return
			}
			center := mark.Pos()
			mark = nil
			vacuum.Start(c.Core, 1, 30, vacuum.Fixed(center), func(_, weight int) vacuum.Field {
				return vacuum.Field{Radius: 6, Inner: 1, Strength: 10, Attenuation: 3}
			})
		}
		c.Core.QueueAttack(
			c.skillAI,
			combat.NewBoxHitOnTarget(c.Core.Combat.Player(), info.Point{Y: -0.5}, 1.8, 5),
			0,
			0,
			c.particleCB,
			c.makeSkillHealAndDrainCB(),
			pull,
		)
		c.skillAligned(skillHoldEndAlignedHitmark - skillHoldEndHitmark) // TODO: unsure about when the check for aligned cd happens
	}, duration+skillHoldEndHitmark)

	c.QueueCharTask(c.c6, duration+skillHoldEndC6Start)

	c.SetCDWithDelay(action.ActionSkill, skillCD, duration+skillHoldEndCDStart)

	return action.Info{
		Frames:          func(next action.Action) int { return duration + skillHoldEndFrames[next] },
		AnimationLength: duration + skillHoldEndFrames[action.InvalidAction],
		CanQueueAfter:   duration + skillHoldEndFrames[action.ActionSwap],
		State:           action.SkillState,
	}
}

func (c *char) particleCB(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	if c.StatusIsActive(particleICDKey) {
		return
	}
	c.AddStatus(particleICDKey, particleICD, true)
	c.Core.QueueParticle(c.Base.Key.String(), particleCount, attributes.Anemo, c.ParticleDelay)
}

func (c *char) skillAligned(hitmark int) {
	if c.StatusIsActive(skillAlignedICDKey) {
		return
	}
	c.AddStatus(skillAlignedICDKey, skillAlignedICD, true)

	c.Core.QueueAttack(
		c.skillAlignedAI,
		combat.NewBoxHitOnTarget(c.Core.Combat.Player(), info.Point{Y: -0.3}, 1.2, 4.5),
		hitmark,
		hitmark,
	)
}

// When the Enigma Thrust hits an opponent, it will restore Lynette's HP based on her Max HP,
// and in the 4s afterward, she will lose a certain amount of HP per second.
func (c *char) makeSkillHealAndDrainCB() info.AttackCBFunc {
	done := false
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if done {
			return
		}
		done = true

		// heal
		c.Core.Player.Heal(info.HealInfo{
			Caller:  c.Index(),
			Target:  c.Index(),
			Message: skillAbil,
			Src:     0.25 * c.MaxHP(),
			Bonus:   c.Stat(attributes.Heal),
		})

		// drain
		// TODO: does this really stack?
		// TODO: proper frames for interval
		c.QueueCharTask(c.skillDrain(0), 1*60)
	}
}

func (c *char) skillDrain(count int) func() {
	return func() {
		c.Core.Player.Drain(info.DrainInfo{
			ActorIndex: c.Index(),
			Abil:       "Enigmatic Feint",
			Amount:     0.06 * c.CurrentHP(),
		})
		if count+1 < 4 {
			c.QueueCharTask(c.skillDrain(count+1), 1*60)
		}
	}
}
