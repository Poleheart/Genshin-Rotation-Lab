package candace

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
	skillHitmarks = []int{16, 91}
	skillCDStarts = []int{14, 89}
	skillCD       = []int{360, 540}
	skillHitboxes = [][]float64{{3, 4.5}, {4}}
	skillOffsets  = []float64{-0.1, 0.3}
)

const particleICDKey = "candace-particle-icd"

func init() {
	skillFrames = make([][]int, 2)
	// Tap E
	skillFrames[0] = frames.InitAbilSlice(26)
	skillFrames[0][action.ActionBurst] = 25
	skillFrames[0][action.ActionSwap] = 25
	// Hold E
	skillFrames[1] = frames.InitAbilSlice(113)
	skillFrames[1][action.ActionAttack] = 112
	skillFrames[1][action.ActionBurst] = 112
	skillFrames[1][action.ActionJump] = 111
	skillFrames[1][action.ActionSwap] = 110
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	chargeLevel := 0
	forced, supplied := p["perfect"]
	if p["hold"] != 0 || forced > 0 {
		chargeLevel = 1
	}
	const lead = 55
	windup := 0
	if forced > 0 && c.Base.Ascension >= 1 {
		windup = lead
	}
	c.finishGuard = nil
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Sacred Rite: Heron's Sanctum",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeBlunt,
		Element:            attributes.Hydro,
		Durability:         25,
		FlatDmg:            skillDmg[chargeLevel][c.TalentLvlSkill()] * c.MaxHP(),
		HitlagFactor:       0.01,
		HitlagHaltFrames:   0.05 * 60,
		CanBeDefenseHalted: true,
	}

	var ap info.AttackPattern
	var particleCount float64
	hitmark := skillHitmarks[chargeLevel] - windup
	switch chargeLevel {
	case 0:
		ai.PoiseDMG = 150
		ap = combat.NewBoxHitOnTarget(
			c.Core.Combat.Player(),
			info.Point{Y: skillOffsets[chargeLevel]},
			skillHitboxes[chargeLevel][0],
			skillHitboxes[chargeLevel][1],
		)
		particleCount = 2
	case 1:
		ai.PoiseDMG = 300
		ai.Abil = "Sacred Rite: Heron's Sanctum (Charged)"
		ap = combat.NewCircleHitOnTarget(
			c.Core.Combat.Player(),
			info.Point{Y: skillOffsets[chargeLevel]},
			skillHitboxes[chargeLevel][0],
		)
		particleCount = 3
	}

	queueHit := func(delay int) {
		c.Core.QueueAttack(
			ai,
			ap,
			delay,
			delay,
			func(_ info.AttackCB) {
				if c.Base.Cons >= 2 {
					c.c2()
				}
			},
			c.makeParticleCB(particleCount),
		)

		// Add shield until skill unleashed (treated as frame when attack hits)
	}
	guard := &shield.Tmpl{
		ActorIndex: c.Index(),
		Target:     c.Index(),
		Src:        c.Core.F,
		Name:       "Sacred Rite: Heron's Sanctum (Shield)",
		ShieldType: shield.CandaceSkill,
		HP:         skillShieldPct[c.TalentLvlSkill()]*c.MaxHP() + skillShieldFlat[c.TalentLvlSkill()],
		Ele:        attributes.Hydro,
		Expires:    c.Core.F + hitmark,
	}
	c.Core.Player.Shields.Add(guard)

	cd := skillCD[chargeLevel]
	if c.Base.Cons >= 4 {
		cd = skillCD[0]
	}
	// While holding, keep the action, cooldown and guard in step with
	// the actual release. A later hit cannot advance the counter twice.
	if chargeLevel == 1 && c.Base.Ascension >= 1 && (!supplied || forced < 0) {
		start := c.Core.F
		schedule := func(advance int, age int) {
			c.Core.Tasks.Add(func() {
				if windup == advance {
					c.SetCD(action.ActionSkill, cd)
				}
			}, skillCDStarts[1]-advance-age)
			c.Core.Tasks.Add(func() {
				if windup == advance {
					c.finishGuard = nil
					queueHit(0)
				}
			}, skillHitmarks[1]-advance-age)
		}
		schedule(0, 0)
		c.finishGuard = func() {
			age := c.Core.F - start
			if age < 0 || age >= lead || c.Core.Player.CurrentStateStart() != start {
				return
			}
			windup = lead - age
			guard.Expires = start + skillHitmarks[1] - windup
			c.Core.Player.SetActionLength(skillFrames[1][action.InvalidAction]-windup, skillFrames[1][action.ActionSwap]-windup)
			schedule(windup, age)
		}
	} else {
		queueHit(hitmark)
		c.SetCDWithDelay(action.ActionSkill, cd, skillCDStarts[chargeLevel]-windup)
	}

	return action.Info{
		Frames:          func(next action.Action) int { return skillFrames[chargeLevel][next] - windup },
		AnimationLength: skillFrames[chargeLevel][action.InvalidAction] - windup,
		CanQueueAfter:   skillFrames[chargeLevel][action.ActionSwap] - windup, // earliest cancel
		State:           action.SkillState,
	}, nil
}

func (c *char) makeParticleCB(particleCount float64) info.AttackCBFunc {
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if c.StatusIsActive(particleICDKey) {
			return
		}
		c.AddStatus(particleICDKey, 0.5*60, true)
		c.Core.QueueParticle(c.Base.Key.String(), particleCount, attributes.Hydro, c.ParticleDelay)
	}
}
