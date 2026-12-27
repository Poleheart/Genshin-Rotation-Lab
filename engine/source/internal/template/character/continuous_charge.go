package character

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// ClaymoreStamina checks the first payment before entering the channel. The
// ability charges each swing separately, so it must not also pay at startup.
func (c *Character) ClaymoreStamina(k action.Action, p map[string]int, base float64) action.StaminaSpec {
	if k == action.ActionCharge {
		return action.StaminaSpec{Requirement: base, Timing: action.StaminaConsumeByAbility}
	}
	amount := c.ActionStam(k, p)
	result := action.StaminaSpec{Requirement: amount, Consume: amount, Timing: action.StaminaConsumeOnExec}
	if k == action.ActionDash {
		result.Timing = action.StaminaConsumeByAbility
	}
	return result
}

// ClaymoreSwing keeps motion separate from talent scaling and contact data.
// Expanded is checked for each hit so that a burst can end mid-channel.
type ClaymoreSwing struct {
	Limit, Step               int
	Cost, Loop, Final         float64
	Radius, EndRadius         float64
	Contact                   bool
	Expanded                  func() bool
	WideRadius, WideEndRadius float64
}

// SustainedCharge uses the editable estimate of 30f per swing, followed by
// a finisher at +36f and recovery at +50f. Snapshot speed and affordable count
// once, but sample stamina modifiers and weapon infusion on individual ticks.
func (c *Character) SustainedCharge(p map[string]int, s ClaymoreSwing, callbacks ...info.AttackCBFunc) (action.Info, error) {
	step := s.Step
	cost := func() float64 { return s.Cost * max(0, 1+c.Core.Player.StamPercentMod(action.ActionCharge)) }
	n := max(1, min(s.Limit, p["hits"]))
	if v := cost(); v > 0 {
		n = min(n, int(math.Floor(c.Core.Player.Stam/max(v, .001))))
	}
	strike := func(finishing bool) {
		name, mult, radius := "Charge Attack", s.Loop, s.Radius
		wide := s.Expanded != nil && s.Expanded()
		if finishing {
			name, mult, radius = "Charge Attack (Finisher)", s.Final, s.EndRadius
			if wide {
				radius = s.WideEndRadius
			}
		} else if wide {
			radius = s.WideRadius
		}
		a := info.AttackInfo{
			ActorIndex: c.Index(), Abil: name, AttackTag: attacks.AttackTagExtra,
			ICDTag: attacks.ICDTagNormalAttack, ICDGroup: attacks.ICDGroupDefault,
			StrikeType: attacks.StrikeTypeBlunt, Element: attributes.Physical, Durability: 25, Mult: mult,
		}
		var offset info.Point
		if s.Contact {
			a.CanBeDefenseHalted = true
			a.IsDeployable = true
			a.HitlagFactor = .01
			a.HitlagHaltFrames = 9
			if !finishing {
				offset.Y = .3
				a.HitlagHaltFrames = 1.8
			}
		}
		area := combat.NewCircleHitOnTarget(c.Core.Combat.Player(), offset, radius)
		c.Core.QueueAttack(a, area, 0, 0, callbacks...)
	}
	for i := 1; i <= n; i++ {
		c.Core.Tasks.Add(func() {
			if v := cost(); v > 0 && v <= c.Core.Player.Stam {
				c.Core.Player.UseStam(v, action.ActionCharge)
			}
		}, max(1, i*step-12))
		c.Core.Tasks.Add(func() { strike(false) }, i*step)
	}
	c.Core.Tasks.Add(func() { strike(true) }, n*step+36)
	end := n*step + 50
	return action.Info{Frames: func(action.Action) int { return end }, AnimationLength: end, CanQueueAfter: end, State: action.ChargeAttackState}, nil
}
