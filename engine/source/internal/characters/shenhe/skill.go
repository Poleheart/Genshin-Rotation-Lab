package shenhe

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

var (
	skillPressFrames []int
	skillHoldFrames  []int
)

const (
	skillPressCDStart  = 2
	skillPressHitmark  = 4
	skillHoldCDStart   = 31
	skillHoldHitmark   = 33
	holdParticleICDKey = "shenhe-hold-particle-icd"
	quillKey           = "shenhe-quill"
)

func init() {
	// skill (press) -> x
	skillPressFrames = frames.InitAbilSlice(38) // walk
	skillPressFrames[action.ActionAttack] = 27
	skillPressFrames[action.ActionSkill] = 27
	skillPressFrames[action.ActionBurst] = 27
	skillPressFrames[action.ActionDash] = 21
	skillPressFrames[action.ActionJump] = 21
	skillPressFrames[action.ActionSwap] = 27

	// skill (hold) -> x
	// TODO: skill (hold) -> skill (hold) is 52 frames.
	skillHoldFrames = frames.InitAbilSlice(78) // walk
	skillHoldFrames[action.ActionAttack] = 45
	skillHoldFrames[action.ActionSkill] = 45 // assume skill (press)
	skillHoldFrames[action.ActionBurst] = 45
	skillHoldFrames[action.ActionDash] = 38
	skillHoldFrames[action.ActionJump] = 39
	skillHoldFrames[action.ActionSwap] = 44
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	if p["hold"] != 0 {
		return c.skillHold(), nil
	}
	return c.skillPress(p), nil
}

func (c *char) skillPress(p map[string]int) action.Info {
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Spring Spirit Summoning (Press)",
		AttackTag:          attacks.AttackTagElementalArt,
		ICDTag:             attacks.ICDTagNone,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeSpear,
		Element:            attributes.Cryo,
		Durability:         25,
		Mult:               skillPress[c.TalentLvlSkill()],
		HitlagFactor:       0.01,
		CanBeDefenseHalted: true,
		IsDeployable:       true,
	}

	// Model the tap as a forward sweep. The old target-centred circle
	// could hit an arbitrarily distant enemy. Keep its 0.8 m half-width.
	// The optional horizontal step is separate from the damage footprint.
	advance := float64(min(max(0, p["rush_cm"]), 600)) / 100
	report := !info.HasMovementOverride(p)
	c.Core.Tasks.Add(func() {
		body := c.Core.Combat.Player()
		snap := c.Snapshot(&ai)
		snap.Stats[attributes.DmgP] += c.c4()
		area := combat.NewBoxHitOnTarget(body, nil, 1.6, 6)
		c.Core.QueueAttackWithSnap(ai, snap, area, 0, c.makePressParticleCB())
		if advance > 0 && c.Core.Player.Active() == c.Index() {
			to := body.Pos().Add(body.Direction().Scale(advance * c.MovementScale()))
			c.Core.MovePlayerBySkill(to, report)
		}
	}, skillPressHitmark)

	c.Core.Tasks.Add(func() {
		for _, other := range c.Core.Player.Chars() {
			other.AddStatus(quillKey, 10*60, true) // 10 sec duration
			other.SetTag(quillKey, 5)              // 5 quill on press
		}
		c.Core.NotifyGrant(c.Index(), "shenhe.quill", 5, 600, false)
		c.a4PressBuff()
	}, skillPressCDStart+1)

	c.SetCDWithDelay(action.ActionSkill, 10*60, skillPressCDStart)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillPressFrames),
		AnimationLength: skillPressFrames[action.InvalidAction],
		CanQueueAfter:   skillPressFrames[action.ActionDash], // earliest cancel
		State:           action.SkillState,
	}
}

func (c *char) makePressParticleCB() info.AttackCBFunc {
	done := false
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if done {
			return
		}
		done = true // One particle packet per cast, shared by every target hit.
		// Skill actually moves you in game - actual catch is anywhere from 90-110 frames, take 100 as an average
		c.Core.QueueParticle(c.Base.Key.String(), 3, attributes.Cryo, c.ParticleDelay)
	}
}

