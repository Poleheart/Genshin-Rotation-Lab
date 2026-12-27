package xiao

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// Implements Xiao C2:
// When in the party and not on the field, Xiao's Energy Recharge is increased by 25%
func (c *char) c2() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.ER] = 0.25
	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBase("xiao-c2", -1),
		AffectedStat: attributes.ER,
		Amount: func() []float64 {
			if c.Core.Player.Active() != c.Index() {
				return m
			}
			return nil
		},
	})
}

// Implements Xiao C4:
// When Xiao's HP falls below 50%, he gains a 100% DEF Bonus.
func (c *char) c4() {
	// Keep the sampled result between 0.3 second checks, including off field.
	m := make([]float64, attributes.EndStatType)
	var sample func()
	sample = func() {
		m[attributes.DEFP] = 0
		if c.CurrentHPRatio() < .5 {
			m[attributes.DEFP] = 1
		}
		c.Core.Tasks.Add(sample, 18)
	}
	c.Core.Events.Subscribe(event.OnInitialize, func(_ ...any) { sample() }, "xiao-c4-start")
	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBase("xiao-c4", -1),
		AffectedStat: attributes.DEFP,
		Amount: func() []float64 {
			return m
		},
	})
}

const c6BuffKey = "xiao-c6"

// Implements Xiao C6:
// While under the effect of Bane of All Evil, hitting at least 2 opponents with Xiao's Plunge Attack will immediately grant him 1 charge of Lemniscatic Wind Cycling, and for the next 1s, he may use Lemniscatic Wind Cycling while ignoring its CD.
// Adds an OnDamage event checker - if we record two or more instances of plunge damage, then activate C6
func (c *char) c6cb() info.AttackCBFunc {
	if c.Base.Cons < 6 {
		return nil
	}
	c.c6Count = 0
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if !c.StatusIsActive(burstBuffKey) {
			return
		}
		if c.StatusIsActive(c6BuffKey) {
			return
		}
		c.c6Count++
		if c.c6Count == 2 {
			c.ResetActionCooldown(action.ActionSkill)
			c.AddStatus(c6BuffKey, c.freeFrames, true)
			c.Core.Log.NewEvent("Xiao C6 activated", glog.LogCharacterEvent, c.Index()).
				Write("new E charges", c.Charges(action.ActionSkill)).
				Write("expiry", c.Core.F+c.freeFrames)

			c.c6Count = 0
		}
	}
}
