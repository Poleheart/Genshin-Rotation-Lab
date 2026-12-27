package ineffa

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	c1Key = "ineffa-c1"

	c4Key    = "ineffa-c4"
	c4IcdKey = "ineffa-c4-icd"

	c6Key    = "ineffa-c6"
	c6IcdKey = "ineffa-c6-icd"
)

func (c *char) c1Init() {
	if c.Base.Cons < 1 {
		return
	}

	// TODO: Is this buff hitlag affected on Ineffa only? Or is it hitlag affected per character?
	for _, char := range c.Core.Player.Chars() {
		char.AddReactBonusMod(character.ReactBonusMod{
			Base: modifier.NewBase(c1Key+"-buff", -1),
			Amount: func(ai info.AttackInfo) float64 {
				if !c.StatusIsActive(c1Key) {
					return 0
				}

				switch ai.AttackTag {
				case attacks.AttackTagReactionLunarCharge:
				case attacks.AttackTagDirectLunarCharged:
				default:
					return 0
				}

				bonus := min(c.TotalAtk()/100*0.025, 0.50)
				return bonus
			},
		})
	}
}

func (c *char) c1OnShield() {
	if c.Base.Cons < 1 {
		return
	}

	c.AddStatus(c1Key, 20*60, true)
}

func (c *char) c2OnBurst() {
	if c.Base.Cons < 2 {
		return
	}

	c.QueueCharTask(c.addShield, 37)
}

// Attach before damage settles. The original Burst itself may defeat
// the marked enemy, and ordinary subsequent hits never detonate the mark.
func (c *char) c2Init() {
	if c.Base.Cons < 2 {
		return
	}
	c.edictFrame = -1
	detonate := func(t info.Target) {
		if c.edict == nil || c.edict != t {
			return
		}
		c.edict = nil
		ai := info.AttackInfo{
			ActorIndex: c.Index(), Abil: "Punishment Edict (C2)",
			AttackTag: attacks.AttackTagDirectLunarCharged,
			ICDTag:    attacks.ICDTagNone, ICDGroup: attacks.ICDGroupDefault,
			StrikeType: attacks.StrikeTypeDefault, Element: attributes.Electro,
			Mult: 3, IgnoreDefPercent: 1,
		}
		c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(t.Pos(), nil, 6), 0, 0)
	}
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		e, ok := args[0].(*enemy.Enemy)
		atk := args[1].(*info.AttackEvent)
		if !ok || atk.Info.ActorIndex != c.Index() || atk.Info.Abil != burstName || c.edictFrame == c.Core.F {
			return
		}
		c.edictFrame = c.Core.F
		c.edict = e
		c.QueueCharTask(func() { detonate(e) }, 60)
	}, "ineffa-c2-mark")
	c.Core.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		if target, ok := args[0].(*enemy.Enemy); ok {
			detonate(target)
		}
	}, "ineffa-c2-defeat")
}

func (c *char) c4Init() {
	if c.Base.Cons < 4 {
		return
	}

	c.Core.Events.Subscribe(event.OnLunarCharged, func(args ...any) {
		if _, ok := args[0].(*enemy.Enemy); !ok {
			return
		}
		if c.StatusDuration(c4IcdKey) > 0 {
			return
		}
		c.AddStatus(c4IcdKey, 4*60, true)
		c.energyProcs++
		c.AddEnergy(c4Key, 5)
	}, c4Key)
}

func (c *char) c6Init() {
	if c.Base.Cons < 6 {
		return
	}

	ai := info.AttackInfo{
		ActorIndex:       c.Index(),
		Abil:             "A Dawning Morn for You (C6)",
		AttackTag:        attacks.AttackTagDirectLunarCharged,
		ICDTag:           attacks.ICDTagNone,
		ICDGroup:         attacks.ICDGroupDefault,
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Electro,
		Mult:             1.35,
		IgnoreDefPercent: 1,
	}

	c.Core.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
		atk := args[1].(*info.AttackEvent)
		if atk.Info.AttackTag != attacks.AttackTagReactionLunarCharge {
			return
		}
		if !c.StatusIsActive(c1Key) {
			return
		}
		if c.StatusDuration(c6IcdKey) > 0 {
			return
		}

		c.cloudProcs++
		c.AddStatus(c6IcdKey, 3.5*60, true)
		// TODO: damage and snapshot delay?
		c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 3), 10, 10)
	}, c6Key)
}
