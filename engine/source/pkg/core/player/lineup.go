package player

import (
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/keys"
)

// Entry gates are independent grants. Releasing one handle never releases another,
// even when the same graph creates a replacement with the same name.
type entryGate struct {
	source   int
	name     string
	targets  []int
	deadline func() int
}

type EntryStatus struct {
	Count, Source, Left int
	Name                string
}

type lineup struct {
	gates               []*entryGate
	requests            []SwapRequest
	inflight            *SwapRequest
	flushing, notifying bool
	serial              int
	entry               func() action.Info
}

func (h *Handler) RestrictEntry(source int, name string, targets []int, deadline func() int) func() {
	g := &entryGate{source, name, slices.Clone(targets), deadline}
	h.lineup.gates = append(h.lineup.gates, g)
	return func() {
		if i := slices.Index(h.lineup.gates, g); i >= 0 {
			h.lineup.gates = slices.Delete(h.lineup.gates, i, i+1)
		}
	}
}

// Locks use [start,end). A pending expiry in the task heap does not add one
// frame. When several grants overlap, report the longest one (oldest on ties).
func (h *Handler) EntryStatus(index int) EntryStatus {
	out := EntryStatus{Source: -1}
	for _, g := range h.lineup.gates {
		if !slices.Contains(g.targets, index) {
			continue
		}
		left := g.deadline() - *h.F
		if left <= 0 {
			continue
		}
		out.Count++
		if left > out.Left {
			out.Source, out.Left, out.Name = g.source, left, g.name
		}
	}
	return out
}

// SwapNotice describes an attempt separately from an actual change of active
// character. OnCharacterSwap remains the single source of completed transfers.
type SwapPhase string

const (
	SwapAccepted  SwapPhase = "accepted"
	SwapRejected  SwapPhase = "rejected"
	SwapCompleted SwapPhase = "completed"
	SwapCanceled  SwapPhase = "canceled"
)

type SwapReason int

const (
	SwapOK SwapReason = iota
	SwapNoTarget
	SwapSame
	SwapSealed
	SwapBusy
	SwapCooling
	SwapLocked
	SwapAirborne
	SwapInterrupted
	SwapExpired
	SwapFeedback
)

func (r SwapReason) String() string {
	return [...]string{"成功", "队员无效", "已经在场", "暂不可上场", "正在换人", "换人冷却中", "当前动作不可切换", "角色在空中", "换人被打断", "超过等待帧数", "换人回调不能立即再次换人"}[r]
}

type SwapNotice struct {
	ID, Source, From, To, Frame int
	Phase                       SwapPhase
	Reason                      SwapReason
}
type SwapRequest struct {
	Source, To, At, Wait          int
	Force                         bool
	Result                        func(SwapNotice)
	id, from, originalCD, started int
}

func (h *Handler) Swapping() bool { return h.lineup.inflight != nil }

// Requests are evaluated after the originating action is installed. Even a
// zero-delay request must not replace an animation while inside its Tick.
func (h *Handler) RequestSwap(q SwapRequest) bool {
	s := &h.lineup
	if s.notifying || len(s.requests) >= 256 {
		return false
	}
	s.serial++
	q.id = s.serial
	s.requests = append(s.requests, q)
	return true
}

func (h *Handler) explainSwap(target int, force bool) SwapReason {
	switch {
	case target < 0 || target >= len(h.chars):
		return SwapNoTarget
	case target == h.active:
		return SwapSame
	case h.EntryStatus(target).Count > 0:
		return SwapSealed
	case h.Swapping():
		return SwapBusy
	case h.airborne != Grounded:
		return SwapAirborne
	case !force && h.SwapCD > 0:
		return SwapCooling
	case !force && h.IsAnimationLocked(action.ActionSwap):
		return SwapLocked
	}
	return SwapOK
}

func (h *Handler) notifySwap(q *SwapRequest, phase SwapPhase, why SwapReason) {
	s := &h.lineup
	old := s.notifying
	s.notifying = true
	defer func() { s.notifying = old }()
	n := SwapNotice{q.id, q.Source, q.from, q.To, *h.F, phase, why}
	if q.Result != nil || why != SwapOK {
		state := map[SwapPhase]string{SwapAccepted: "已受理", SwapCompleted: "已到场", SwapRejected: "未受理", SwapCanceled: "已取消"}[phase]
		h.Log.NewEvent("换人请求 · "+state, glog.LogCharacterEvent, q.Source).
			Write("swap_phase", string(phase)).Write("swap_request", q.id).Write("swap_from", q.from+1).
			Write("swap_target", q.To+1).Write("swap_reason", why.String())
	}
	h.Events.Emit(event.OnSwapDecision, n)
	if q.Result != nil {
		q.Result(n)
	}
}

