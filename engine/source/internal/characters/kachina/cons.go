package kachina

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	playercharacter "github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	c1EnergyKey = "kachina-c1-energy"
	c4DefKey    = "kachina-c4-def"
	c6IcdKey    = "kachina-c6-icd"
)

func (c *char) initC1() {
	if c.Base.Cons < 1 {
		return
	}

	restore := func() {
		if c.StatusDuration(c1EnergyKey) > 0 {
			return
		}
		c.AddStatus(c1EnergyKey, 5*60, true)
		c.AddEnergy(c1EnergyKey, 3)
	}
	crystallizeHook := func(_ ...any) {
		restore()
	}
	c.Core.Events.Subscribe(event.OnShardPickup, crystallizeHook, "kachina-c1-shard-pickup")
	c.Core.Events.Subscribe(event.OnLunarCrystallize, crystallizeHook, "kachina-c1-lunar-crystallize")
}

// Changes to the active character, their position or the number of
// enemies are sampled at stat read time, not only once on burst.
func (c *char) initC4() {
	if c.Base.Cons < 4 {
		return
	}
	for _, u := range c.Core.Player.Chars() {
		target := u
		target.AddStatMod(playercharacter.StatMod{
			Base:         modifier.NewBase(c4DefKey, -1),
			AffectedStat: attributes.DEFP,
			Amount: func() []float64 {
				if target.Index() != c.Core.Player.Active() || !c.StatusIsActive(fieldKey) || c.Core.Combat.Player().Pos().Distance(c.fieldCenter) > 5.2 {
					return nil
				}
				area := combat.NewCircleHitOnTarget(c.fieldCenter, nil, 5.2)
				count := len(c.Core.Combat.EnemiesWithinArea(area, nil))
				if count == 0 {
					return nil
				}
				v := make([]float64, attributes.EndStatType)
				v[attributes.DEFP] = .04 * float64(min(4, count)+1)
				return v
			},
		})
	}
}
func (c *char) initC6() {
	if c.Base.Cons < 6 {
		return
	}
	c.Core.Events.Subscribe(event.OnShielded, func(args ...any) {
		if len(args) < 2 || args[1] != true {
			return
		}
		if sh, ok := args[0].(shield.Shield); ok {
			c.triggerC6(sh.ShieldTarget())
		}
	}, "kachina-c6-replace")
	c.Core.Events.Subscribe(event.OnShieldBreak, func(args ...any) {
		if sh, ok := args[0].(shield.Shield); ok {
			c.triggerC6(sh.ShieldTarget())
		}
	}, "kachina-c6-break")
}
func (c *char) triggerC6(target int) {
	if c.StatusDuration(c6IcdKey) > 0 {
		return
	}
	active := c.Core.Player.Active()
	if target != -1 && target != active {
		return
	}
	c.AddStatus(c6IcdKey, 5*60, true)
	ai := info.AttackInfo{
		ActorIndex:     c.Index(),
		Abil:           "This Time, I've Gotta Win",
		AttackTag:      attacks.AttackTagNone,
		ICDTag:         attacks.ICDTagNone,
		ICDGroup:       attacks.ICDGroupDefault,
		StrikeType:     attacks.StrikeTypeBlunt,
		PoiseDMG:       100,
		Element:        attributes.Geo,
		Durability:     25,
		Mult:           2.0,
		UseDef:         true,
		IgnoreInfusion: true,
	}
	c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 5), 0, 0)
}
