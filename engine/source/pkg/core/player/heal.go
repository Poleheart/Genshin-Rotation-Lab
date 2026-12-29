package player

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (h *Handler) Heal(hi info.HealInfo) {
	if hi.Target == -1 { // all
		for i := range h.chars {
			if !h.Fallen(i) {
				h.chars[i].Heal(&hi)
			}
		}
	} else if !h.Fallen(hi.Target) {
		h.chars[hi.Target].Heal(&hi)
	}
}

func (h *Handler) Drain(di info.DrainInfo) float64 {
	h.Events.Emit(event.OnPlayerPreHPDrain, &di)
	if di.Amount > 0 && (h.CombatDefeat || h.Events.Observed(event.OnLossCheck) || h.Events.Observed(event.OnLossSettled) || h.Events.Observed(event.OnActorFallen)) {
		return h.resolveLoss(&di)
	}
	// Report the same actual loss even when no protection or loss listener
	// is present. The attack and pre-drain events still expose the request.
	if di.Amount > 0 {
		di.Amount = min(di.Amount, h.chars[di.ActorIndex].CurrentHP())
		if di.Amount <= 0 {
			return 0
		}
	}
	h.applyPoise(&di)
	h.chars[di.ActorIndex].Drain(&di)
	return di.Amount
}
