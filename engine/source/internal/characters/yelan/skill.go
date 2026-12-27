package yelan

import (
	"slices"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

var skillFrames []int

const (
	skillHitmark        = 35
	particleICDKey      = "yelan-particle-icd"
	skillTargetCountTag = "marked"
	skillHoldDuration   = "hold_length"
	skillDashing        = "yelan-lifeline-running"
	skillRecovery       = "yelan-lifeline-recovery"
	skillMarkedTag      = "yelan-skill-marked"
)

func init() {
	skillFrames = frames.InitAbilSlice(42)
	skillFrames[action.ActionBurst] = 41
	skillFrames[action.ActionDash] = 41
	skillFrames[action.ActionJump] = 41
	skillFrames[action.ActionSwap] = 40
}

/*
*
Fires off a Lifeline that tractors her in rapidly, entangling and marking opponents along its path.
When her rapid movement ends, the Lifeline will explode, dealing Hydro DMG to the marked opponents based on Yelan's Max HP.
*
*/
func (c *char) Skill(p map[string]int) (action.Info, error) {
	// Only a tap follows a straight segment. A held Lifeline can be steered
	// by the player and retains its manually specified target count.
	hold := min(180, max(0, p[skillHoldDuration]))
	detonate := skillHitmark + hold
	var path *core.SkillPath
	if hold == 0 {
		travel := c.SkillDistance(p, "rush_cm", 0, 1200)
		distance := travel
		if distance == 0 {
			distance = c.SweepLength(p, 600)
		}
		path = c.Core.TravelBySkill(c.Index(), core.SkillTravel{
			Delta:  c.Core.Combat.Player().Direction().Scale(distance * c.MovementScale()),
			Frames: skillHitmark, Radius: 1.2, TraceOnly: travel == 0, Report: !info.HasMovementOverride(p),
		})
	}
	c.AddStatus(skillDashing, detonate, false)
	c.AddStatus(skillRecovery, skillFrames[action.InvalidAction]+hold, false)
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Lingering Lifeline",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Hydro,
		Durability: 25,
		Mult:       0,
		FlatDmg:    skill[c.TalentLvlSkill()] * c.MaxHP(),
	}

	// clear all existing tags
	for _, t := range c.Core.Combat.Enemies() {
		if e, ok := t.(*enemy.Enemy); ok {
			e.SetTag(skillMarkedTag, 0)
		}
	}

	// A specified tap path marks all contacts unless the author sets a cap.
	// Stationary taps and manually steered holds retain their old default.
	marked, specified := p[skillTargetCountTag]
	if !specified || marked == -1 {
		marked = 1
		if hold == 0 && p["rush_cm"] > 0 {
			marked = 128
		}
	}
	marked = min(128, max(0, marked))
	added := 0
	c.Core.Tasks.Add(func() {
		if c.StatusDuration("yelanc4") <= 0 {
			c.c4count = 0
		}
		for _, t := range c.Core.Combat.Enemies() {
			if marked == 0 {
				break
			}
			e, ok := t.(*enemy.Enemy)
			// Only characters actually marked at this frame count towards C4.
			if !ok || !e.IsAlive() || hold == 0 && (path == nil || !slices.Contains(path.Contacts, t)) {
				continue
			}
			e.SetTag(skillMarkedTag, 1)
			c.Core.Log.NewEvent("marked by Lifeline", glog.LogCharacterEvent, c.Index()).
				Write("target", e.Key())
			marked--
			added++
			if c.Base.Cons >= 4 {
				c.c4count = min(4, c.c4count+1)
				c.AddStatus("yelanc4", 25*60, true)
			}
		}
	}, detonate)

	cb := func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		// check for breakthrough
		if c.Core.Rand.Float64() < 0.34 {
			c.breakthrough = true
			c.Core.Log.NewEvent("breakthrough state added", glog.LogCharacterEvent, c.Index())
		}
		// TODO: icd on this??
		if c.StatusIsActive(burstKey) {
			c.summonExquisiteThrow()
			c.Core.Log.NewEvent("yelan burst on skill", glog.LogCharacterEvent, c.Index())
		}
	}

	// add a task to loop through targets and deal damage if marked
	c.Core.Tasks.Add(func() {
		for _, t := range c.Core.Combat.Enemies() {
			e, ok := t.(*enemy.Enemy)
			if !ok {
				continue
			}
			if !e.IsAlive() || e.GetTag(skillMarkedTag) == 0 {
				continue
			}
			e.SetTag(skillMarkedTag, 0)
			c.Core.Log.NewEvent("damaging marked target", glog.LogCharacterEvent, c.Index()).
				Write("target", e.Key())

			c.Core.QueueAttack(ai, combat.NewSingleTargetHit(e.Key()), 1, 1, c.particleCB, cb)
		}

		// activate c4 if relevant
		// TODO: check if this is accurate
		if c.Base.Cons >= 4 && added > 0 {
			m := make([]float64, attributes.EndStatType)
			m[attributes.HPP] = float64(c.c4count) * 0.1
			if m[attributes.HPP] > 0.4 {
				m[attributes.HPP] = 0.4
			}
			c.Core.Log.NewEvent("c4 activated", glog.LogCharacterEvent, c.Index()).
				Write("enemies count", c.c4count)
			for _, char := range c.Core.Player.Chars() {
				char.AddStatMod(character.StatMod{
					Base:         modifier.NewBaseWithHitlag("yelan-c4", 25*60),
					AffectedStat: attributes.HPP,
					Amount: func() []float64 {
						return m
					},
				})
			}
		}
	}, detonate)

	c.SetCDWithDelay(action.ActionSkill, 600, detonate-2)

	return action.Info{
		Frames:          frames.NewAbilFuncWithOffset(skillFrames, hold),
		AnimationLength: skillFrames[action.InvalidAction] + hold,
		CanQueueAfter:   skillFrames[action.ActionSwap] + hold, // earliest cancel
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
	c.AddStatus(particleICDKey, 0.3*60, true)
	c.Core.QueueParticle(c.Base.Key.String(), 4, attributes.Hydro, c.ParticleDelay) // TODO: this used to be 82?
}
