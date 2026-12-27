package kazuha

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
	skillPressFrames [][]int
	skillHoldFrames  [][]int
)

const (
	skillPressHitmark = 10
	skillPressRadius  = 5
	skillPressCDStart = 8
	skillHoldHitmark  = 33
	skillHoldRadius   = 9
	skillHoldCDStart  = 31
	particleICDKey    = "kazuha-particle-icd"
)

func init() {
	// Tap E
	skillPressFrames = make([][]int, 2)
	// Tap E -> X
	skillPressFrames[0] = frames.InitAbilSlice(77) // averaged all abils
	skillPressFrames[0][action.ActionHighPlunge] = 24
	// Tap E (Glide Cancel) -> X
	skillPressFrames[1] = frames.InitAbilSlice(69)
	skillPressFrames[1][action.ActionBurst] = 61
	skillPressFrames[1][action.ActionDash] = 61
	skillPressFrames[1][action.ActionJump] = 59
	skillPressFrames[1][action.ActionSwap] = 60

	// Hold E
	skillHoldFrames = make([][]int, 2)
	// Hold E -> X
	skillHoldFrames[0] = frames.InitAbilSlice(175) // averaged all abils
	skillHoldFrames[0][action.ActionHighPlunge] = 58
	// Hold E (Glide Cancel) -> X
	skillHoldFrames[1] = frames.InitAbilSlice(160)
	skillHoldFrames[1][action.ActionAttack] = 158
	skillHoldFrames[1][action.ActionBurst] = 159
	skillHoldFrames[1][action.ActionSwap] = 155
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	hold := p["hold"]
	glide := min(max(p["glide_cancel"], 0), 1)

	c.a1Absorb = attributes.NoElement

	// C4 checks the energy at cast time, before elemental particles arrive.
	if c.Base.Cons >= 4 && c.Energy < 45 {
		refund := 3.0
		if hold != 0 {
			refund = 4
		}
		c.AddEnergy("kazuha-c4", refund)
	}

	at := vacuum.Fixed(c.Core.Combat.Player().Pos())
	if hold == 0 {
		pull := vacuum.Field{Radius: 6, Inner: .5, Strength: 4, Attenuation: 2, Reversed: true}
		vacuum.Start(c.Core, skillPressHitmark+1, 30, at, pull.UpTo(150))
		return c.skillPress(glide), nil
	}
	windup := vacuum.Field{Radius: 10, Inner: 3, Strength: 3.5, Attenuation: 2, Reversed: true}
	vacuum.Start(c.Core, 1, skillHoldHitmark-1, at, windup.UpTo(150))
	vacuum.Start(c.Core, skillHoldHitmark+1, 30, at, func(_, w int) vacuum.Field {
		switch {
		case w < 100:
			return vacuum.Field{Radius: 10, Inner: 1.2, Strength: 10, Attenuation: 3, Reversed: true}
		case w <= 150:
			return vacuum.Field{Radius: 10, Inner: 1, Strength: 20, Attenuation: 4, Reversed: true}
		default:
			return vacuum.Field{}
		}
	})
	return c.skillHold(glide), nil
}

func (c *char) makeParticleCB(count float64) info.AttackCBFunc {
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if c.StatusIsActive(particleICDKey) {
			return
		}
		c.AddStatus(particleICDKey, 0.2*60, true)
		c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Anemo, c.ParticleDelay)
	}
}

func (c *char) skillPress(glide int) action.Info {
	c.a1AbsorbCheckLocation = combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, skillPressRadius)
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Chihayaburu (Press)",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Anemo,
		Durability: 25,
		Mult:       skill[c.TalentLvlSkill()],
	}
	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, skillPressRadius),
		0,
		skillPressHitmark,
		c.makeParticleCB(3),
	)
	if c.Base.Ascension >= 1 {
		c.Core.Tasks.Add(c.absorbCheckA1(c.Core.F, 0, int(skillPressHitmark/6)), 1)
	}

	cd := 360
	if c.Base.Cons >= 1 {
		cd = 324
	}
	if c.Base.Cons >= 6 {
		// TODO: when does the infusion kick in?
		// -> For now, assume that it starts on hitmark.
		c.Core.Tasks.Add(func() {
			c.c6()
		}, skillPressHitmark)
	}

	c.SetCDWithDelay(action.ActionSkill, cd, skillPressCDStart)

	shortestAction := action.ActionHighPlunge
	if glide == 1 {
		shortestAction = action.ActionJump
	}
	return action.Info{
		Frames:          frames.NewAbilFunc(skillPressFrames[glide]),
		AnimationLength: skillPressFrames[glide][action.InvalidAction],
		CanQueueAfter:   skillPressFrames[glide][shortestAction], // earliest cancel
		State:           action.SkillState,
	}
}

func (c *char) skillHold(glide int) action.Info {
	c.a1AbsorbCheckLocation = combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, skillHoldRadius)
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Chihayaburu (Hold)",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Anemo,
		Durability: 50,
		Mult:       skillHold[c.TalentLvlSkill()],
	}
	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, skillHoldRadius),
		0,
		skillHoldHitmark,
		c.makeParticleCB(4),
	)
	if c.Base.Ascension >= 1 {
		c.Core.Tasks.Add(c.absorbCheckA1(c.Core.F, 0, int(skillHoldHitmark/6)), 1)
	}

	cd := 540
	if c.Base.Cons >= 1 {
		cd = 486
	}
	if c.Base.Cons >= 6 {
		// TODO: when does the infusion kick in?
		// -> For now, assume that it starts on hitmark.
		c.Core.Tasks.Add(func() {
			c.c6()
		}, skillHoldHitmark)
	}

	c.SetCDWithDelay(action.ActionSkill, cd, skillHoldCDStart)

	shortestAction := action.ActionHighPlunge
	if glide == 1 {
		shortestAction = action.ActionSwap
	}
	return action.Info{
		Frames:          frames.NewAbilFunc(skillHoldFrames[glide]),
		AnimationLength: skillHoldFrames[glide][action.InvalidAction],
		CanQueueAfter:   skillHoldFrames[glide][shortestAction], // earliest cancel
		State:           action.SkillState,
	}
}
