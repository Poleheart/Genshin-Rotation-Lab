package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

// The graph supplied damage after defensive scaling. Keep shield absorption,
// actual HP loss, and the recipient separate even for off-field damage.
func (o *abilityOverride) fixedPlayerHit(target *character.CharWrapper, name string, amount float64) {
	ai := info.AttackInfo{ActorIndex: o.owner.Index(), Abil: name, Element: attributes.Physical, FlatDmg: amount}
	hit := &info.AttackEvent{Info: ai, Snapshot: o.owner.Snapshot(&ai), SourceFrame: o.c.F}
	o.c.FixedPlayerHit(target.Index(), hit, amount)
}
