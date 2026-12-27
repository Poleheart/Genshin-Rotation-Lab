// Shared team conversion and base reaction bonus. This applies once per
// provider and contributor. Direct hits and transformative contributions
// are dispatched on different events.
package starblessing

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

func Install(c *tmpl.Character, withSwirl bool) {
	c.Core.Flags.Custom[reactable.StellarConductEnableKey] = 1
	if withSwirl {
		c.Core.Flags.Custom[reactable.StellarSwirlEnableKey] = 1
	}
	key := c.Base.Key.String() + "-stellar-base"
	add := func(h *info.AttackEvent) { h.Info.BaseDmgBonus += min(.14, c.TotalAtk()*.00007) }
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		hit := args[1].(*info.AttackEvent)
		if hit.Info.AttackTag == attacks.AttackTagDirectStellarConduct || withSwirl && hit.Info.AttackTag == attacks.AttackTagDirectStellarSwirl {
			add(hit)
		}
	}, key)
	if withSwirl {
		c.Core.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
			hit := args[1].(*info.AttackEvent)
			if hit.Info.AttackTag.IsStellarReact() {
				add(hit)
			}
		}, key)
	}
}
