package enemy

import (
	"fmt"
	"math"
)

// Counters and timers are per boss and epoch. A form id, a tag and a
// counter key are stable identifiers. Changing a display label has no effect.
func validatePhaseEntry(e PhaseEvent) error {
	timed := e.On == "clock" || e.On == "unitClock"
	tagged := e.On == "arrival" || e.On == "defeat" || e.On == "unitClock"
	if e.Form < 0 || e.Form > 9999 || e.On == "start" && e.Form != 0 || e.Tag != "" && (!tagged || !validPhaseName(e.Tag)) {
		return fmt.Errorf("敌人入口 %s 形态或增援标签无效", e.Node)
	}
	if timed {
		if !phaseBound(e.At, 1, 10800) || math.Trunc(e.At) != e.At || e.Every < 0 || e.Every > 10800 {
			return fmt.Errorf("敌人入口 %s 首次帧或间隔无效", e.Node)
		}
	} else if e.Every != 0 || e.At != 0 && e.On != "frame" && e.On != "cross" {
		return fmt.Errorf("敌人入口 %s 携带多余时间参数", e.Node)
	}
	return nil
}
func newPhaseOp(op string) bool {
	switch op {
	case "form", "set", "add", "spawn", "taken", "permit", "strike", "split", "control", "unmark":
		return true
	}
	return false
}

type bound struct {
	low, high float64
	integer   bool
}

func (v bound) accept(x float64) bool {
	return phaseBound(x, v.low, v.high) && (!v.integer || math.Trunc(x) == x)
}

var phaseFields = map[string]map[string]bound{
	"form":    {"value": {1, 9999, true}},
	"set":     {"value": {-phaseLimit, phaseLimit, false}},
	"add":     {"value": {-phaseLimit, phaseLimit, false}},
	"taken":   {"value": {-1, 10000, false}},
	"spawn":   {"value": {1, phaseLimit, false}, "x": {-100, 100, false}, "y": {-100, 100, false}, "count": {1, 4, true}, "limit": {1, 4, true}},
	"permit":  {"value": {1, 10800, true}, "count": {1, 4, true}, "rate": {0, 1, false}},
	"unmark":  {},
	"strike":  {"value": {0, phaseLimit, false}, "count": {1, 4, true}},
	"split":   {"value": {0, phaseLimit, false}},
	"control": {"value": {0, 10800, true}, "count": {0, phaseLimit, true}},
}

func (a PhaseAction) fields() map[string]*PhaseValue {
	return map[string]*PhaseValue{"value": a.Value, "x": a.X, "y": a.Y, "count": a.Count, "limit": a.Limit, "rate": a.Rate}
}
func checkPhaseOp(a PhaseAction, budget *int) error {
	name := a.Op == "form" || a.Op == "spawn" || a.Op == "permit" || a.Op == "strike" || a.Op == "split" || a.Op == "control"
	key := a.Op == "set" || a.Op == "add" || a.Op == "spawn"
	if (name && !validPhaseName(a.Name)) || (!name && a.Name != "") || (key && !validPhaseName(a.Key)) || (!key && a.Key != "") {
		return fmt.Errorf("敌人动作 %s 的名称、计数器或标签无效", a.Node)
	}
	for _, id := range []string{"value", "x", "y", "count", "limit", "rate"} {
		v := a.fields()[id]
		lim, required := phaseFields[a.Op][id]
		if required != (v != nil) || v != nil && (!v.check(0, budget) || v.Op == "literal" && !lim.accept(v.Value)) {
			return fmt.Errorf("敌人动作 %s 的 %s 参数无效", a.Node, id)
		}
	}
	return nil
}
