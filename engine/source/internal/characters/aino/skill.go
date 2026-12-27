package aino

import (
	"fmt"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	skillFrames   []int
	skillHitmarks = []int{15, 15 + 18}
	skillHitboxes = []float64{1.2, 3.5}
	skillOffsets  = []float64{0.0, 1.2}
)

const (
	particleICDKey = "aino-particle-icd"
)

func init() {
	skillFrames = frames.InitAbilSlice(52)
	skillFrames[action.ActionAttack] = 50
	skillFrames[action.ActionBurst] = 50
	skillFrames[action.ActionDash] = 39
	skillFrames[action.ActionJump] = 38
	skillFrames[action.ActionWalk] = 50
	skillFrames[action.ActionSwap] = 49
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	hold := min(600, max(0, p["hold"]))
	player := c.Core.Combat.Player()
	from, point := player.Pos(), c.Core.Combat.PrimaryTarget().Pos()
	// Ground-plane approximation. Aim is fixed at cast. Keep 2 m of
	// melee clearance and cap the throw at 10 m until measured.
	if cm := min(1000, p["aim_cm"]); cm > 0 {
		point = info.CalcOffsetPoint(from, info.Point{Y: float64(cm) / 100}, player.Direction())
	} else if d := from.Distance(point); d > 10 {
		point = from.Add(point.Sub(from).Scale(10 / d))
	}
	landing := from
	if d := from.Distance(point); d > 2 {
		landing = point.Add(from.Sub(point).Scale(2 / d))
	}
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagElementalArt,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Hydro,
		Durability: 25,
	}

	for i, v := range skill {
		ai.Abil = fmt.Sprintf("%v %v", "Musecatcher", i)
		ax := ai
		ax.Mult = v[c.TalentLvlSkill()]
		if i == 1 {
			ax.StrikeType = attacks.StrikeTypeBlunt
			ax.PoiseDMG = 60
			ax.HitlagHaltFrames = 0.03 * 60
			ax.HitlagFactor = 0.01
		}
		c.QueueCharTask(func() {
			ap := combat.NewCircleHitOnTarget(point, nil, skillHitboxes[i])
			if i == 1 {
				if landing != from {
					c.Core.MovePlayerBySkill(landing, false)
				}
				ap = combat.NewCircleHitOnTarget(player, info.Point{Y: skillOffsets[i]}, skillHitboxes[i])
			}
			c.Core.QueueAttack(ax, ap, 0, 0, c.particleCB, c.c4CB)
		}, skillHitmarks[i]+hold)
	}

	c.SetCDWithDelay(action.ActionSkill, 10*60, 13+hold)
	c.c1OnSkillBurst()

	return action.Info{
		Frames:          frames.NewAbilFuncWithOffset(skillFrames, hold),
		AnimationLength: skillFrames[action.InvalidAction] + hold,
		CanQueueAfter:   skillFrames[action.ActionJump] + hold, // earliest cancel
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
	c.Core.QueueParticle(c.Base.Key.String(), 3, attributes.Hydro, c.ParticleDelay)
}
