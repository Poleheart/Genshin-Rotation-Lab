// RotationLab extension. AGPL-3.0-or-later.
package simulation

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

// Only transitions are retained, as extra fields of the existing frame.
// Do not re-run ActionReady or consume an event number to explain a wait.
type labDecision struct {
	Seq    int    `json:"seq"`
	State  string `json:"state"`
	Reason string `json:"reason,omitempty"`
	Key    string `json:"key,omitempty"`
	Who    int    `json:"who,omitempty"`
	At     int    `json:"at,omitempty"`
	ID     string `json:"id,omitempty"`
}
type decisionLog struct {
	seq     int
	intent  *action.Eval
	last    string
	changes []labDecision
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
	d.changes = append(d.changes, labDecision{Seq: d.seq, State: state, Reason: reason})
	if state == "executed" || state == "rejected" || state == "expired" || state == "noop" {
		d.intent = nil
	}
}

func (s *Simulation) labExecuted(q *action.Eval, err error) {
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
