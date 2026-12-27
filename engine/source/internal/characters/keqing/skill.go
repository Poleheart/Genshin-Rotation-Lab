package keqing

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	skillFrames       []int
	skillRecastFrames []int
)

const (
	skillHitmark       = 25
	skillRecastHitmark = 16
	stilettoKey        = "keqingstiletto"
	particleICDKey     = "keqing-particle-icd"
)

func init() {
	// skill -> x
	skillFrames = frames.InitAbilSlice(37)
	skillFrames[action.ActionAttack] = 36
	skillFrames[action.ActionSkill] = 35
	skillFrames[action.ActionDash] = 21
	skillFrames[action.ActionJump] = 21
	skillFrames[action.ActionSwap] = 28

	// skill (recast) -> x
	skillRecastFrames = frames.InitAbilSlice(43)
	skillRecastFrames[action.ActionAttack] = 42
	skillRecastFrames[action.ActionDash] = skillRecastHitmark
	skillRecastFrames[action.ActionJump] = skillRecastHitmark
	skillRecastFrames[action.ActionSwap] = 42
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	// check if stiletto is on-field
	if c.StatusDuration(stilettoKey) > 0 {
		return c.skillRecast(), nil
	}
	return c.skillFirst(p), nil
}

func (c *char) skillFirst(p map[string]int) action.Info {
	hold := max(0, min(600, p["hold"]))
	// The mark stays at its own point, even when the enemy or player moves.
	c.stiletto = c.Core.Combat.PrimaryTarget().Pos()
	if cm := min(1500, p["aim_cm"]); cm > 0 {
		player := c.Core.Combat.Player()
		c.stiletto = info.CalcOffsetPoint(player.Pos(), info.Point{Y: float64(cm) / 100}, player.Direction())
	}
	ai := info.AttackInfo{
		Abil:       "Stellar Restoration",
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Electro,
		Durability: 25,
		Mult:       skill[c.TalentLvlSkill()],
	}

	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.stiletto, nil, 1.6),
		skillHitmark+hold,
		skillHitmark+hold,
	)

	if c.Base.Cons >= 6 {
		c.c6("skill")
	}

	// spawn after cd and stays for 5s
	c.Core.Tasks.Add(func() { c.AddStatus(stilettoKey, 5*60, false) }, 20+hold)

	c.SetCDWithDelay(action.ActionSkill, 7*60+30, 20+hold)

	return action.Info{
		Frames:          frames.NewAbilFuncWithOffset(skillFrames, hold),
		AnimationLength: skillFrames[action.InvalidAction] + hold,
		CanQueueAfter:   skillFrames[action.ActionDash] + hold, // earliest cancel
		State:           action.SkillState,
	}
}

func (c *char) skillRecast() action.Info {
	from, dest := c.Core.Combat.Player().Pos(), c.stiletto
	// Approximate melee contact on the ground plane. No vertical movement.
	landing := from
	if d := from.Distance(dest); d > 1.5 {
		landing = dest.Add(from.Sub(dest).Scale(1.5 / d))
		c.Core.Tasks.Add(func() { c.Core.MovePlayerBySkill(landing, false) }, 3)
	}
	// C1 DMG happens before Recast DMG
	if c.Base.Cons >= 1 {
		ai := info.AttackInfo{
			Abil:       "Stellar Restoration (C1)",
			ActorIndex: c.Index(),
			AttackTag:  attacks.AttackTagElementalArtHold,
			ICDTag:     attacks.ICDTagElementalArt,
			ICDGroup:   attacks.ICDGroupDefault,
			StrikeType: attacks.StrikeTypeDefault,
			Element:    attributes.Electro,
			Durability: 25,
			Mult:       .5,
		}
		// 2 dmg instances at start and end
		c.Core.QueueAttack(
			ai,
			combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 2),
			3,
			3,
		)
		c.Core.QueueAttack(
			ai,
			combat.NewCircleHitOnTarget(landing, nil, 2),
			skillRecastHitmark,
			skillRecastHitmark,
		)
	}

	ai := info.AttackInfo{
		Abil:             "Stellar Restoration (Slashing)",
		ActorIndex:       c.Index(),
		AttackTag:        attacks.AttackTagElementalArt,
		ICDTag:           attacks.ICDTagElementalArt,
		ICDGroup:         attacks.ICDGroupDefault,
		StrikeType:       attacks.StrikeTypeSlash,
		Element:          attributes.Electro,
		Durability:       50,
		Mult:             skillPress[c.TalentLvlSkill()],
		HitlagHaltFrames: 0.09 * 60,
		HitlagFactor:     0.01,
	}

	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(dest, nil, 3),
		skillRecastHitmark,
		skillRecastHitmark,
		c.particleCB,
	)

	// add electro infusion
	c.a1()

	// despawn stiletto
	c.DeleteStatus(stilettoKey)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillRecastFrames),
		AnimationLength: skillRecastFrames[action.InvalidAction],
		CanQueueAfter:   skillRecastFrames[action.ActionDash], // earliest cancel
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
	c.AddStatus(particleICDKey, 0.6*60, true)

	count := 2.0
	if c.Core.Rand.Float64() < 0.5 {
		count = 3
	}
	c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Electro, c.ParticleDelay)
}
