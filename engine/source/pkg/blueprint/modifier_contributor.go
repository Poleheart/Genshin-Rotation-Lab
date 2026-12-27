package blueprint

import (
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Lunar and stellar contributions are sampled separately, before the team
// result is aggregated. A contributor's snapshot is not a second impact.
func (b *signalBus) listenContribution(v *liveModifier) {
	if !b.hooks["contribution-mods"] {
		b.hooks["contribution-mods"] = true
		b.c.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
			t, ok := args[0].(info.Target)
			a, valid := args[1].(*info.AttackEvent)
			if !ok || !valid || a == nil {
				return
			}
			for _, m := range b.contributors {
				if m.group.host.owner.Index() != a.Info.ActorIndex {
					continue
				}
				if value, applies := m.nativeSample(a, t); applies {
					a.Snapshot.Stats[statFor(m.slot.Source.Stat)] += value
				}
			}
		}, "blueprint.reaction-contributors")
	}
	if !slices.Contains(b.contributors, v) {
		b.contributors = append(b.contributors, v)
	}
}
