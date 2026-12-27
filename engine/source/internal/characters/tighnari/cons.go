package tighnari

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// Tighnari's Charged Attack CRIT Rate is increased by 15%.
func (c *char) c1() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.CR] = 0.15
	c.AddAttackMod(character.AttackMod{
		Base: modifier.NewBase("tighnari-c1", -1),
		Amount: func(atk *info.AttackEvent, t info.Target) []float64 {
			if atk.Info.AttackTag != attacks.AttackTagExtra {
				return nil
			}
			return m
		},
	})
}

// When there are opponents within the Vijnana-Khanda Field created by Vijnana-Phala Mine, Tighnari gains 20% Dendro DMG Bonus.
// The effect will last up to 6s if the field's duration ends or if it no longer has opponents within it.
const afterField = "tighnari-field-linger"

func (c *char) mineField(pos info.Point) {
	c.fieldSerial++
	start, serial := c.Core.F, c.fieldSerial
	var scan func()
	scan = func() {
		if serial != c.fieldSerial {
			return
		}
		count := 0
		if c.Core.F < start+8*60 {
			for _, e := range c.Core.Combat.Enemies() {
				if info.Undefeated(e) && e.Pos().Sub(pos).MagnitudeSquared() <= 36+1e-9 {
					count++
				}
			}
			c.Core.Tasks.Add(scan, 1)
		}
		if c.Base.Cons >= 2 && c.fieldMembers > 0 && count == 0 {
			c.AddStatus(afterField, 6*60, false)
		}
		c.fieldMembers = count
	}
	scan()
}

func (c *char) c2() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.DendroP] = .2
	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBase("tighnari-c2", -1),
		AffectedStat: attributes.DendroP,
		Amount: func() []float64 {
			if c.fieldMembers > 0 || c.StatusIsActive(afterField) {
				return m
			}
			return nil
		},
	})
}

func (c *char) c4() {
	c.Core.Events.Subscribe(event.OnBurst, func(args ...any) {
		if c.Core.Player.Active() != c.Index() {
			return
		}

		m := make([]float64, attributes.EndStatType)
		m[attributes.EM] = 60
		for _, char := range c.Core.Player.Chars() {
			char.AddStatMod(character.StatMod{
				Base:         modifier.NewBaseWithHitlag("tighnari-c4", 8*60),
				AffectedStat: attributes.EM,
				Amount: func() []float64 {
					return m
				},
			})
		}
	}, "tighnari-c4")

	f := func(args ...any) {
		if _, ok := args[0].(*enemy.Enemy); !ok {
			return
		}

		atk := args[1].(*info.AttackEvent)
		if atk.Info.ActorIndex != c.Index() {
			return
		}
		if atk.Info.AttackTag != attacks.AttackTagElementalBurst {
			return
		}

		m := make([]float64, attributes.EndStatType)
		m[attributes.EM] = 120
		for _, char := range c.Core.Player.Chars() {
			char.AddStatMod(character.StatMod{
				Base:         modifier.NewBaseWithHitlag("tighnari-c4", 8*60),
				AffectedStat: attributes.EM,
				Amount: func() []float64 {
					return m
				},
			})
		}
	}
	c.Core.Events.Subscribe(event.OnBurning, f, "tighnari-c4-burning")
	c.Core.Events.Subscribe(event.OnBloom, f, "tighnari-c4-bloom")
	c.Core.Events.Subscribe(event.OnLunarBloom, f, "tighnari-c4-lunarbloom")
	c.Core.Events.Subscribe(event.OnQuicken, f, "tighnari-c4-quicken")
	c.Core.Events.Subscribe(event.OnSpread, f, "tighnari-c4-spread")
}
