// RotationLab extension. AGPL-3.0-or-later.
package character

import (
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// NormalHistory is private to one party member and one simulation. The
// live UI and the full replay consume the same frame-end value.
type NormalHistory struct {
	count, next, total int
	last, previous     *info.NormalAttempt
	OnChange           func(*info.NormalSwing) `json:"-"`
}

// Some characters use a separate counter while transformed. Never run an
// ability, a readiness check or an arbitrary graph to preview an input.
type normalPreview interface {
	LabNormalPreview() (next, total int)
}

func (c *CharWrapper) normalPreview() (int, int) {
	if r, ok := c.Character.(normalPreview); ok {
		return r.LabNormalPreview()
	}
	return max(1, c.Character.NextNormalCounter()), c.NormalHitNum
}

func (c *CharWrapper) BeginNormal(frame int) *info.NormalAttempt {
	next, total := c.normalPreview()
	a := &info.NormalAttempt{Clock: c.f, Swing: &info.NormalSwing{Frame: frame, Index: next, Max: total}}
	c.LabOrigin = a
	return a
}

func (c *CharWrapper) CommitNormal(a *info.NormalAttempt) {
	h := c.LabNormals
	h.count++
	h.previous, h.last = h.last, a
	h.next, h.total = c.normalPreview()
	if h.OnChange != nil {
		a.OnChange = h.OnChange
		a.OnChange(a.Swing)
	}
}

// Reset is a change in the actual next normal, not every action which
// calls ResetNormalCounter. E.g. Itto can restore his counter after a dash.
func (c *CharWrapper) ObserveCombo(frame int, reason string) {
	h := c.LabNormals
	if h == nil || h.last == nil {
		return
	}
	next, total := c.normalPreview()
	if h.next > 1 && next == 1 {
		if reason == "timeout" && h.total > 0 && total != h.total {
			reason = "stance"
		}
		h.last.Reset(frame, reason)
	}
	h.next, h.total = next, total
}

func (c *CharWrapper) NormalState(recovery int) *info.NormalState {
	h := c.LabNormals
	if h == nil {
		return nil
	}
	next, total := c.normalPreview()
	state := &info.NormalState{Next: next, Max: total, Recovery: max(0, recovery), Count: h.count}
	if h.last != nil {
		state.Last = h.last.Swing
	}
	if h.previous != nil {
		state.Previous = h.previous.Swing
	}
	return state
}

// BindNormal preserves the launch context across hitlag-delayed character
// tasks and regular frame tasks. Do not associate pulses by actor + current
// animation. That would credit summons and older arrows to the newest input.
func (c *CharWrapper) BindNormal(f func()) func() {
	origin := c.LabOrigin
	if origin == nil {
		return f
	}
	return func() {
		prior := c.LabOrigin
		c.LabOrigin = origin
		defer func() { c.LabOrigin = prior }()
		f()
	}
}
