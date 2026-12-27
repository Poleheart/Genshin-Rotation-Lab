package ningguang

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// A1 is implemented in ningguang.go:
// When Ningguang is in possession of Star Jades, her Charged Attack does not consume Stamina.

// A character that passes through the Jade Screen will gain a 12% Geo DMG Bonus for 10s.
//
// - activate if screen is on-field and character uses dash
func (c *char) a4() {
	if c.Base.Ascension < 4 {
		return
	}
	m := make([]float64, attributes.EndStatType)
	m[attributes.GeoP] = 0.12
	// TODO: this used to be on PostDash; need to check if working correctly still
	c.Core.Events.Subscribe(event.OnDash, func(_ ...any) {
		// check for jade screen
		if c.Core.Constructs.CountByType(construct.GeoConstructNingSkill) <= 0 {
			return
		}
		active := c.Core.Player.ActiveChar()
		active.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag("ning-screen", 600),
			AffectedStat: attributes.GeoP,
			Amount: func() []float64 {
				return m
			},
		})
	}, "ningguang-a4")
}

// Use the screen's existing five-metre skill radius as a configurable
// approximation until an independent C4 range is available.
func (c *char) c4() {
	if c.Base.Cons < 4 {
		return
	}
	for i, member := range c.Core.Player.Chars() {
		for stat := attributes.PyroRes; stat <= attributes.AnemoRes; stat++ {
			bonus := make([]float64, attributes.EndStatType)
			bonus[stat] = .10
			member.AddStatMod(character.StatMod{
				Base:         modifier.NewBase("ning-c4-"+stat.String(), -1),
				AffectedStat: stat,
				Amount: func() []float64 {
					if c.Core.Player.Active() != i {
						return nil
					}
					screens, _ := c.Core.Constructs.ConstructsByType(construct.GeoConstructNingSkill)
					for _, unit := range screens {
						if own, ok := unit.(*screen); ok && own.char == c && unit.Pos().Distance(c.Core.Combat.Player().Pos()) <= 5 {
							return bonus
						}
					}
					return nil
				},
			})
		}
	}
}
