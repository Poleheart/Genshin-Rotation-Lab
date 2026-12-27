package ayato

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var skillFrames []int

func init() {
	skillFrames = frames.InitAbilSlice(21)
}

const skillBuffKey = "soukaikanka"

func (c *char) Skill(p map[string]int) (action.Info, error) {
	// Keep an explicit timing override for recorded rotations. Otherwise
	// look for an enemy near the original position from frame 35 on.
	const formed, lifetime = 35, 360
	delay := min(lifetime, p["illusion_delay"])
	first := max(formed, delay)
	radiusCM, ok := p["illusion_range_cm"]
	if !ok {
		radiusCM = 350
	}
	searchRadius := float64(min(1000, max(1, radiusCM))) / 100

	ai := info.AttackInfo{
		Abil:       "Kamisato Art: Kyouka",
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagElementalArt,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Hydro,
		Durability: 25,
		Mult:       skill[c.TalentLvlSkill()],
	}

	point := c.Core.Combat.Player().Pos()
	area := combat.NewCircleHitOnTarget(point, nil, 3.5)
	probe := combat.NewCircleHitOnTarget(point, nil, searchRadius)
	c.a1OnSkill()
	// Estimated two-metre step. The illusion does not follow this movement.
	c.QueueSkillSlide(p, skillFrames[action.ActionDash], 200)
	live := true
	c.Core.Combat.Scene.Summon(c.Index(), "水影", point, probe.Shape, func() bool { return live })
	deadline := c.Core.F + lifetime
	var check func()
	check = func() {
		if delay <= 0 && c.Core.F < deadline && len(c.Core.Combat.EnemiesWithinArea(probe, nil)) == 0 {
			c.Core.Tasks.Add(check, 1)
			return
		}
		live = false
		c.Core.QueueAttack(ai, area, 0, 0)
		c.a1OnExplosion()
	}
	c.Core.Tasks.Add(check, first)

	// start skill buff on cast
	c.AddStatus(skillBuffKey, 6*60, true)
	// figure out atk buff
	if c.Base.Cons >= 6 {
		c.c6Ready = true
	}
	c.SetCD(action.ActionSkill, 12*60)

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
	c.AddStatus(particleICDKey, 1.9*60, true)

	count := 1.0
	if c.Core.Rand.Float64() < 0.5 {
		count = 2
	}
	c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Hydro, c.ParticleDelay) // TODO: this used to be 80 for particle delay
}

func (c *char) skillStacks(ac info.AttackCB) {
	if c.stacks < c.stacksMax {
		c.stacks++
		c.Core.Log.NewEvent("gained namisen stack", glog.LogCharacterEvent, c.Index()).
			Write("stacks", c.stacks)
	}
}

func (c *char) onExitField() {
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
		// do nothing if previous char wasn't ayato
		prev := args[0].(int)
		if prev != c.Index() {
			return
		}
		// clear skill status on field exit
		c.stacks = 0
		c.DeleteStatus(skillBuffKey)
		// queue up a4
		c.Core.Tasks.Add(c.a4, 60)
	}, "ayato-exit")
}
