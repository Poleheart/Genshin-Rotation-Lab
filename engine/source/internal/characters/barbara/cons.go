package barbara

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func (c *char) c1(delay int) {
	c.Core.Tasks.Add(func() {
		c.AddEnergy("barbara-c1", 1)
		c.c1(0)
	}, delay+10*60)
}

func (c *char) c2() {
	for i, char := range c.Core.Player.Chars() {
		if i == c.Index() {
			continue
		}
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBase("barbara-c2", skillDuration),
			AffectedStat: attributes.NoStat,
			Amount: func() []float64 {
				return c.c2buff
			},
		})
	}
}

// Only a settled defeat consumes the cooldown. Non-lethal losses, rejected
// losses, and another effect reviving the target first do not spend it.
func (c *char) c6() {
	c.Core.Events.Subscribe(event.OnActorFallen, func(args ...any) {
		who := args[0].(int)
		if who == c.Index() || who != c.Core.Player.Active() || (c.c6icd != 0 && c.Core.F < c.c6icd) {
			return
		}
		old := c.c6icd
		c.c6icd = c.Core.F + 60*60*15
		if !c.Core.Player.Revive(c.Index(), who, c.Core.Player.ByIndex(who).MaxHP()) {
			c.c6icd = old
		}
	}, "barbara-c6")
}
