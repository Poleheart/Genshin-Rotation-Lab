package combat

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// PullWeight reports the horizontal motion model's effective mass. A zero
// value is a fixed target. Explicit teleports are independent of this field.
func PullWeight(t info.Target) int {
	switch x := t.(type) {
	case interface{ PullWeight() int }:
		return x.PullWeight()
	case info.Gadget:
		switch x.GadgetTyp() {
		case info.GadgetTypDendroCore, info.GadgetTypBaronBunny, info.GadgetTypGuoba:
			return 50
		}
	}
	return 0
}

// VortexWeight lets a movable body opt out of a storm eye without
// losing its ordinary response to local displacement skills.
func VortexWeight(t info.Target) int {
	if q, ok := t.(interface{ VortexImmune() bool }); ok && q.VortexImmune() {
		return 0
	}
	return PullWeight(t)
}

// PullToward moves one live, movable object by at most step metres. Graphs
// choose the members and compute the step; the solver never advances time.
func (h *Handler) PullToward(t info.Target, center info.Point, step float64) bool {
	if !(step > 0 && step <= 10000) || !(math.Abs(center.X) <= 10000 && math.Abs(center.Y) <= 10000) ||
		t == nil || !t.IsAlive() || PullWeight(t) <= 0 {
		return false
	}
	if target, ok := t.(interface{ Petrified() bool }); ok && target.Petrified() {
		return false
	}
	from := t.Pos()
	d := center.Distance(from)
	if !(d > 1e-9) {
		return false
	}
	next := center
	if step < d {
		next = from.Add(center.Sub(from).Scale(step / d))
	}
	for i, e := range h.enemies {
		if t == e {
			return h.SetEnemyPos(i, next)
		}
	}
	for _, g := range h.gadgets {
		if t == g {
			t.SetPos(next)
			h.RefreshFields()
			h.Events.Emit(event.OnTargetMoved, t)
			return true
		}
	}
	return false
}
