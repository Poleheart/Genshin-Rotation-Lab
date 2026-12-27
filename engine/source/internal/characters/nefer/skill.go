package nefer

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var skillFrames []int

const skillHitmark = 24

const particleICDKey = "nefer-particle-icd"

func init() {
	skillFrames = frames.InitAbilSlice(52)
	skillFrames[action.ActionAttack] = 26
	skillFrames[action.ActionCharge] = 29
	skillFrames[action.ActionDash] = 38
	skillFrames[action.ActionJump] = 38
	skillFrames[action.ActionSwap] = 25
	skillFrames[action.ActionBurst] = 38
	skillFrames[action.ActionWalk] = 34
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	ai := info.AttackInfo{
		ActorIndex:   c.Index(),
		Abil:         "Senet Strategy: Dance of a Thousand Nights",
		AttackTag:    attacks.AttackTagElementalArt,
		ICDTag:       attacks.ICDTagElementalArt,
		ICDGroup:     attacks.ICDGroupDefault,
		StrikeType:   attacks.StrikeTypeDefault,
		Element:      attributes.Dendro,
		HitlagFactor: 0.01,
		Durability:   25,
		Mult:         skill_att[c.TalentLvlSkill()],
		FlatDmg:      c.Stat(attributes.EM) * skill_em[c.TalentLvlSkill()],
	}

	// Preserve the cast frame and the EM term above. Only the hitbox and
	// the usual character snapshot use the landing frame. The optional
	// displacement is a test input, not a calibrated in-game dash length.
	advance := float64(min(max(0, p["rush_cm"]), 500)) / 100
	report := !info.HasMovementOverride(p)
	hit := info.AttackEvent{
		Info: ai, SourceFrame: c.Core.F, Callbacks: []info.AttackCBFunc{c.skillParticleCB},
	}
	c.Core.Tasks.Add(func() {
		player := c.Core.Combat.Player()
		if advance > 0 && c.Core.Player.Active() == c.Index() {
			to := player.Pos().Add(player.Direction().Scale(advance * c.MovementScale()))
			c.Core.MovePlayerBySkill(to, report)
		}
		hit.Pattern = combat.NewCircleHitOnTarget(player, info.Point{Y: 1}, 3)
		hit.Snapshot = c.Snapshot(&hit.Info)
		c.Core.QueueAttackEvent(&hit, 0)
	}, skillHitmark)
	c.AddStatus(shadowDanceKey, 9*60, true)
	c.traceCharges(c.Core.F, 3, "元素战技重置")
	c.phantasmCharges = 3
	c.startSeedWindow()
	c.SetCDWithDelay(action.ActionSkill, 9*60, 22)

	if c.Base.Cons >= 2 && c.Core.Player.GetMoonsignLevel() >= 2 {
		c.addVeilStacks(2)
	}

	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillFrames[action.ActionSwap],
		State:           action.SkillState,
	}, nil
}

func (c *char) skillParticleCB(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	if c.StatusIsActive(particleICDKey) {
		return
	}

	c.AddStatus(particleICDKey, 0.2*60, false)

	count := 2.0
	if c.Core.Rand.Float64() < 2.0/3 {
		count = 3
	}
	c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Dendro, c.ParticleDelay)
}
