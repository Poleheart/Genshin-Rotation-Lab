package yunjin

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

var (
	skillFrames   [][]int
	skillHitmarks = []int{13, 50, 93}
	skillCDStarts = []int{11, 48, 90}
)

const particleICDKey = "yunjin-particle-icd"

func init() {
	skillFrames = make([][]int, 3)

	// Tap E
	skillFrames[0] = frames.InitAbilSlice(62) // Tap E -> N1/Q
	skillFrames[0][action.ActionDash] = 49    // Tap E -> D
	skillFrames[0][action.ActionJump] = 48    // Tap E -> J
	skillFrames[0][action.ActionSwap] = 59    // Tap E -> Swap

	// Hold E Lv. 1
	skillFrames[1] = frames.InitAbilSlice(97) // Hold E Lv. 1 -> Q
	skillFrames[1][action.ActionAttack] = 96  // Hold E Lv. 1 -> N1
	skillFrames[1][action.ActionDash] = 85    // Hold E Lv. 1 -> D
	skillFrames[1][action.ActionJump] = 85    // Hold E Lv. 1 -> J
	skillFrames[1][action.ActionSwap] = 95    // Hold E Lv. 1 -> Swap

	// Hold E Lv. 2
	skillFrames[2] = frames.InitAbilSlice(141) // Hold E Lv. 2 -> Q
	skillFrames[2][action.ActionAttack] = 140  // Hold E Lv. 2 -> N1
	skillFrames[2][action.ActionDash] = 129    // Hold E Lv. 2 -> D
	skillFrames[2][action.ActionJump] = 129    // Hold E Lv. 2 -> J
	skillFrames[2][action.ActionSwap] = 138    // Hold E Lv. 2 -> Swap
}

// An omitted perfect parameter checks actual hits. An explicit zero
// disables the check, while one requests a counter at the first frame.
func (c *char) Skill(p map[string]int) (action.Info, error) {
	level := min(max(p["hold"], 0), 2)
	perfect, supplied := p["perfect"]
	anim := level
	if c.Base.Ascension >= 1 && perfect == 1 {
		anim, level = 0, 2
	}
	count := 2.
	if level == 1 && c.Core.Rand.Float64() >= 0.5 {
		count = 3
	}
	hitDelay := skillHitmarks[anim]
	guard := &shield.Tmpl{
		ActorIndex: c.Index(), Target: c.Index(), Src: c.Core.F,
		Name: "Opening Flourish (Shield)", ShieldType: shield.YunjinSkill,
		HP:  skillShieldPct[c.TalentLvlSkill()]*c.MaxHP() + skillShieldFlat[c.TalentLvlSkill()],
		Ele: attributes.Geo, Expires: c.Core.F + hitDelay,
	}
	c.Core.Player.Shields.Add(guard)
	cd := 9 * 60
	if c.Base.Cons >= 1 {
		cd = 443
	}
	c.finishGuard = nil
	start, offset := c.Core.F, 0
	// The first valid hit advances both pending tasks together. A tap
	// keeps its normal release, but uses the full charge multiplier.
	schedule := func() {
		ticket := anim
		c.Core.Tasks.Add(func() {
			if ticket == anim {
				c.SetCD(action.ActionSkill, cd)
			}
		}, skillCDStarts[anim])
		c.Core.Tasks.Add(func() {
			if ticket != anim {
				return
			}
			c.finishGuard = nil
			c.flourish(level, count)
		}, skillHitmarks[anim])
	}
	schedule()
	if c.Base.Ascension >= 1 && (!supplied || perfect < 0) {
		c.finishGuard = func() {
			age := c.Core.F - start
			if age < 0 || age >= 18 || anim == 0 && age >= 12 || c.Core.Player.CurrentStateStart() != start {
				return
			}
			c.finishGuard = nil
			level = 2
			if anim == 0 {
				return
			}
			anim, offset = 0, age
			guard.Expires = c.Core.F + skillHitmarks[0]
			c.Core.Player.SetActionLength(age+skillFrames[0][action.InvalidAction], age+skillFrames[0][action.ActionJump])
			schedule()
		}
	}
	return action.Info{
		Frames:          func(next action.Action) int { return offset + skillFrames[anim][next] },
		AnimationLength: skillFrames[anim][action.InvalidAction],
		CanQueueAfter:   skillFrames[anim][action.ActionJump],
		State:           action.SkillState,
	}, nil
}

func (c *char) flourish(chargeLevel int, count float64) {
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Opening Flourish (Press)",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeSpear,
		Element:            attributes.Geo,
		Durability:         50,
		Mult:               skillDmg[chargeLevel][c.TalentLvlSkill()],
		UseDef:             true,
		HitlagFactor:       0.01,
		CanBeDefenseHalted: true,
	}

	radius := 4.
	switch chargeLevel {
	case 0:
		ai.HitlagHaltFrames = 0.06 * 60
	case 1:
		ai.Abil = "Opening Flourish (Level 1)"
		ai.HitlagHaltFrames = 0.09 * 60
		radius = 6
	case 2:
		ai.Abil = "Opening Flourish (Level 2)"
		ai.HitlagHaltFrames = 0.12 * 60
		ai.Durability = 100
		count = 3
		radius = 8
	}
	c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, radius), 0, 0, c.makeParticleCB(count))
}

func (c *char) makeParticleCB(count float64) info.AttackCBFunc {
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if c.StatusIsActive(particleICDKey) {
			return
		}
		c.AddStatus(particleICDKey, 0.3*60, true)
		c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Geo, c.ParticleDelay)
	}
}
