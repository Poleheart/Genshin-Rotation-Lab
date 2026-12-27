package blueprint

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// One grant belongs to an exact (field generation, recipient, node) triple.
// Display names and stacking groups never act as withdrawal keys.
type areaGrant struct {
	lastSeq            int
	bindingID, sampled int
	id                 int
	node               string
	where              origin
	field              *areaState
	member             *areaMember
	spec               *FieldGrant
	value              float64
	removed            bool
}

func grantUnit(g *areaGrant) string {
	if g == nil {
		return ""
	}
	if g.spec.Kind == "stat" {
		switch g.spec.Stat {
		case "em", "hp", "atk", "def", "base_atk", "base_hp", "base_def":
			return "number"
		}
	}
	return "percent"
}
func (g *areaGrant) valid() bool {
	x, m := g.field.x, g.member
	return !g.removed && x.alive() && m.q.alive() && (m.present || x.graph.c.F < m.until)
}
func (g *areaGrant) statKey() string { return fmt.Sprintf("blueprint-field/%d", g.id) }
func (g *areaGrant) install() {
	if g.spec.Kind != "stat" {
		return
	}
	stat := statFor(g.spec.Stat)
	m := character.StatMod{Base: modifier.NewBase(g.statKey(), -1), AffectedStat: stat}
	m.Amount = func() []float64 {
		if !g.valid() || !g.selected() {
			return nil
		}
		out := make([]float64, attributes.EndStatType)
		out[stat] = g.value
		return out
	}
	g.member.q.h.AddStatMod(m)
}
func (g *areaGrant) selected() bool {
	if g.spec.Policy == "sum" {
		return true
	}
	w := &g.field.x.graph.world().fields
	for _, f := range w.active {
		if m := f.contains(g.member.q); m != nil {
			for _, other := range m.grants {
				if g != other && other.valid() && other.spec.Kind == "stat" && g.spec.Stat == other.spec.Stat && g.spec.Group == other.spec.Group && other.beats(g) {
					return false
				}
			}
		}
	}
	return true
}
func (g *areaGrant) beats(old *areaGrant) bool {
	if g.spec.Policy == "max" && g.value != old.value {
		return g.value > old.value
	}
	return g.id < old.id
}
func (g *areaGrant) remove(state string) {
	if g.removed {
		return
	}
	g.removed = true
	if g.spec.Kind == "stat" {
		g.member.q.h.DeleteStatMod(g.statKey())
	}
	g.field.record(g.member, state, g, g.value, 0)()
}
func (f *areaState) withdraw(m *areaMember, state string) {
	closeBindings(m.bindings, state)
	m.bindings = nil
	for _, g := range m.grants {
		g.remove(state)
	}
	m.grants = nil
}
func (f *areaState) purge(m *areaMember, group string) bool {
	ok := false
	for _, g := range m.grants {
		if (group == "" || g.spec.Group == group) && g.valid() {
			g.remove("purge")
			ok = true
		}
	}
	return ok
}
func (f *areaState) restoreGrants(m *areaMember) {
	for _, g := range m.grants {
		if !g.removed {
			continue
		}
		g.removed = false
		g.install()
		f.record(m, "restore", g, 0, g.value)()
	}
}
func (f *areaState) grant(m *areaMember, a CharAction) bool {
	o := f.x.graph
	spec := a.Grant
	if (spec.Kind == "stat") != (m.q.h != nil) {
		return false
	}
	value := o.eval(a.Amount)
	if math.IsInf(value, 0) || math.IsNaN(value) {
		bus(o.c).fail("领域授予节点 %s 数值无效", a.Node)
		return false
	}
	for _, g := range m.grants {
		if g.node != a.Node {
			continue
		}
		if g.removed {
			return false
		}
		if *g.spec != *spec {
			bus(o.c).fail("同一领域授予节点 %s 声明了不同效果", a.Node)
			return false
		}
		if value != g.value {
			old := g.value
			g.value = value
			g.sampled = o.c.F
			f.record(m, "update", g, old, value)()
		}
		return true
	}
	w := &o.world().fields
	for _, field := range w.active {
		if other := field.contains(m.q); other != nil {
			for _, g := range other.grants {
				if g.spec.Group == spec.Group && g.spec.Kind == spec.Kind && g.spec.Policy != spec.Policy {
					bus(o.c).fail("领域效果组 %s 的叠加方式不一致，检查节点 %s 和 %s", spec.Group, g.node, a.Node)
					return false
				}
			}
		}
	}
	w.serial++
	g := &areaGrant{id: w.serial, node: a.Node, where: a.Addr, field: f, member: m, spec: spec, value: value}
	if spec.Definition != "" {
		b := bus(o.c)
		b.nextMod++
		g.bindingID, g.sampled = b.nextMod, o.c.F
	}
	m.grants = append(m.grants, g)
	g.install()
	f.record(m, "grant", g, 0, value)()
	return true
}

