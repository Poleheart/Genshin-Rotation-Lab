package player

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Loss is a single after-shield transaction. Only the synchronous preview is
// writable. A protection may reserve once and is settled before its follow-up.
type Loss struct {
	ID, Target                                                int
	HP, MaxHP, Requested, Remaining, Actual, Protected, Floor float64
	External, Open                                            bool
	Commit, Follow                                            func()
}

func (x *Loss) AvoidFatal(floor, capacity float64) bool {
	if !x.Open || x.Floor > 0 || !(x.HP > 0 && x.Remaining >= x.HP && floor > 0 && floor <= x.MaxHP) {
		return false
	}
	// If the requested floor exceeds current life, protection also restores life.
	needed := x.Remaining - x.HP + floor
	if math.IsInf(needed, 0) || !(needed <= capacity) {
		return false
	}
	x.Protected = needed
	x.Floor = floor
	x.Remaining = max(0, x.HP-floor)
	return true
}

func (h *Handler) resolveLoss(di *info.DrainInfo) float64 {
	target := h.chars[di.ActorIndex]
	h.transaction++
	x := &Loss{ID: h.transaction, Target: di.ActorIndex, HP: target.CurrentHP(), MaxHP: target.MaxHP(), Requested: di.Amount, Remaining: di.Amount, External: di.External, Open: true}
	h.Events.Emit(event.OnLossCheck, x)
	x.Open = false
	di.Amount = min(x.HP, max(0, x.Remaining))
	x.Actual = di.Amount
	if x.Floor > x.HP {
		target.SetHPByAmount(x.Floor)
	}
	if di.Amount > 0 {
		h.applyPoise(di)
		target.Drain(di)
	}
	if x.Protected > 0 || x.Actual != x.Requested {
		h.Log.NewEvent("生命扣除结算", glog.LogCharacterEvent, x.Target).
			Write("loss_id", x.ID).Write("requested_loss", x.Requested).Write("protected_loss", x.Protected).Write("actual_loss", x.Actual)
	}
	if x.Commit != nil {
		x.Commit()
	}
	h.Events.Emit(event.OnLossSettled, x)
	if x.Follow != nil {
		x.Follow()
	}
	if (h.CombatDefeat || h.Events.Observed(event.OnActorFallen)) && x.HP > 0 && target.CurrentHP() <= 0 {
		h.markFallen(x.Target, "无法战斗")
	}
	return x.Actual
}

// Resistance to interruption is independent of damage immunity and of
// permission to switch. A grant can be tied to the life of a summoned object.
type resistance struct {
	actor   int
	expires func() int
}

func (h *Handler) ProtectControl(actor int, expires func() int) func() {
	g := &resistance{actor, expires}
	if h.resist == nil {
		h.resist = map[*resistance]bool{}
	}
	h.resist[g] = true
	h.ClearControl(actor)
	return func() { delete(h.resist, g) }
}
func (h *Handler) ResistsControl(actor int) bool {
	for g := range h.resist {
		if g.actor == actor && g.expires() > *h.F {
			return true
		}
	}
	return false
}
func (h *Handler) Control(actor, frames int) bool {
	if actor < 0 || actor >= len(h.chars) || frames <= 0 || h.ResistsControl(actor) {
		return false
	}
	if h.control == nil {
		h.control = map[int]int{}
	}
	h.control[actor] = max(h.control[actor], *h.F+frames)
	return true
}
func (h *Handler) ControlRemaining(actor int) int {
	end := h.control[actor]
	for k, v := range h.restrictions {
		if k.actor == actor {
			end = max(end, v)
		}
	}
	return max(0, end-*h.F)
}
func (h *Handler) ClearControl(actor int) {
	delete(h.control, actor)
	for k := range h.restrictions {
		if k.actor == actor {
			delete(h.restrictions, k)
		}
	}
}
