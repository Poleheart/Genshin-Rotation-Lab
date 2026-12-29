package player

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

type recoveryWindow struct {
	until  int
	report func(string)
}

func (h *Handler) Fallen(who int) bool { return h.fallen[who] != nil }

// A successful fatal guard may leave an unpaid recovery requirement. A new
// shield or a real heal for this recipient, not a party-wide notification or
// overheal, discharges it within [created, until).
func (h *Handler) WaitRecovery(who, frames int, report func(string)) {
	if frames <= 0 || who < 0 || who >= len(h.chars) || h.Fallen(who) {
		return
	}
	if h.recovery == nil {
		h.recovery = map[int]*recoveryWindow{}
		h.Events.Subscribe(event.OnHeal, func(args ...any) {
			target := args[1].(int)
			if args[2].(float64) > args[3].(float64) {
				h.recovered(target, "healed")
			}
		}, "player.rescue.heal")
		h.Events.Subscribe(event.OnShielded, func(args ...any) {
			s := args[0].(shield.Shield)
			if s.CurrentHP() <= 0 {
				return
			}
			target := s.ShieldTarget()
			if target < 0 {
				target = h.Active()
			}
			h.recovered(target, "shielded")
		}, "player.rescue.shield")
	}
	if h.recovery[who] != nil {
		return
	}
	w := &recoveryWindow{until: *h.F + frames, report: report}
	h.recovery[who] = w
	report("pending")
	h.Tasks.Add(func() {
		if h.recovery[who] != w {
			return
		}
		delete(h.recovery, who)
		report("failed")
		h.markFallen(who, "救援结束 · 无法战斗")
	}, frames)
}
func (h *Handler) recovered(who int, why string) {
	w := h.recovery[who]
	if w == nil || *h.F >= w.until {
		return
	}
	delete(h.recovery, who)
	w.report(why)
}

func (h *Handler) markFallen(who int, reason string) {
	if h.Fallen(who) {
		return
	}
	if h.fallen == nil {
		h.fallen = make(map[int]func())
	}
	h.fallen[who] = h.RestrictEntry(who, "无法战斗", []int{who}, func() int { return 1 << 30 })
	h.chars[who].SetHPByAmount(0)
	if h.CombatDefeat && who == h.active {
		// Leave a switch to a living actor intact. An interrupted charge or
		// midair action must not trap the rest of the party in its action lock.
		h.airborne = Grounded
		h.ClearControl(who)
		if !h.Swapping() && h.AnimationHandler != nil {
			h.AnimationHandler.StopOnDefeat(who)
		}
	}
	if w := h.recovery[who]; w != nil {
		delete(h.recovery, who)
		w.report("failed")
	}
	h.Log.NewEvent(reason, glog.LogCharacterEvent, who).Write("actor_fallen", true)
	h.Events.Emit(event.OnActorFallen, who)
}

// Revive can run either during the lethal loss or after a fall. Release only
// the gate installed by markFallen. Other restrictions retain their own clocks.
func (h *Handler) Revive(source, who int, hp float64) bool {
	if who < 0 || who >= len(h.chars) || source < 0 || source >= len(h.chars) || !(hp > 0) || math.IsInf(hp, 0) {
		return false
	}
	target := h.chars[who]
	if target.CurrentHP() > 0 && !h.Fallen(who) {
		return false
	}
	target.SetHPByAmount(hp)
	amount := target.CurrentHP()
	if amount <= 0 {
		return false
	}
	if unlock := h.fallen[who]; unlock != nil {
		unlock()
		delete(h.fallen, who)
	}
	h.recovered(who, "revived")
	h.Log.NewEvent("角色复苏", glog.LogCharacterEvent, who).Write("revived_by", source).Write("hp", amount)
	h.Events.Emit(event.OnActorRevived, source, who, amount)
	return true
}
