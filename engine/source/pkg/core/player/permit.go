package player

// A temporary permission is separate from the character's energy, cooldowns
// and custom resource. A ready check can read it many times. Only a completed
// action spends it, once. Different encounters can never revoke each other.
type permissionKey struct{ source, actor int }
type burstPermission struct {
	key    permissionKey
	until  int
	commit func(index int, hp float64)
}

func (h *Handler) AllowBurst(actor, source, frames int, commit func(int, float64)) bool {
	if actor < 0 || actor >= len(h.chars) || h.Fallen(actor) || source <= 0 || frames <= 0 || commit == nil {
		return false
	}
	if h.permits == nil {
		h.permits = make(map[permissionKey]*burstPermission)
	}
	key := permissionKey{source, actor}
	h.permits[key] = &burstPermission{key: key, until: *h.F + frames, commit: commit}
	return true
}
func (h *Handler) permission(actor int) *burstPermission {
	var next *burstPermission
	for key, p := range h.permits {
		if key.actor != actor || p.until <= *h.F {
			continue
		}
		if next == nil || p.until < next.until || p.until == next.until && key.source < next.key.source {
			next = p
		}
	}
	return next
}
func (h *Handler) HasBurstPermit(actor int) bool {
	return len(h.permits) > 0 && !h.Fallen(actor) && h.permission(actor) != nil
}
func (h *Handler) BurstPermitRemaining(actor, source int) int {
	if p := h.permits[permissionKey{source, actor}]; p != nil && !h.Fallen(actor) {
		return max(0, p.until-*h.F)
	}
	return 0
}
func (h *Handler) RevokeBurst(source int) {
	for k := range h.permits {
		if k.source == source {
			delete(h.permits, k)
		}
	}
}
func (h *Handler) ControlBy(actor, source, frames int) bool {
	if source <= 0 || actor < 0 || actor >= len(h.chars) || frames <= 0 || h.Fallen(actor) || h.ResistsControl(actor) {
		return false
	}
	if h.restrictions == nil {
		h.restrictions = map[permissionKey]int{}
	}
	k := permissionKey{source, actor}
	h.restrictions[k] = max(h.restrictions[k], *h.F+frames)
	return true
}
func (h *Handler) ControlByRemaining(actor, source int) int {
	return max(0, h.restrictions[permissionKey{source, actor}]-*h.F)
}
func (h *Handler) ReleaseControlBy(source int) {
	for k := range h.restrictions {
		if k.source == source {
			delete(h.restrictions, k)
		}
	}
}
