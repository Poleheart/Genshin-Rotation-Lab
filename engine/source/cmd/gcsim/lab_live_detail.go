// RotationLab extension. AGPL-3.0-or-later.
package main

type liveHeal struct {
	Frame  int     `json:"frame"`
	Actor  int     `json:"actor"`
	Amount float64 `json:"amount"`
	X      float64 `json:"x"`
	Y      float64 `json:"y"`
}

// Displayed damage is distinct from the HP credited to the team's score.
// Keep the first eight columns intact for existing clients.
func liveHitDetail(a map[string]any) map[string]any {
	kind, amount := "damage", a["damage"]
	if a["duck_damage"] != nil {
		kind, amount = "duck", a["duck_damage"]
	} else if a["encounter_feedback"] == true {
		kind = "feedback"
	} else if a["display_damage"] != nil {
		kind, amount = "shield", a["display_damage"]
	}
	detail := map[string]any{"kind": kind, "display": amount}
	for src, dst := range map[string]string{"contact_x": "x", "contact_y": "y", "amp": "amp", "cata": "cata", "attack-tag": "tag", "duck_slot": "slot", "duck_wave": "wave"} {
		if a[src] != nil {
			detail[dst] = a[src]
		}
	}
	return detail
}
