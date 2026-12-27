package beidou

import (
	"math"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Stamina is paid per swing. The player applies active cost modifiers once.
func (c *char) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	if k == action.ActionCharge {
		return action.StaminaSpec{Requirement: 20, Timing: action.StaminaConsumeByAbility}
	}
	cost := c.Character.ActionStam(k, p)
	result := action.StaminaSpec{Requirement: cost, Consume: cost, Timing: action.StaminaConsumeOnExec}
	if k == action.ActionDash {
		result.Timing = action.StaminaConsumeByAbility
	}
	return result
}

func (c *char) spinCost() float64 {
	return 20 * max(0, 1+c.Core.Player.StamPercentMod(action.ActionCharge))
}

// The startup, 30-frame loop, finishing gap and recovery are estimates.
// Only the Charged Attack speed bonus is sampled. Normal-only haste does
// not shorten the channel. All ticks use the same startup snapshot for time.
func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	n := max(1, min(10, p["hits"]))
	if cost := c.spinCost(); cost > 0 {
		n = min(n, int(math.Floor(c.Core.Player.Stam/max(cost, .001))))
	}
	first, step := 30, 30
	if c.StatModIsActive("beidou-a4-atkspd") {
		first = 15
		if delay, ok := p["windup"]; ok {
			first = max(1, min(30, delay))
		}
		step = frames.AtkSpdAdjust(30, .15)
	}
	for i := 0; i < n; i++ {
		c.Core.Tasks.Add(func() {
			if cost := c.spinCost(); cost > 0 && cost <= c.Core.Player.Stam {
				c.Core.Player.UseStam(cost, action.ActionCharge)
			}
		}, max(1, first-12)+i*step)
		c.Core.Tasks.Add(func() { c.spinHit(false) }, first+i*step)
	}
	last := first + (n-1)*step
	c.Core.Tasks.Add(func() { c.spinHit(true) }, last+36)
	return action.Info{Frames: func(action.Action) int { return last + 50 }, AnimationLength: last + 50, CanQueueAfter: last + 50, State: action.ChargeAttackState}, nil
}

func (c *char) spinHit(end bool) {
	a := info.AttackInfo{
		ActorIndex: c.Index(), Abil: "Charge Attack",
		AttackTag: attacks.AttackTagExtra,
		ICDTag:    attacks.ICDTagNormalAttack, ICDGroup: attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeBlunt,
		Element:    attributes.Physical, Durability: 25,
		HitlagFactor: .01, HitlagHaltFrames: 1.8, CanBeDefenseHalted: true, IsDeployable: true,
		Mult: charge[c.TalentLvlAttack()],
	}
	y, r := .3, 3.
	if end {
		a.Abil = "Charge Attack (Finisher)"
		a.HitlagHaltFrames = 9
		a.Mult = chargeFinal[c.TalentLvlAttack()]
		y, r = 0, 3.5
	}
	area := combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: y}, r)
	c.Core.QueueAttack(a, area, 0, 0, c.makeC4Callback())
}
