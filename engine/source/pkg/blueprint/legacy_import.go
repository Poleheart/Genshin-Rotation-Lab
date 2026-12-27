package blueprint

// This adapter decodes frozen v1 IR without guessing source links. Legacy
// permanent effects precede equip handlers; delayed stack grants stay bound
// to the same layer. All paths run the same live closure implementation.
func importGrant(m Mod, bound bool) Action {
	return Action{Type: "createBuff", Spawn: &ClosureDef{
		Key: "@v1/" + m.Key, Exclusive: m.Key, MinPieces: m.SetCount, Duration: max(m.Duration, 0), Hitlag: m.Hitlag,
		BindLayer: bound, Policy: "replace", Limit: 64,
		Effects: []ClosureEffect{{ID: "first", Source: m, Formula: Expr{Local: "live.first"}}},
	}}
}
func importActions(as []Action, layer bool) ([]Action, bool) {
	var copyOf []Action
	for i, v := range as {
		next, yes := importActions(v.Do, layer)
		other, no := importActions(v.Else, layer)
		if v.Type != "buff" && !yes && !no {
			continue
		}
		if copyOf == nil {
			copyOf = append([]Action(nil), as...)
		}
		if v.Type == "buff" && v.Buff != nil {
			copyOf[i] = importGrant(*v.Buff, layer)
		} else {
			copyOf[i].Do = next
			copyOf[i].Else = other
		}
	}
	if copyOf != nil {
		return copyOf, true
	}
	return as, false
}
func importEquipment(v *Spec) *Spec {
	// Avoid touching the file, shared spec or stable source map.
	var upgraded *Spec
	ensure := func() {
		if upgraded != nil {
			return
		}
		clone := *v
		clone.Stacks = append([]Stack(nil), v.Stacks...)
		clone.Rules = append([]Rule(nil), v.Rules...)
		upgraded = &clone
	}
	for i, r := range v.Rules {
		if list, ok := importActions(r.Do, false); ok {
			ensure()
			upgraded.Rules[i].Do = list
		}
	}
	for i, s := range v.Stacks {
		if list, ok := importActions(s.OnAdd, true); ok {
			ensure()
			upgraded.Stacks[i].OnAdd = list
		}
	}
	if len(v.Mods) > 0 {
		ensure()
		var all []Action
		for _, m := range v.Mods {
			all = append(all, importGrant(m, false))
		}
		upgraded.Rules = append([]Rule{{Event: "equip", Do: all}}, upgraded.Rules...)
		upgraded.Mods = nil
	}
	if upgraded == nil {
		return v
	}
	return upgraded
}
