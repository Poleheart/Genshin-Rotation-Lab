package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

// A summon can expose a collision body to elemental attacks. Its lifetime and
// position belong to the summon. Only the target's attachment ICD is local.
type elementalBody struct {
	*gadget.Gadget
	aura                   *bodyAura
	host                   *livingObject
	reaction               string
	element, source, units float64
}

func (x *livingObject) publishElementalBody() {
	if x.pet == nil || x.pet.radius <= 0 {
		return
	}
	c := x.graph.c
	kind := info.GadgetTypUnknown
	if x.pet.abilityTarget {
		kind = info.GadgetTypAbilityTarget
	}
	b := &elementalBody{Gadget: gadget.New(c, x.pos, x.pet.radius, kind), host: x}
	b.Duration = -1
	b.OnKill = func() { x.close("dismissed") }
	x.pet.body = b
	c.Combat.AddGadget(b)
}

func (b *elementalBody) HandleAttack(atk *info.AttackEvent) float64 {
	x := b.host
	if atk == nil || !x.alive() || x.finishing() || !b.IsAlive() {
		return 0
	}
	c := x.graph.c
	c.Events.Emit(event.OnGadgetHit, b, atk)
	a := atk.Info
	if !x.alive() || c.GraphErr != nil || a.ActorIndex < 0 || a.ActorIndex >= info.MaxChars {
		return 0
	}
	if b.retainsElement() {
		impact := *atk
		b.aura.reactor.PoiseDMGCheck(&impact)
		b.aura.reactor.ShatterCheck(&impact)
	}
	if a.Durability <= 0 {
		return 0
	}
	switch a.Element {
	case attributes.Cryo, attributes.Pyro, attributes.Hydro, attributes.Electro, attributes.Anemo, attributes.Geo, attributes.Dendro:
	default:
		return 0
	}
	factor := b.WillApplyEle(a.ICDTag, a.ICDGroup, a.ActorIndex)
	if factor <= 0 {
		return 0
	}
	reaction := b.reaction
	defer func() { b.reaction = reaction }()
	b.reaction = ""
	if b.retainsElement() {
		b.retainContact(atk, factor)
	} else if b.hasDendroBody() {
		b.reaction = b.dendroContact(atk, factor)
	} else {
		b.swirl(atk)
	}
	if !x.alive() || x.finishing() || c.GraphErr != nil {
		return 0
	}
	// Synchronous numeric values only. Nested attacks restore the parent
	// contact, and delayed tasks do not retain a pointer to the attack.
	el, src, units := b.element, b.source, b.units
	defer func() { b.element, b.source, b.units = el, src, units }()
	b.element = float64(a.Element)
	b.source = float64(a.ActorIndex + 1)
	b.units = float64(a.Durability) * factor / 25
	defer x.trace("contact", 0, 0)()
	x.run(x.pet.program.Contact)
	return 0
}

func (b *elementalBody) VortexImmune() bool { return b.host.pet.vortexImmune }
func (b *elementalBody) PullWeight() int    { return b.host.pet.pullWeight }

// Both explicit relocation and external pulls move the same anchor. Use the
// embedded gadget's setter here so the public setter never calls itself.
func (x *livingObject) moveTo(pos info.Point) {
	if link := x.construct; link != nil {
		link.pos = link.pos.Add(pos.Sub(x.pos))
	}
	x.pos = pos
	if x.pet != nil && x.pet.body != nil {
		x.pet.body.Gadget.SetPos(pos)
	}
}

func (b *elementalBody) SetPos(pos info.Point) { b.host.moveTo(pos) }
