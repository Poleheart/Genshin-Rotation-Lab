package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

func (in *instance) recipient(h *character.CharWrapper, create bool) *instance {
	if h == in.owner {
		return in
	}
	id := h.Index()
	x := in.recipients[id]
	if x == nil && create {
		if in.recipients == nil {
			in.recipients = map[int]*instance{}
		}
		// The source owns graph expressions, sampling, permissions and layer state.
		// The target owns its key space, stored effects and hitlag clock.
		spec := *in.spec
		spec.ID = fmt.Sprintf("grant.%d.%s", in.owner.Index(), in.spec.ID)
		x = &instance{parent: in, port: in.port, c: in.c, owner: h, spec: &spec, groups: in.groups, refine: in.refine, setCount: in.setCount, profile: in.profile}
		in.recipients[id] = x
	}
	return x
}
func (in *instance) executeForTargets(a Action, layer *layerRef) bool {
	if a.Targets == nil {
		return in.executeBoundBuff(a, layer)
	}
	if in.port == nil {
		return false
	}
	targets := in.port.selectObjects(a.Targets)
	any := false
	prev := in.port.item
	defer func() { in.port.item = prev }()
	for _, q := range targets {
		if q.h == nil {
			continue
		}
		in.port.item = q
		if recipient := in.recipient(q.h, a.Spawn != nil); recipient != nil {
			if recipient.executeBoundBuff(a, layer) {
				if a.Type == "createBuff" && in.port.bus.aid != nil {
					undo := in.port.issueAid()
					in.port.bus.help(in.owner.Index(), q.h.Index(), aidStat, 0, a.Node)
					undo()
				}
				any = true
			}
		}
	}
	return any
}
func (in *instance) clearGrants() {
	in.detached = true
	for _, s := range in.activeMods {
		s.close("detach")
	}
	clear(in.latestMods)
	for _, list := range in.buffs {
		for _, x := range list {
			in.dropBuff(x)
		}
	}
	clear(in.buffs)
}
func (p *endpoint) grantSet(set *Objects) []object {
	if set == nil {
		return []object{{h: p.owner}}
	}
	return p.selectObjects(set)
}
func (p *endpoint) granted(v *Source) float64 {
	store := p.effects()
	if store == nil {
		return 0
	}
	count := 0
	for _, q := range p.grantSet(v.Set) {
		if q.h == nil {
			continue
		}
		in := store.recipient(q.h, false)
		if in != nil {
			_, n := in.findBuff(BuffSelector{Key: v.Ref, Pick: "latest"})
			count += n
		}
	}
	return float64(count)
}
func (p *endpoint) access(b *Binding, field string, write bool, value float64) (result float64) {
	var valid bool
	var observed *buffInstance
	if b != nil && p.bus.c.Trace != nil {
		defer func() {
			if !write || !valid {
				p.shareTrace(b, field, result, valid, observed)
			}
		}()
	}
	if b == nil {
		return 0
	}
	host := p.bus.mounts[mountKey{p.owner.Base.Key.String(), b.Host}]
	if host == nil || host.closed || host.effects() == nil {
		return 0
	}
	for _, ex := range host.effects().spec.Exports {
		if ex.Disabled || ex.Slot != b.Slot || ex.Name != b.Name || ex.Client != p.id || ex.Unit != b.Unit || ex.Version != b.Version || write && !ex.Write {
			continue
		}
		in := host.effects()
		pick := b.Pick
		if pick == "" {
			pick = "latest"
		}
		q := BuffSelector{Key: ex.Key, Pick: pick}
		if pick == "index" {
			if b.Index == nil {
				return 0
			}
			i := p.eval(*b.Index)
			if !validObjectFrame(i, 0) || i > 63 {
				return 0
			}
			q.Index = int(i)
		}
		if !write && (field == "sumStored" || field == "sumInitial" || field == "sumFinal") {
			// Authorization selects one exact slot on one host. Never add sibling
			// effects, missing slots or revoked bindings to the aggregate.
			var sum float64
			for _, layer := range in.buffs[ex.Key] {
				if !layer.alive(in) {
					continue
				}
				i := layer.def.slot(b.Slot)
				if i < 0 || layer.inline == nil || !layer.inline.slots[i].alive() {
					continue
				}
				valid = true
				switch field {
				case "sumStored":
					sum += layer.stored[i]
				case "sumInitial":
					sum += layer.initial[i]
				case "sumFinal":
					sum += in.finalValue(layer, i)
				}
			}
			return sum
		}
		x, n := in.findBuff(q)
		if field == "count" && !write {
			valid = true
			return float64(n)
		}
		if x == nil {
			return 0
		}
		i := x.def.slot(b.Slot)
		if i < 0 || x.inline != nil && x.inline.slots[i].revoked {
			return 0
		}
		if write && b.Unit == "boolean" && value != 0 && value != 1 {
			return 0
		}
		valid = true
		observed = x
		if write {
			old := x.stored[i]
			x.stored[i] = value
			if x.inline != nil {
				x.inline.slots[i].sampled = in.c.F
			}
			if in.tape() != nil {
				in.traceEffect(x, i, "store", &old, value, p.id)
			}
			return 1
		}
		source := x.def.Effects[i].Source
		switch field {
		case "attribute":
			// Zero means absent or a non-stat effect. Compare handles for
			// equality; the editor offers a named predicate for constants.
			if source.Kind == "stat" || source.Kind == "attack" {
				if k := statFor(source.Stat); k >= 0 {
					return float64(k) + 1
				}
			}
			return 0
		case "effectKind":
			switch source.Kind {
			case "stat":
				return 1
			case "attack":
				return 2
			case "react":
				return 3
			case "port":
				return 4
			case "healBonus":
				return 5
			case "shieldBonus":
				return 6
			case "stamina":
				return 7
			case "poiseReduction":
				return 8
			case "cooldown":
				return 9
			}
			return 0
		case "stored":
			return x.stored[i]
		case "exists":
			return 1
		case "initial":
			return x.initial[i]
		case "final":
			return in.finalValue(x, i)
		case "age", "duration", "left":
			return in.local(x, field)
		case "id", "serial", "receiver", "step", "side", "unit", "canRead", "sampleFrame", "remaining", "spent", "available", "priority", "born", "lastHit", "lastTarget", "lastFrame", "evaluated":
			if x.inline != nil {
				if field == "evaluated" {
					return x.inline.slots[i].field("final")
				}
				return x.inline.slots[i].field(field)
			}
		}
	}
	return 0
}
func (p *endpoint) write(o *Operation) bool {
	return p.access(o.Access, "stored", true, p.eval(o.Values["value"])) != 0
}
