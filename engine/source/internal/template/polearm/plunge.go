package polearm

import (
	"errors"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

// Keep the existing estimated blueprint trajectory and damage requests.
// Only the dash input window has been measured, at 60 frames per second.
const landing = 45

var (
	collision = [...]float64{0.639324, 0.691362, 0.7434, 0.81774, 0.869778, 0.92925, 1.011024, 1.092798, 1.174572, 1.26378, 1.352988, 1.442196, 1.531404, 1.620612, 1.70982}
	impact    = [...]float64{1.278377, 1.382431, 1.486485, 1.635134, 1.739187, 1.858106, 2.02162, 2.185133, 2.348646, 2.527025, 2.705403, 2.883781, 3.062159, 3.240537, 3.418915}
)

func standard(a action.Action) int {
	switch a {
	case action.ActionAttack, action.ActionSkill:
		return 59
	case action.ActionBurst:
		return 58
	case action.ActionDash:
		return 75
	case action.ActionWalk:
		return 74
	case action.ActionSwap:
		return 62
	default:
		return 77
	}
}

// LowPlunge uses the existing estimated trajectory and talent table only
// for standard plunges. Mounted Kachina keeps her separate dash timing.
func LowPlunge(sim *core.Core, c *character.CharWrapper, p map[string]int, flat float64, ordinary bool) (action.Info, error) {
	defer sim.Player.SetAirborne(player.Grounded)
	if sim.Player.Airborne() != player.AirborneXianyun {
		return action.Info{}, errors.New("low_plunge can only be used while airborne")
	}
	rank := c.TalentLvlAttack()
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagPlunge,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		Element:    attributes.Physical,
		FlatDmg:    flat,
	}
	actor := sim.Combat.Player()
	center := info.Point{Y: 1}
	if p["collision"] > 0 {
		ai.Abil = "Plunge Collision"
		ai.StrikeType = attacks.StrikeTypeSlash
		ai.Mult = collision[rank]
		sim.QueueAttack(ai, combat.NewCircleHitOnTarget(actor, center, 1), landing-6, landing-6)
	}
	ai.Abil = "Low Plunge"
	ai.StrikeType = attacks.StrikeTypeBlunt
	ai.PoiseDMG = 100
	ai.Durability = 25
	ai.Mult = impact[rank]
	sim.QueueAttack(ai, combat.NewCircleHitOnTarget(actor, center, 3), landing, landing)
	m := action.Info{
		Frames:          standard,
		AnimationLength: standard(action.InvalidAction),
		CanQueueAfter:   standard(action.ActionBurst),
		State:           action.PlungeAttackState,
	}
	if ordinary {
		m = ApplyDash(m, c.CharBody, landing)
	}
	return m, nil
}
