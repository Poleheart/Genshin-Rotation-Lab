// RotationLab extension. AGPL-3.0-or-later.
package blueprint

import (
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// The released V2 & V3 graphs store a pool, not collision entities. Both
// manifest attacks and aura-only launches use center=primary. Show that
// logical center without inventing offsets, bodies, hits or targeting rolls.
// Limiting the adapter to the existing bindings keeps sealed plans editable
// and avoids changing either snapshot or its compiled program.
func (o *abilityOverride) enigmaAnchor() (spatial.Pose, bool) {
	if o.shared["元虚"] == nil || o.shared["最近显化的景色"] == nil || o.shared["元虚 · 显化次数"] == nil {
		return spatial.Pose{}, false
	}
	h := o.c.Combat
	for _, target := range h.Enemies() {
		if target != nil && target.Key() == h.DefaultTarget && target.IsAlive() {
			point := target.Pos()
			return spatial.Pose{X: point.X, Y: point.Y, Members: []string{spatial.TargetID(target.Key())}}, true
		}
	}
	return spatial.Pose{}, false
}

// Called at frame end on the actual active realm. Recasting changes its
// instance, even if the pool happens to be the same size before and after.
func (o *abilityOverride) observeEnigmas(t *spatial.Tape, instance int) {
	cell := o.shared["元虚"]
	if cell == nil || cell.read() < 1 {
		return
	}
	p, ok := o.enigmaAnchor()
	if !ok {
		return
	}
	p.Count = int(cell.read())
	t.Add("e"+strconv.Itoa(instance), "enigma", "元虚", o.owner.Index(), p)
}

// A count transition also covers instant creation + consumption (琴) and
// non-damaging E manifestations. Do not infer it from refreshes of the three
// recent-scenery buffs, hit rows or an enemy's later frame-end position.
func (o *abilityOverride) observeManifestation(t *spatial.Tape, serial int) {
	p, ok := o.enigmaAnchor()
	if !ok {
		return
	}
	forms := [...]string{"", "池中荷", "山中亭", "树下琴"}
	form := int(o.number("最近显化的景色"))
	if form < 1 || form >= len(forms) {
		return
	}
	id := "m" + strconv.Itoa(o.owner.Index()) + "-" + strconv.Itoa(o.c.F) + "-" + strconv.Itoa(serial)
	t.Add(id, "manifest", forms[form], o.owner.Index(), p)
}
