package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// This is the target copy of the attack. Never alter the shared launch, a
// sibling target, a character's element, or the enum used by native stats.
func (e *Enemy) beginElement(a *info.AttackEvent, only bool) {
	s := e.Core.Elements
	if s == nil {
		return
	}
	h := &a.Info
	if a.ElementRule != nil && a.ElementRule.Request {
		if s.Debug {
			s.Emit(a.ElementRule.Row(e.Core.F, "hit"))
		}
		return
	}
	if h.SourceIsSim || h.FromEnemy || h.ActorIndex < 0 {
		return
	}
	from := h.Element.String()
	c := s.NewContact(h.ActorIndex, int(e.Key()), a.SourceFrame, h.Abil, from, only)
	a.ElementRule = c
	if h.AttackTag.IsReaction() {
		c.Object = int(h.DamageSrc)
	}
	if r := s.Route(h.ActorIndex+1, from, int(h.AttackTag), h.Abil); r != nil {
		c.Custom = r.To
		h.Element = attributes.NoElement
		if r.Gauge > 0 {
			h.Durability = info.Durability(r.Gauge * 25)
		}
	}
	if s.Debug {
		rec := c.Row(e.Core.F, "hit")
		rec.Incoming = float64(h.Durability) / 25
		s.Emit(rec)
	}
}

func (e *Enemy) elementBlocked(a *info.AttackEvent, incoming info.Durability) {
	s := e.Core.Elements
	if s == nil || !s.Debug || a.ElementRule == nil {
		return
	}
	rec := a.ElementRule.Row(e.Core.F, "blocked")
	rec.Reason = "icd"
	rec.Incoming = float64(incoming) / 25
	s.Emit(rec)
}

func (e *Enemy) elementResistance(a *info.AttackEvent, evt glog.Event) float64 {
	if c := a.ElementRule; c != nil && c.Custom != "" {
		// A custom element owns its resistance. Never borrow the original
		// element's bonus, shred, absorption or aura tracker.
		res := e.Core.Elements.Element(c.Custom).Resistance
		if e.Core.Flags.LogDebug {
			evt.Write("element_resistance", res)
		}
		return res
	}
	return e.resist(&a.Info, evt)
}

func (e *Enemy) elementSettle(a *info.AttackEvent, x float64) {
	s := e.Core.Elements
	if s == nil || !s.Debug || a.ElementRule == nil {
		return
	}
	rec := a.ElementRule.Row(e.Core.F, "settle")
	rec.Value = x
	rec.Applied = true
	s.Emit(rec)
}

func (e *Enemy) ElementGeneration() int {
	if e.phase != nil {
		return e.phase.generation
	}
	return 0
}

// Unmodified regular hits remain eligible for direct graphs. An independent
// reaction request is already resolved by its formula and cannot crit.
func elementReactionRequest(a *info.AttackEvent) bool {
	return a.ElementRule != nil && a.ElementRule.Request
}

func (e *Enemy) elementReactionMultiplier(a *info.AttackEvent, em, reactBonus, mult float64) float64 {
	s := e.Core.Elements
	if s == nil || s.NativeStep(rules.NativeAmplify) == nil {
		return mult
	}
	return e.Core.ElementFormula(rules.NativeAmplify, a.Info, a.ElementRule, int(e.Key()), a.Snapshot.CharLvl, em, reactBonus, a.Info.AmpMult, 0, mult)
}
