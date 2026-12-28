package blueprint

import (
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

// Members can inspect each other's identity as soon as their Init begins.
// Project only unconditional declarations and pure profile predicates at
// construction. The actual graph (including all effects, hooks and trace
// output) still executes once, during Init. Never preview a live query.
func (a *customActor) declareTeamTraits() {
	for _, slot := range a.def.traitKeys() {
		g := a.def.Traits[slot]
		if g == nil || !a.enabled(slot) {
			continue
		}
		for _, rule := range g.Rules {
			if rule.Event != "init" {
				continue
			}
			if ok, known := a.profileTest(rule.While); known && ok {
				a.declareFlags(rule.Do)
			}
		}
	}
}

func (a *customActor) declareFlags(steps []CharAction) {
	for _, step := range steps {
		switch step.Type {
		case "command":
			if c := step.Command; c != nil && c.Op == "flag" {
				declareTeamFlag(a.CharWrapper, c.Key)
			}
		case "branch":
			if pass, known := a.profileTest(step.Test); known {
				if pass {
					a.declareFlags(step.Then)
				} else {
					a.declareFlags(step.Else)
				}
			}
		}
	}
}

// Named traits do not enable any built-in mechanics. Other graphs can only
// test membership. Keep the namespace separate from game flags and statuses.
func validPartyTrait(name string) bool {
	return name != "" && len(name) <= 144 && strings.TrimSpace(name) == name && !strings.ContainsAny(name, "\r\n\x00")
}

func isTraitFlag(key string) bool {
	name, found := strings.CutPrefix(key, "trait.")
	return found && validPartyTrait(name)
}

func declareTeamFlag(w *character.CharWrapper, key string) {
	switch key {
	case "moonsign":
		w.Moonsign = 1
	case "hexerei":
		w.IsHexerei = true
	case "arkhe":
		w.HasArkhe = true
	default:
		if isTraitFlag(key) {
			if w.BlueprintTraits == nil {
				w.BlueprintTraits = map[string]bool{}
			}
			w.BlueprintTraits[strings.TrimPrefix(key, "trait.")] = true
		}
	}
}

func (a *customActor) profileTest(conditions []VarCond) (pass, known bool) {
	known = true
	var read func(Expr) float64
	read = func(e Expr) float64 {
		switch e.Query {
		case "actor":
			if k, ok := strings.CutPrefix(e.Key, "hasStartArg."); ok {
				_, set := a.startArgs[k]
				return num(set)
			}
			if k, ok := strings.CutPrefix(e.Key, "startArg."); ok {
				return float64(a.startArgs[k])
			}
		case "cons":
			return float64(a.Base.Cons)
		case "":
			if e.Op != "" && arity[e.Op] > 0 {
				return apply(e, read)
			}
			if e.Const != nil {
				return *e.Const
			}
		}
		known = false
		return 0
	}
	for _, c := range conditions {
		if c.Predicate == nil || c.Var != "" || c.AtLeast != nil || c.Below != nil || c.Eq != nil || c.AtLeastVar != "" || c.BelowVar != "" {
			return false, false
		}
		if read(*c.Predicate) == 0 {
			return false, known
		}
	}
	return true, known
}
