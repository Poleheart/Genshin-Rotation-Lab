// RotationLab extension. AGPL-3.0-or-later.
package spatial

import (
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Many native abilities hold a local AttackPattern or Point in a task
// closure, outside the gadget registry. Only observe shapes that the ability
// actually uses. The optional predicate must be a side-effect-free liveness
// test. It can end a track early or let the original status extend its life.
type site struct {
	id, kind, name     string
	owner, first, last int
	shape              info.Shape
	pos                info.Point
	alive              func() bool
}

// Field uses inclusive delays, relative to the current engine frame.
func (t *Tape) Field(owner int, name string, pattern info.AttackPattern, first, last int) {
	if t == nil || first > last {
		return
	}
	t.register(owner, name, "field", info.Point{}, pattern.Shape, first, last, nil)
}

// WatchField is for recastable or extendible effects. Stop checking at the
// first inactive boundary after first. No independent expiry is scheduled.
func (t *Tape) WatchField(owner int, name string, pattern info.AttackPattern, first int, alive func() bool) {
	if t == nil || alive == nil {
		return
	}
	t.register(owner, name, "field", info.Point{}, pattern.Shape, first, 0, alive)
}

// Summon records the placement and optional search volume, independently
// of the hitbox of the attacks it will eventually perform.
func (t *Tape) Summon(owner int, name string, pos info.Point, search info.Shape, alive func() bool) {
	if t == nil || alive == nil {
		return
	}
	t.register(owner, name, "summon", pos, search, 0, 0, alive)
}

// TimedSummon records a stationary skill with a known inclusive window.
// It never schedules a task or spawns a targetable combat body.
func (t *Tape) TimedSummon(owner int, name string, pattern info.AttackPattern, first, last int) {
	if t == nil || pattern.Shape == nil || first > last {
		return
	}
	t.register(owner, name, "summon", pattern.Shape.Pos(), pattern.Shape, first, last, nil)
}

func (t *Tape) register(owner int, name, kind string, pos info.Point, shape info.Shape, first, last int, alive func() bool) {
	if t.Cut != nil || kind == "field" && shape == nil {
		return
	}
	t.serial++
	t.sites = append(t.sites, site{id: "s" + strconv.Itoa(t.serial), owner: owner, name: name, kind: kind, pos: pos, shape: shape, first: *t.f + first, last: *t.f + last, alive: alive})
}

func (t *Tape) observeSites() {
	next := t.sites[:0]
	for _, site := range t.sites {
		if *t.f >= site.first {
			if site.alive != nil && !site.alive() || site.alive == nil && *t.f > site.last {
				continue
			}
			p := Pose{X: site.pos.X, Y: site.pos.Y}
			if site.shape != nil {
				a := Geometry(site.shape)
				if a.Kind == "none" || a.Kind == "target" {
					continue
				}
				p.Area = &a
				if site.kind == "field" {
					p.X, p.Y = a.X, a.Y
				}
			}
			t.Add(site.id, site.kind, site.name, site.owner, p)
		}
		next = append(next, site)
	}
	clear(t.sites[len(next):])
	t.sites = next
}

// Orbit records the exact shape sampled by the collision check. The replay
// never computes a second trajectory or creates another combat object.
func (t *Tape) Orbit(owner int, name string) func(info.Shape) {
	if t == nil || t.Cut != nil {
		return nil
	}
	t.serial++
	id := "s" + strconv.Itoa(t.serial)
	return func(shape info.Shape) {
		if t.Cut != nil {
			return
		}
		a := Geometry(shape)
		t.Add(id, "orbit", name, owner, Pose{X: a.X, Y: a.Y, Area: &a})
	}
}