type areaTotal struct {
	selected *areaGrant
	value    float64
}

func (w *fieldWorld) reductions(t info.Target, kind string, element attributes.Element, buf []areaTotal) []areaTotal {
	// Iterate in creation order. A map iteration here would make arithmetic
	// order and the fallback after a withdrawal nondeterministic.
	for _, f := range w.active {
		if !f.x.alive() {
			continue
		}
		m := f.contains(object{t: t})
		if m == nil {
			continue
		}
		for _, g := range m.grants {
			if g.spec.Kind != kind || !g.valid() {
				continue
			}
			if kind == "resist" {
				key := g.spec.Element
				if key == "elemental" {
					if element == attributes.Physical || element == attributes.NoElement {
						continue
					}
				} else if key != "all" && abilityElement(key) != element {
					continue
				}
			}
			existing := -1
			for i, total := range buf {
				if total.selected.spec.Group == g.spec.Group {
					existing = i
					break
				}
			}
			if existing < 0 {
				buf = append(buf, areaTotal{g, g.value})
				continue
			}
			total := &buf[existing]
			if g.spec.Policy == "sum" {
				total.value += g.value
			} else if g.beats(total.selected) {
				total.selected = g
				total.value = g.value
			}
		}
	}
	return buf
}
func (w *fieldWorld) adjustment(t info.Target, kind string, element attributes.Element) float64 {
	var buf [4]areaTotal
	sum := 0.0
	for _, v := range w.reductions(t, kind, element, buf[:0]) {
		sum += v.value
	}
	return sum
}
func (w *fieldWorld) Resistance(t info.Target, el attributes.Element) float64 {
	return w.adjustment(t, "resist", el)
}
func (w *fieldWorld) Defense(t info.Target) float64 {
	return w.adjustment(t, "defense", attributes.NoElement)
}
func (w *fieldWorld) Direct(t info.Target, actor int, base float64) float64 {
	var buf [4]areaTotal
	for _, total := range w.reductions(t, "taken", attributes.NoElement, buf[:0]) {
		g := total.selected
		x := g.field.x
		o := x.graph
		old := base
		factor := max(0, 1+total.value)
		base *= factor
		if tape := o.tape(); tape != nil {
			v := o.at(g.where, "object", x.label)
			v.State = "factor"
			v.Owner = traceInt(x.slot.actor)
			v.Actor = actor
			v.Node, v.Target = g.node, traceInt(int(t.Key()))
			v.Instance, v.Slot, v.Provider = x.instance, x.slot.key, g.spec.Group
			v.Mount, v.Cast, v.Local = x.mountPath(), o.castID(x.cast), traceInt(o.c.F-x.born)
			v.Unit, v.Before, v.After, v.Value = "factor", number(old), number(base), number(factor)
			v.Cause = x.originSeq
			v.Ticket = g.id
			g.annotate(&v)
			for _, f := range w.active {
				if m := f.contains(object{t: t}); m != nil {
					for _, src := range m.grants {
						if src.valid() && src.spec.Kind == "taken" && src.spec.Group == g.spec.Group && (src.spec.Policy == "sum" || src == g) {
							v.Inputs = append(v.Inputs, fmt.Sprintf("%s #%d · %g%%", f.x.label, f.x.instance, 100*src.value))
							v.Grants = append(v.Grants, src.lastSeq)
						}
					}
				}
			}
			tape.Put(v)
		}
	}
	return base
}

// Membership and group arbitration keep their original lifetime and clock.
// A migrated definition contributes one binding id per field grant. Updates,
// purges, re-entry restoration and direct factors keep that identity.
func (g *areaGrant) annotate(v *observation) {
	if g.bindingID == 0 {
		return
	}
	v.BindingID, v.Holder, v.Generation = g.bindingID, "member", g.field.x.instance
	v.Definition, v.Scope = g.spec.Definition, g.spec.DefinitionPath
	v.Sample, v.SampleFrame = "capture", traceInt(g.sampled)
	v.Port = "field." + g.spec.Kind
	if g.spec.Kind == "stat" {
		v.Port = "panel.stat." + g.spec.Stat
	}
	if v.State != "factor" {
		v.Unit = g.spec.Unit
	}
}
