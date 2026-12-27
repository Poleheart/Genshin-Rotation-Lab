package jean

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// C1:
// Increases the pulling speed of Gale Blade after holding for more than 1s, and increases the DMG dealt by 40%.
func (c *char) c1(snap *info.Snapshot) {
	// add 40% dmg
	snap.Stats[attributes.DmgP] += .4
	c.Core.Log.NewEvent("jean c1 adding 40% dmg", glog.LogCharacterEvent, c.Index()).
		Write("final dmg%", snap.Stats[attributes.DmgP])
}

// C2:
// When Jean picks up an Elemental Orb/Particle, all party members have their Movement SPD and ATK SPD increased by 15% for 15s.
func (c *char) c2() {
	c.c2buff = make([]float64, attributes.EndStatType)
	c.c2buff[attributes.AtkSpd] = 0.15
	c.c2buff[attributes.MoveSpeed] = 0.15
	c.Core.Events.Subscribe(event.OnParticleReceived, func(args ...any) {
		// only trigger if Jean catches the particle
		if c.Core.Player.Active() != c.Index() {
			return
		}
		// apply C2 to all characters
		for _, this := range c.Core.Player.Chars() {
			this.AddStatMod(character.StatMod{
				Base:         modifier.NewBaseWithHitlag("jean-c2", 900),
				AffectedStat: attributes.NoStat,
				Amount: func() []float64 {
					return c.c2buff
				},
			})
		}
	}, "jean-c2")
}

// C4:
// Within the Field created by Dandelion Breeze, all opponents have their Anemo RES decreased by 40%.
func (c *char) c4() {
	// gets called once right before burst start and then at the same time as heal ticks (every 1s)
	// add debuff to all targets for 1.2 s
	enemies := c.Core.Combat.EnemiesWithinArea(c.burstArea, nil)
	for _, e := range enemies {
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag("jean-c4", 72), // 1.2s
			Ele:   attributes.Anemo,
			Value: -0.4,
		})
	}
}

// C6:
// Incoming DMG is decreased by 35% within the Field created by Dandelion Breeze.
// Upon leaving the Dandelion Field, this effect lasts for 3 attacks or 10s.
func (c *char) c6() {
	type guard struct{ charges, until int }
	members := make([]guard, len(c.Core.Player.Chars()))
	inside, end := -1, -1
	reduction := make([]float64, attributes.EndStatType)
	reduction[attributes.DamageTaken] = -.35
	for i, u := range c.Core.Player.Chars() {
		u.AddStatMod(character.StatMod{
			Base: modifier.NewBase("jean-c6", -1), AffectedStat: attributes.DamageTaken,
			Amount: func() []float64 {
				if i == inside || (members[i].charges > 0 && c.Core.F < members[i].until) {
					return reduction
				}
				return nil
			},
		})
	}
	update := func(...any) {
		if end < 0 {
			return
		}
		next := -1
		if c.Core.F >= end {
			end = -1
		} else if c.Core.Combat.Player().IsWithinArea(c.burstArea) {
			next = c.Core.Player.Active()
		}
		if next == inside {
			return
		}
		if inside >= 0 {
			members[inside] = guard{3, c.Core.F + 600}
		}
		inside = next
	}
	c.startProtection = func() {
		end = c.Core.F + 600
		update()
		c.Core.Tasks.Add(func() { update() }, 600)
	}
	c.Core.Events.Subscribe(event.OnTick, update, "jean-c6")
	c.Core.Events.Subscribe(event.OnCharacterSwap, update, "jean-c6")
	c.Core.Events.Subscribe(event.OnPlayerStruck, func(args ...any) {
		i := args[0].(int)
		if i != inside && members[i].charges > 0 && c.Core.F < members[i].until {
			members[i].charges--
		}
	}, "jean-c6")
}
