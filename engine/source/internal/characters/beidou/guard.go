package beidou

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Tidecaller counts contacts, even those completely absorbed by a shield.
// Stormbreaker changes the incoming hit before shielding and follows swaps.
func (c *char) protect() {
	p := c.Core.Player
	active := func(i int) bool { return p.Active() == i && c.StatusDuration(burstKey) > 0 }
	c.Core.Events.Subscribe(event.OnPlayerHit, func(args ...any) {
		i := args[0].(int)
		if i == c.Index() && p.Active() == i && c.Core.F >= c.guardStart && c.Core.F < c.guardEnd {
			c.stage = min(2, c.stage+1)
			if c.Base.Ascension >= 1 && c.Core.F-c.guardStart < 20 {
				c.stage = 2
			}
		}
		if len(args) < 3 || !active(i) {
			return
		}
		hit, ok := args[2].(*info.IncomingHit)
		if !ok || hit == nil {
			return
		}
		switch args[1].(*info.AttackEvent).Info.AttackTag {
		case attacks.AttackTagBloom, attacks.AttackTagBountifulCore, attacks.AttackTagBurgeon, attacks.AttackTagHyperbloom:
			return
		}
		hit.Change -= burstGuard[c.TalentLvlBurst()]
	}, "beidou-guard")
	for i := range p.Chars() {
		p.AddPoiseMod(i, "beidou-stormbreaker", func() float64 {
			if active(i) {
				return .5
			}
			return 0
		})
	}
}
