// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// An empty name means the party's real, moving avatar. Never redirect
// Player() itself: contact, damage, shield and swap must use the real body.
type behaviorFocus struct {
	name string
	key  int
	pos  info.Point
}

func (v behaviorFocus) same(o behaviorFocus) bool { return v.name == o.name && v.key == o.key }
func (v behaviorFocus) point(player info.Point) info.Point {
	if v.name != "" {
		return v.pos
	}
	return player
}

const catHat = "怪笑猫猫帽"

// The first entry into range acquires a lure, proximity is not required to
// retain it. Equal distances are ordered by built-in type and instance, never
// registration order in a map. Only live, recognised skills are candidates.
func (b *behaviorState) selectFocus(e *Enemy, acquire bool) {
	r := b.profile.TauntRange
	if r <= 0 || b.party.settings.Mode != "auto" {
		return
	}
	c := e.Core
	h := c.Combat
	var next behaviorFocus
	held := false
	var best float64
	add := func(v behaviorFocus) {
		if held || !acquire && !b.focus.same(v) {
			return
		}
		// A lure cannot keep the actor stuck in "return home" while the
		// player is still in plain sight. A locked cast keeps its own focus.
		if !b.profile.inPursuitRange(e.Pos().Distance(v.pos), b.home.Distance(v.pos)) {
			return
		}
		if b.focus.same(v) {
			held = true
			next = v
			return
		}
		if v.name == catHat && c.F < b.hatReady {
			return
		}
		d := e.Pos().Sub(v.pos).MagnitudeSquared()
		limit := r
		if v.name == "识蕴领域" {
			limit = min(6., r)
		}
		if d > limit*limit+1e-9 {
			return
		}
		if next.name == "" || d < best || d == best && (v.name < next.name || v.name == next.name && v.key < next.key) {
			next = v
			best = d
		}
	}
	h.Lures.Visit(c.F, func(v combat.Lure) { add(behaviorFocus{v.Name, v.Key, v.Pos}) })
	for _, g := range h.Gadgets() {
		if held {
			break
		}
		if g == nil || !g.IsAlive() {
			continue
		}
		var name string
		switch g.GadgetTyp() {
		case info.GadgetTypBaronBunny:
			name = "兔兔伯爵"
		case info.GadgetTypGrinMalkinHat:
			name = catHat
		case info.GadgetTypBogglecatBox:
			name = "惊奇猫猫盒"
		default:
			continue
		}
		add(behaviorFocus{name, int(g.Key()), g.Pos()})
	}
	if !held && c.Constructs != nil {
		c.Constructs.Visit(func(v construct.Construct) {
			if v.Type() == construct.GeoConstructIttoSkill && c.F < v.Expiry() {
				add(behaviorFocus{"阿丑", v.Key(), v.Pos()})
			}
		})
	}
	if !held && next.name == catHat {
		b.hatReady = c.F + 300
	}
	b.focus = next
}