func (c *char) skillHold() action.Info {
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Spring Spirit Summoning (Hold)",
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeSlash,
		Element:    attributes.Cryo,
		Durability: 50,
		Mult:       skillHold[c.TalentLvlSkill()],
	}

	c.Core.Tasks.Add(func() {
		snap := c.Snapshot(&ai)
		snap.Stats[attributes.DmgP] += c.c4()
		c.Core.QueueAttackWithSnap(
			ai,
			snap,
			combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1.5}, 4),
			0,
			c.holdParticleCB,
		)
	}, skillHoldHitmark)

	c.Core.Tasks.Add(func() {
		for _, other := range c.Core.Player.Chars() {
			other.AddStatus(quillKey, 15*60, true) // 15 sec duration
			other.SetTag(quillKey, 7)              // 7 quill on hold
		}
		c.Core.NotifyGrant(c.Index(), "shenhe.quill", 7, 900, true)
		c.a4HoldBuff()
	}, skillHoldCDStart+1)

	c.SetCDWithDelay(action.ActionSkill, 15*60, skillHoldCDStart+1)

	return action.Info{
		Frames:          frames.NewAbilFunc(skillHoldFrames),
		AnimationLength: skillHoldFrames[action.InvalidAction],
		CanQueueAfter:   skillHoldFrames[action.ActionDash], // earliest cancel
		State:           action.SkillState,
	}
}

func (c *char) holdParticleCB(a info.AttackCB) {
	if a.Target.Type() != info.TargettableEnemy {
		return
	}
	if c.StatusIsActive(holdParticleICDKey) {
		return
	}
	c.AddStatus(holdParticleICDKey, 0.5*60, true)
	// Particle spawn timing is a bit later than press E
	c.Core.QueueParticle(c.Base.Key.String(), 4, attributes.Cryo, c.ParticleDelay)
}

func (c *char) quillDamageMod() {
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		atk := args[1].(*info.AttackEvent)
		if s := c.Core.Rules; s.Managed("shenhe.quill") {
			// System requests do not necessarily carry a playable actor.
			if atk.Info.ActorIndex < 0 || atk.Info.ActorIndex >= len(c.Core.Player.Chars()) {
				return
			}
			char := c.Core.Player.ByIndex(atk.Info.ActorIndex)
			if !char.StatusIsActive(quillKey) {
				return
			}
			provided, err := s.ProvideNative(atk.Rule, "shenhe.quill", c.Index())
			if err != nil {
				if c.Core.GraphErr == nil {
					c.Core.GraphErr = err
				}
				return
			}
			if provided.Applied {
				atk.Info.FlatDmg += provided.Value
				char.SetTag(quillKey, provided.Remaining)
				if c.Base.Cons >= 4 {
					atk.Callbacks = append(atk.Callbacks, c.c4CB)
				}
			}
			return
		}
		consumeStack := true
		if atk.Info.Element != attributes.Cryo {
			return
		}

		switch atk.Info.AttackTag {
		case attacks.AttackTagElementalBurst:
		case attacks.AttackTagElementalArt:
		case attacks.AttackTagElementalArtHold:
		case attacks.AttackTagNormal:
			consumeStack = c.Base.Cons < 6
		case attacks.AttackTagExtra:
			consumeStack = c.Base.Cons < 6
		case attacks.AttackTagPlunge:
		default:
			return
		}

		char := c.Core.Player.ByIndex(atk.Info.ActorIndex)

		if !char.StatusIsActive(quillKey) {
			return
		}

		if char.Tags[quillKey] > 0 {
			amt := skillpp[c.TalentLvlSkill()] * c.TotalAtk()
			before := char.Tags[quillKey]
			if consumeStack { // c6
				char.Tags[quillKey]--
			}

			if c.Core.Flags.LogDebug {
				c.Core.Log.NewEvent("Shenhe Quill proc dmg add", glog.LogPreDamageMod, atk.Info.ActorIndex).
					Write("before", atk.Info.FlatDmg).
					Write("addition", amt).
					Write("effect_ends_at", char.StatusExpiry(quillKey)).
					Write("quill_left", char.Tags[quillKey])
			}

			atk.Info.FlatDmg += amt
			if atk.Rule != nil {
				atk.Rule.NativeFlat("shenhe.quill", c.Index(), amt, before, char.Tags[quillKey])
			}
			if c.Base.Cons >= 4 {
				atk.Callbacks = append(atk.Callbacks, c.c4CB)
			}
		}
	}, "shenhe-quill-hook")
}
