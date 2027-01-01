// RotationLab extension. AGPL-3.0-or-later.
package simulation

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

// Only transitions are retained, as extra fields of the existing frame.
// Do not re-run ActionReady or consume an event number to explain a wait.
type labDecision struct {
	Burst  *labBurstReading `json:"burst,omitempty"`
	Seq    int              `json:"seq"`
	State  string           `json:"state"`
	Reason string           `json:"reason,omitempty"`
	Key    string           `json:"key,omitempty"`
	Who    int              `json:"who,omitempty"`
	At     int              `json:"at,omitempty"`
	ID     string           `json:"id,omitempty"`
}

// Snapshot the resource at ReadyCheck, before Exec can spend it in this frame.
// Do not call ActionReady again or infer affordability from the later gauge.
// LabButtons describes the default button. An argument-dependent custom graph
// can have a different payment, so its cost is never promised to the caller.
type labBurstReading struct {
	Events   int     `json:"events"`
	Value    float64 `json:"value"`
	Cost     float64 `json:"cost"`
	CD       int     `json:"cd"`
	Resource string  `json:"resource,omitempty"`
	Waived   bool    `json:"waived,omitempty"`
	Custom   bool    `json:"custom,omitempty"`
}

func (s *Simulation) labBurstReading(q *action.Eval) *labBurstReading {
	u, ok := s.C.Player.ByKey(q.Char)
	if !ok || u.Index() != s.C.Player.Active() {
		return nil
	}
	if trace := s.C.Trace; trace != nil {
		old := trace.Reading
		trace.Reading = true
		defer func() { trace.Reading = old }()
	}
	v := s.observeButtons(u.Index())
	log, ok := s.C.Log.(interface{ RecordedCount() int })
	if !ok {
		return nil
	}
	return &labBurstReading{
		Events: log.RecordedCount(), Value: v.Value, Cost: v.BurstCost, CD: v.BurstCD,
		Resource: v.Resource, Waived: v.IgnoreEnergy, Custom: v.Custom,
	}
}

type decisionLog struct {
	seq                 int
	intent              *action.Eval
	last                string
	changes             []labDecision
	sequentialCastFrame int
}

// SequentialCastThisFrame reports successful player actions in a sequential
// live rotation. A wait is a clock advance. It does not call Player.Exec.
// Interactive rotations use their actual input receipts instead.
func (s *Simulation) SequentialCastThisFrame() bool {
	return s.C.F > 0 && s.actions.sequentialCastFrame == s.C.F
}

func (s *Simulation) labRequested(q *action.Eval) {
	if !s.C.Flags.LogDebug || s.FrameBoundary != nil || s.LabFrames != nil {
		return
	}
	d := &s.actions
	d.seq++
	d.intent = q
	d.last = ""
	item := labDecision{Seq: d.seq, State: "request", Key: q.Action.String(), At: s.C.F, Who: s.C.Player.Active()}
	if q.Action != action.ActionWait {
		if unit, ok := s.C.Player.ByKey(q.Char); ok {
			item.Who = unit.Index()
		}
	}
	if s.inputs != nil {
		item.ID = s.inputs.current.ID
		item.At = s.inputs.current.At
		item.Who = s.inputs.current.Who
	}
	d.changes = append(d.changes, item)
}
func (s *Simulation) labDecision(state, reason string) {
	d := &s.actions
	if d.intent == nil {
		return
	}
	if state == "waiting" && reason != "" && d.last == reason {
		return
	}
	d.last = reason
	item := labDecision{Seq: d.seq, State: state, Reason: reason}
	if d.intent.Action == action.ActionBurst && (state == "ready" || state == "waiting" && (reason == action.InsufficientEnergy.String() || reason == action.BurstCD.String())) {
		item.Burst = s.labBurstReading(d.intent)
	}
	d.changes = append(d.changes, item)
	if state == "executed" || state == "rejected" || state == "expired" || state == "noop" {
		d.intent = nil
	}
}

func (s *Simulation) labExecuted(q *action.Eval, err error) {
	if s.FrameBoundary != nil && s.inputs == nil && err == nil {
		s.actions.sequentialCastFrame = s.C.F
	}
	if s.actions.intent == nil {
		return
	}
	if q != s.actions.intent {
		if err == nil {
			s.labDecision("waiting", "swap")
		}
		return
	}
	switch err {
	case nil:
		s.labDecision("executed", "")
	case player.ErrActionNoOp:
		s.labDecision("noop", "noop")
	case player.ErrActionRejected:
		s.labDecision("rejected", "rejected")
	default:
		s.labDecision("rejected", "invalid")
	}
}