func (h *Handler) FlushSwapRequests() {
	s := &h.lineup
	if len(s.requests) == 0 || s.flushing || s.notifying {
		return
	}
	s.flushing = true
	defer func() { s.flushing = false }()
	batch := s.requests
	s.requests = nil
	for i := range batch {
		q := &batch[i]
		q.from = h.active
		if *h.F < q.At {
			s.requests = append(s.requests, *q)
			continue
		}
		why := h.explainSwap(q.To, q.Force)
		if why != SwapOK {
			if q.Wait > 0 && why != SwapNoTarget && why != SwapSame {
				if *h.F-q.At < q.Wait {
					s.requests = append(s.requests, *q)
					continue
				}
				why = SwapExpired
			}
			h.notifySwap(q, SwapRejected, why)
			continue
		}
		// beginSwap is the same path used by native skills and the rotation.
		if err := h.beginSwap(h.chars[q.To].Base.Key, nil, q); err == nil {
			h.ResetAllNormalCounter()
			h.Events.Emit(event.OnActionExec, h.active, action.ActionSwap, map[string]int(nil))
		}
	}
}

func (h *Handler) beginSwap(k keys.Char, param map[string]int, q *SwapRequest) error {
	manual := q == nil
	target, ok := h.charPos[k]
	if !ok {
		target = -1
	}
	s := &h.lineup
	if q == nil {
		s.serial++
		q = &SwapRequest{To: target, Source: h.active, from: h.active, id: s.serial, Force: true}
		// Explicit swap[wait=0] skips an unavailable switch, including cooldown.
		if v, found := param["wait"]; found && v == 0 {
			q.Force = false
		}
	}
	why := h.explainSwap(target, q.Force)
	if why != SwapOK {
		if why == SwapSame && q.Result == nil {
			return ErrActionNoOp
		}
		h.notifySwap(q, SwapRejected, why)
		return ErrActionRejected
	}
	q.originalCD, q.started = h.SwapCD, *h.F
	s.inflight = q
	if h.SwapCD > 0 {
		h.Log.NewEventBuildMsg(glog.LogActionEvent, h.active, "swapping ", h.chars[h.active].Base.Key.String(), " to ", k.String(), " (bypassed cd)").Write("swap_cd", h.SwapCD)
		h.SwapCD = 0
	} else {
		h.Log.NewEventBuildMsg(glog.LogActionEvent, h.active, "swapping ", h.chars[h.active].Base.Key.String(), " to ", k.String())
	}
	duration := h.Delays.Swap
	x := action.Info{Frames: func(action.Action) int { return duration }, AnimationLength: duration, CanQueueAfter: duration, State: action.SwapState}
	complete := h.swap(k)
	finish := func(why SwapReason) {
		if s.inflight != q {
			return
		}
		s.inflight = nil
		if why == SwapOK && h.EntryStatus(q.To).Count > 0 {
			why = SwapSealed
		}
		if why != SwapOK {
			h.SwapCD = max(h.SwapCD, q.originalCD-(*h.F-q.started))
			h.notifySwap(q, SwapCanceled, why)
			return
		}
		s.notifying = true
		complete()
		// Only a completed swap may schedule an entry skill. Start it after
		// the swap animation has left its Tick, on this very same frame.
		if unit, ok := h.ActiveChar().Character.(interface{ EntrySkill(bool) func() action.Info }); ok {
			s.entry = unit.EntrySkill(manual)
		}
		s.notifying = false
		h.notifySwap(q, SwapCompleted, SwapOK)
	}
	x.QueueAction(func() { finish(SwapOK) }, duration)
	x.OnRemoved = func(_ action.AnimationState) { finish(SwapInterrupted) }
	h.SetActionUsed(h.active, action.ActionSwap, &x)
	h.LastAction.Type = action.ActionSwap
	h.LastAction.Param = param
	h.LastAction.Char = h.active
	h.notifySwap(q, SwapAccepted, SwapOK)
	return nil
}
