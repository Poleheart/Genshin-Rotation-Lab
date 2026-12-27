// RotationLab extension. AGPL-3.0-or-later.
package info

// MeasuredHit is the same settled observation for a sampled replay and a
// fixed-frame optimizer run. Row remains in the existing lab-eval wire order.
// A respawning enemy can have several keys but only one logical target slot.
type MeasuredHit struct {
	Row     []any `json:"row"`
	Contact int   `json:"contact"`
	Slot    int   `json:"slot"`
}

func (atk *AttackEvent) MeasureHit(frame int, target Target, amount float64, crit bool) MeasuredHit {
	a := atk.Info
	slot := int(target.Key())
	if ref, ok := target.(interface{ PhaseIndex() int }); ok {
		slot = ref.PhaseIndex() + 1
	}
	return MeasuredHit{
		Row:     []any{frame, a.ActorIndex, a.Abil, atk.ElementID(), crit, target.Key(), amount, int(a.AttackTag), a.AmpType, a.CatalyzedType, a.Mult, a.FlatDmg, a.BaseDmgBonus, a.Elevation},
		Contact: atk.ContactFrame,
		Slot:    slot,
	}
}

// Experimental elements do not alias native aura or stat slots.
func (atk *AttackEvent) ElementID() string {
	if r := atk.ElementRule; r != nil && r.Custom != "" {
		return r.Custom
	}
	return atk.Info.Element.String()
}
