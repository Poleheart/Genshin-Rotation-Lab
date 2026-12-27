package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A short-lived, non-consuming aura on an attackable summon. Spell absorption
// reads the same window as swirl. A timer for an earlier application cannot
// erase a renewed window, even if the two expire in the same frame.
type bodyAura struct {
	reactor    info.Reactable
	key        info.ReactionModKey
	gauge      info.Durability
	generation int
	retain     bool
}

var bodyKeys = [...]info.ReactionModKey{info.ReactionModKeyCryo, info.ReactionModKeyPyro, info.ReactionModKeyHydro, info.ReactionModKeyElectro, info.ReactionModKeyDendro}

func (b *elementalBody) AuraContains(elements ...attributes.Element) bool {
	s := b.aura
	if s == nil || (!s.retain && s.gauge < info.ZeroDur) || !b.host.alive() || b.host.finishing() || !b.IsAlive() {
		return false
	}
	if s.retain || b.hasDendroBody() {
		return s.reactor.AuraContains(elements...)
	}
	for _, el := range elements {
		if s.key.Element() == el {
			return true
		}
	}
	return false
}

func (b *elementalBody) infuse(o *abilityOverride, a CharAction, v *sampledInputs) bool {
	el := v.integer("element", 0, 0, len(bodyKeys)-1)
	duration := v.integer("duration", 0, 0, 36000)
	units := v.get("units", 0, 0, 4, false)
	retain := v.flag("retainElement", false)
	if v.bad {
		return false
	}
	s := b.aura
	if s == nil || s.retain || retain || s.key == info.ReactionModKeyDendro || bodyKeys[el] == info.ReactionModKeyDendro {
		s = &bodyAura{reactor: hacks.NewReactable(b, o.c)}
		b.aura = s
	}
	s.key = bodyKeys[el]
	s.retain = retain && duration > 0
	s.gauge = info.Durability(units * 25)
	if s.retain || s.key == info.ReactionModKeyDendro {
		s.reactor.SetAuraDurability(s.key, s.gauge, 0)
	}
	s.generation++
	version := s.generation
	if duration == 0 {
		s.gauge = 0
	} else if s.retain || s.gauge > 0 {
		// A hit queued earlier for the expiration frame resolves first.
		o.c.Tasks.Add(func() {
			if s.generation == version {
				s.retain = false
				s.gauge = 0
			}
		}, duration)
	}
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "bodyAura", s.key.Element().String())
		line.Node, line.Slot, line.Port = a.Node, a.Key, "units"
		line.Value, line.Unit = number(units), "units"
		line.Note = fmt.Sprintf("受击体元素附着 %d 帧，实例 %d", duration, b.host.instance)
		t.Put(line)
	}
	return true
}

// Let the normal reaction resolver compute the source, gauge spread, cooldown,
// AoE and timing. Damage against the original enemies has a separate gauge.
func (b *elementalBody) swirl(atk *info.AttackEvent) {
	s := b.aura
	if s == nil || atk.Info.Element != attributes.Anemo || atk.Info.GadgetGauge <= 0 || !b.AuraContains(s.key.Element()) {
		return
	}
	eventCopy := *atk
	eventCopy.Info.Durability = atk.Info.GadgetGauge
	key := s.key
	s.reactor.SetAuraDurability(key, s.gauge, 0)
	s.reactor.React(&eventCopy)
	s.reactor.SetAuraDurability(key, 0, 0)
}

// A reactive Dendro body can retain Cryo. Test its reactions in order, so
// Melt or Freeze may consume the incoming application before a conversion.
// The original attack and the gauges on other targets are independent.
func (b *elementalBody) hasDendroBody() bool {
	s := b.aura
	return s != nil && s.key == info.ReactionModKeyDendro && s.gauge >= info.ZeroDur
}
func (b *elementalBody) Tick() {
	if b.retainsElement() || b.hasDendroBody() {
		b.aura.reactor.Tick()
	}
	b.Gadget.Tick()
}
func (b *elementalBody) dendroContact(atk *info.AttackEvent, factor float64) string {
	s := b.aura
	r := s.reactor
	a := *atk
	a.Info.Durability *= info.Durability(factor)
	switch a.Info.Element {
	case attributes.Electro:
		r.TryAggravate(&a)
		r.TryFrozenSuperconduct(&a)
		r.TrySuperconduct(&a)
		if r.TryQuicken(&a) {
			return "touchQuicken"
		}
	case attributes.Pyro:
		r.TryMelt(&a)
		if r.TryBurning(&a) {
			return "touchBurning"
		}
	case attributes.Hydro:
		r.TryFreeze(&a)
		if r.TryBloom(&a) {
			return "touchBloom"
		}
	case attributes.Cryo:
		if !a.Reacted && a.Info.Durability >= info.ZeroDur {
			b.host.graph.c.Tasks.Add(func() {
				if b.aura == s && b.hasDendroBody() && b.host.alive() {
					r.AttachOrRefill(&a)
				}
			}, 0)
		}
	case attributes.Anemo:
		r.TrySwirlHydro(&a)
		r.TrySwirlCryo(&a)
		r.TrySwirlFrozen(&a)
	case attributes.Geo:
		r.TryCrystallizeCryo(&a)
		r.TryCrystallizeFrozen(&a)
	case attributes.Dendro:
		r.TrySpread(&a)
		if r.TryBloom(&a) {
			return "touchBloom"
		}
	}
	return ""
}

func (b *elementalBody) retainsElement() bool {
	return b.aura != nil && b.aura.retain
}

// Preserve the target's own ICD and decay. Applying the unreacted remainder
// is a same-frame task, and must not refill a replaced or expired body.
func (b *elementalBody) retainContact(atk *info.AttackEvent, factor float64) {
	s := b.aura
	a := *atk
	a.Info.Durability *= info.Durability(factor)
	s.reactor.React(&a)
	if a.Info.Element != s.key.Element() || a.Reacted || a.Info.Durability < info.ZeroDur {
		return
	}
	b.host.graph.c.Tasks.Add(func() {
		if b.aura == s && s.retain && b.host.alive() && !b.host.finishing() && b.IsAlive() {
			s.reactor.AttachOrRefill(&a)
		}
	}, 0)
}
