package info

// Reach is checked before a target spends an attack's contact or target cap.
// Elevation in AttackInfo is a damage term, unrelated to geometry.
func CanReach(t Target, a *AttackInfo, report bool) bool {
	if x, ok := t.(interface{ InReach(*AttackInfo, bool) bool }); ok {
		return x.InReach(a, report)
	}
	return true
}
