package player

import (
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/status"
)

// Each owner and equipment mount can lend a jump to the same character.
// Expiring one grant does not remove a simultaneous native or graph grant.
const JumpAssistPrefix = "blueprint.jumpAssist."

func HasHighJump(w *character.CharWrapper) bool {
	return w.StatusIsActive(XianyunAirborneBuff) || w.HasStatusPrefix(JumpAssistPrefix)
}

// CanHighJump is a read-only preview for alternate jump and plunge motions.
// An expiring grant stays effective through a jump that has already started.
func (h *Handler) CanHighJump(w *character.CharWrapper, world *status.Handler) bool {
	return HasHighJump(w) || h.active == w.Index() &&
		(h.airborne == AirborneStellarSwirl || h.airborne == AirborneXianyun ||
			world != nil && world.Duration(StellarSwirlAirborneBuff) > 0)
}
