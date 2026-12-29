// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Only the moving body counts, never a melee hitbox extending sideways
// from it. Check the complete segment, even for a one-frame rush.
type rushPath struct {
	from, to info.Point
	radius   float64
}

func (p *rushPath) touches(e *Enemy) bool {
	v, d := p.to.Sub(p.from), e.Pos().Sub(p.from)
	n := v.Dot(v)
	if n < 1e-12 || v.Dot(d) <= 0 {
		return false
	}
	if s, ok := e.Shape().(*info.Circle); ok {
		q := p.from.Add(v.Scale(min(1, v.Dot(d)/n)))
		return e.Pos().Distance(q) <= p.radius+s.Radius()+1e-10
	}
	ok, _ := e.AttackWillLand(info.AttackPattern{Shape: info.NewRectangle(p.from, p.radius*2, p.from.Distance(p.to), v.Normalize())})
	return ok
}

// A graph explicitly grants collision credit with a ram link. Check every
// saved identity, including those of non-colliding members. A dead or reused
// slot must not satisfy the relation. Iterate definitions in declaration order.
func (u *sceneBody) ramLink(path *rushPath) (*sceneLink, *Enemy) {
	b := u.scene
	for _, spec := range b.d.Scene.Links {
		if spec.Action != "ram" || !slices.Contains(spec.Members, u.unit.ID) {
			continue
		}
		l := b.links[spec.ID]
		if !l.open || len(l.keys) != len(spec.Members) {
			continue
		}
		valid := true
		var hit *Enemy
		for i, id := range spec.Members {
			t := b.units[b.slots[id]]
			if !t.e.IsAlive() || int(t.e.Key()) != l.keys[i] {
				valid = false
				break
			}
			if t != u && hit == nil && path != nil && path.touches(t.e) {
				hit = t.e
			}
		}
		if valid && (path == nil || hit != nil) {
			return l, hit
		}
	}
	return nil, nil
}

func (b *behaviorState) ram(e *Enemy, x *behaviorCast, previous info.Point) bool {
	path := &rushPath{from: previous, to: e.Pos(), radius: x.m.Width / 2}
	if body, ok := e.Shape().(*info.Circle); ok {
		path.radius = body.Radius()
	}
	if e.phase != nil && e.phase.body != nil {
		u := e.phase.body
		link, v := u.ramLink(path)
		if link == nil {
			return false
		}
		link.open = false
		link.uses++
		b.bump(e, x, v)
		u.note(x.m.Node, "实际碰撞 · "+link.Name, float64(link.uses))
		u.scene.fire("use", "", sceneFact{link: link.ID})
		return true
	}
	if e.lab == nil || e.lab.Rule != "duo" || !e.lab.active {
		return false
	}
	for _, t := range e.Core.Combat.Enemies() {
		v, ok := t.(*Enemy)
		if !ok || v == e || !v.IsAlive() || v.lab == nil || v.lab.dead || v.lab.Rule != "duo" || !v.lab.active {
			continue
		}
		if !path.touches(v) {
			continue
		}
		b.bump(e, x, v)
		for _, target := range []*Enemy{e, v} {
			a := target.lab
			// Physical contact applies immediately, even if the player waits.
			// Do not credit this loss to the next attacker's damage.
			a.hp = max(0., a.hp-a.HP*a.Return)
			a.g = 0
			a.note(target, "实际碰撞 · "+a.Phase)
			a.end(target, true)
			if a.hp <= 0 && !a.dead {
				a.dead = true
				a.deathFrame = e.Core.F
				target.Core.Events.Emit(event.OnTargetDied, target, &info.AttackEvent{})
			}
		}
		return true
	}
	return false
}

func (b *behaviorState) bump(e *Enemy, x *behaviorCast, other *Enemy) {
	b.note(e, x, "成员碰撞", "突进接触", nil)
	for _, v := range []*Enemy{e, other} {
		if ai := v.behavior; ai != nil {
			ai.staggerEnd = e.Core.F + 30
			ai.staggerReason = "碰撞硬直"
			ai.cancel(v, "成员碰撞")
		}
	}
}
