package blueprint

import (
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// The iterator takes a snapshot of generation references before any callbacks.
// A visit may dismiss or replace an object. Its successor is never substituted.
func (o *abilityOverride) selectLiving(a CharAction) ([]*livingObject, bool) {
	v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
	class := v.integer("objectClass", 0, 0, 1e9)
	shared := v.flag("shareClass", false)
	scene := v.flag("scenePickup", false)
	take := v.integer("take", 0, 0, 256)
	order := v.choice("pickOrder", "born", "born", "recent", "nearest", "random", "firstRandom")
	if v.bad {
		return nil, false
	}
	if scene && !shared {
		bus(o.c).fail("节点 %s 遍历场景拾取物需包含队伍公开对象", a.Node)
		return nil, false
	}
	if shared && class == 0 {
		bus(o.c).fail("节点 %s 遍历队伍公开对象需要指定非零分类编号", a.Node)
		return nil, false
	}
	var at info.Point
	if order == "nearest" || len(a.Regions) > 0 {
		var ok bool
		at, _, ok = o.port.center(&Objects{})
		if !ok {
			return nil, true
		}
	}
	items := make([]*livingObject, 0, 4)
	for _, x := range o.world().slots {
		// Sharing is opt-in at both ends and confined to this exact class.
		// Named slots stay local even when the caller visits a teammate's object.
		local := x.slot.actor == o.owner.Index() && x.slot.mount == o.gearMount()
		if !local && (!shared || x.pet == nil || !x.pet.shareClass || x.pet.class != class) {
			continue
		}
		if !x.alive() || x.finishing() {
			continue
		}
		if a.Op != "all" && a.Op != x.kind() {
			continue
		}
		if class > 0 && (x.pet == nil || x.pet.class != class) {
			continue
		}
		items = append(items, x)
	}
	if scene && (a.Op == "all" || a.Op == "summon") {
		items = o.includePickups(items, class)
	} else {
		sort.Slice(items, func(i, j int) bool { return items[i].instance < items[j].instance })
	}
	// Apply a per-volume closest limit before taking the union. Overlaps count once.
	if len(a.Regions) > 0 {
		keep := map[*livingObject]bool{}
		for _, region := range a.Regions {
			area, ok := o.port.sampleArea(region)
			if !ok {
				return nil, false
			}
			origin, dir, ok := o.port.center(&Objects{Area: &area})
			if !ok {
				continue
			}
			var selected []*livingObject
			for _, x := range items {
				if inside(&area, x.pos.Sub(origin), dir) {
					selected = append(selected, x)
				}
			}
			if area.Limit > 0 && area.Limit < len(selected) {
				sort.SliceStable(selected, func(i, j int) bool { return selected[i].pos.Distance(origin) < selected[j].pos.Distance(origin) })
				selected = selected[:area.Limit]
			}
			for _, x := range selected {
				keep[x] = true
			}
		}
		all := items
		items = items[:0]
		for _, x := range all {
			if keep[x] {
				items = append(items, x)
			}
		}
	}
	switch order {
	case "recent":
		for i, j := 0, len(items)-1; i < j; i, j = i+1, j-1 {
			items[i], items[j] = items[j], items[i]
		}
	case "nearest":
		sort.SliceStable(items, func(i, j int) bool { return items[i].pos.Distance(at) < items[j].pos.Distance(at) })
	case "firstRandom":
		// Select in creation order first. Only this prefix participates
		// in the shuffle, including its draws from the combat RNG.
		if take > 0 && len(items) > take {
			items = items[:take]
		}
		fallthrough
	case "random":
		shuffled := make([]*livingObject, len(items))
		for i, j := range o.c.Rand.Perm(len(items)) {
			shuffled[i] = items[j]
		}
		items = shuffled
	}
	if take > 0 && len(items) > take {
		items = items[:take]
	}
	return items, true
}
