// RotationLab extension. AGPL-3.0-or-later.
package blueprint

import "math"

// Only the first normal owns display metadata. Some stances have a separate
// counter or reuse one physical slot for every press (e.g. a four-input chain).
func (a *customActor) normalHints() nodeInputs {
	o := a.graphs["attack1"]
	if o == nil || o.port == nil || o.spec == nil || o.spec.Motion == nil {
		return nil
	}
	return o.spec.Motion.Inputs
}

func (a *customActor) LabNormalPreview() (int, int) {
	next, total := a.NormalCounter+1, a.NormalHitNum
	in := a.normalHints()
	if len(in) == 0 {
		return next, total
	}
	o := a.graphs["attack1"]
	if n := o.normalHint(in, "hintCount", 6); n > 0 {
		total = n
	}
	if n := o.normalHint(in, "hintNormal", total); n > 0 {
		return n, total
	}
	// The same floor is applied by normalIndex at cast time. A legacy
	// connection that needs per-cast parameters cannot be read in advance.
	next = max(next, o.normalHint(in, "minimumNormal", min(total, a.NormalHitNum)))
	if next > total {
		next = 1
	}
	return next, total
}

func (o *abilityOverride) normalHint(in nodeInputs, key string, limit int) int {
	e, ok := in[key]
	if !ok || (key == "minimumNormal" && !validNormalHint(e)) {
		return 0
	}
	v := o.readNormalHint(e)
	if v >= 1 && v <= float64(limit) && v == math.Trunc(v) {
		return int(v)
	}
	return 0
}

// The UI samples this every frame, including on units with no active cast.
// Do not call eval, evaluate event data, sample RNG or emit trace events.
// Use numeric leaves with explicit passive readers and pure arithmetic only.
func hintLeaf(e Expr) bool {
	switch e.Query {
	case "variable", "status", "hasStatus", "active", "cons", "frame":
		return true
	case "actor":
		switch e.Key {
		case "nightActive", "nightPoints", "nightLimit", "normalIndex", "normalState", "burstState", "ownerDashing", "ownerCastingSkill", "ownerCastingBurst":
			return true
		}
	}
	return false
}

func validNormalHint(e Expr) bool {
	if e.Source != nil || e.Lookup != nil || e.ReadMod != nil || e.Pending != "" || e.Pieces || e.Mounted != "" || e.Refine != nil || e.RefinePlus != nil || len(e.Curve) > 0 {
		return false
	}
	if e.Query != "" {
		return hintLeaf(e)
	}
	if e.Const != nil || e.Frame || e.Stack != "" {
		return true
	}
	if e.Op != "" && arity[e.Op] == 0 {
		return false
	}
	for _, set := range [][]Expr{e.Args, e.Add, e.Mul, e.Min, e.Max} {
		if len(set) == 0 {
			continue
		}
		for _, child := range set {
			if !validNormalHint(child) {
				return false
			}
		}
		return true
	}
	return false
}

func (o *abilityOverride) readNormalHint(e Expr) float64 {
	switch {
	case hintLeaf(e):
		// Build a fresh leaf to keep any unrelated expression fields inert.
		return o.evalValue(Expr{Query: e.Query, Key: e.Key})
	case e.Query != "":
		return math.NaN()
	case e.Frame:
		return float64(o.c.F)
	case e.Stack != "":
		return o.number(e.Stack)
	case e.Op != "":
		if arity[e.Op] == 0 {
			return math.NaN()
		}
		return apply(e, o.readNormalHint)
	case e.Const != nil:
		return *e.Const
	}
	for _, set := range [][]Expr{e.Add, e.Mul, e.Min, e.Max} {
		if len(set) == 0 {
			continue
		}
		value := o.readNormalHint(set[0])
		for _, sub := range set[1:] {
			v := o.readNormalHint(sub)
			switch {
			case len(e.Add) > 0:
				value += v
			case len(e.Mul) > 0:
				value *= v
			case len(e.Min) > 0:
				value = min(value, v)
			case len(e.Max) > 0:
				value = max(value, v)
			}
		}
		return value
	}
	return math.NaN()
}
