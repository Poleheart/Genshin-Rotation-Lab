package kachina

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	playercharacter "github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const a1Key = "kachina-a1-geo-buff"

func (c *char) initA1() {
	if c.Base.Ascension < 1 {
		return
	}
	bonus := make([]float64, attributes.EndStatType)
	bonus[attributes.GeoP] = .2
	c.Core.Events.Subscribe(event.OnNightsoulBurst, func(_ ...any) {
		c.AddStatMod(playercharacter.StatMod{Base: modifier.NewBaseWithHitlag(a1Key, 12*60), AffectedStat: attributes.GeoP, Amount: func() []float64 { return bonus }})
	}, a1Key+"-event")
}
