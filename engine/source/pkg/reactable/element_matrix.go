package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

func (r *Reactable) reactWithRules(a *info.AttackEvent) {
	c, s := a.ElementRule, r.core.Elements
	if c.Resolved {
		return
	}
	c.Resolved = true
	if c.Custom != "" {
		if !r.allowExtra(a) {
			return
		}
	} else if book := s.Original(); book != nil {
		if def := book.Attachment(a.Info.Element.String()); def.Program != nil {
			admission, ok := r.admitOriginal(a, def, stockMods[def.ID])
			if !ok {
				c.Blocked = true
				a.Info.Durability = 0
				return
			}
			c.Admission = admission
		}
	}
	r.emitEvent(event.OnElementApplied, r.self, a)
	if s.Mode == "local" && s.MatrixFirst && r.matchElements(a) {
		return
	}
	if c.Custom == "" && r.runNativeMatch(a) {
		return
	}
	if s.Mode == "local" && !s.MatrixFirst && r.matchElements(a) {
		return
	}
	if s.Debug {
		row := c.Row(r.core.F, "unmatched")
		row.Incoming = float64(a.Info.Durability) / 25
		s.Emit(row)
	}
}

func (r *Reactable) runNativeMatch(a *info.AttackEvent) bool {
	s, c := r.core.Elements, a.ElementRule
	old := a.Info.Durability
	var gauges [info.ReactionModKeyEnd]info.Durability
	if s.Debug {
		for i := range info.ReactionModKeyEnd {
			gauges[i] = r.GetAuraDurability(i)
		}
	}
	// Only the selected local book takes over dispatch. A read-only
	// comparison always runs the original handler once.
	original := s.Original()
	accepted := false
	if original != nil {
		accepted = r.runOriginal(a, original, a.Info.Element.String())
	} else {
		r.reactNative(a)
	}
	used := a.Reacted || a.Info.Catalyzed || a.Info.Amped || a.Info.Durability != old
	if s.Debug {
		rec := c.Row(r.core.F, "nativeMatch")
		rec.Incoming, rec.Applied = float64(old)/25, used
		if a.Info.Catalyzed {
			rec.Reaction = string(a.Info.CatalyzedType)
		}
		if a.Info.Amped {
			rec.Reaction = string(a.Info.AmpType)
		}
		if used && original == nil {
			s.Emit(rec)
		}
		for i, x := range gauges {
			if y := r.GetAuraDurability(info.ReactionModKey(i)); y != x {
				rec.Kind = "nativeGauge"
				rec.Aura = info.ReactionModKey(i).String()
				rec.Before, rec.After, rec.Spent = float64(x)/25, float64(y)/25, float64(max(x-y, 0))/25
				s.Emit(rec)
			}
		}
	}
	return used || accepted
}

func (r *Reactable) matchElements(a *info.AttackEvent) bool {
	s, c, f := r.core.Elements, a.ElementRule, r.core.F
	if a.Info.Durability < info.ZeroDur || a.Reacted || a.Info.Amped || a.Info.Catalyzed || a.Info.AttackTag.IsReaction() {
		return false
	}
	for _, rule := range s.Candidates(c.ID()) {
		existing, owner := r.elementAura(rule.Aura)
		rec := c.Row(f, "candidate")
		rec.Reaction, rec.Path, rec.Aura, rec.Reverse = rule.ID, rule.Path, rule.Aura, rule.Reversed
		rec.Incoming, rec.Before, rec.After, rec.Owner = float64(a.Info.Durability)/25, existing, existing, owner
		if existing <= 0 {
			if s.Detail {
				rec.Reason = "noAura"
				s.Emit(rec)
			}
			continue
		}
		if c.Only && (rule.Path == rules.Amplify || rule.Path == rules.AddBase) {
			rec.Reason = "noDamage"
			s.Emit(rec)
			continue
		}
		in := r.applicationInputs(a, existing, 0)
		in["aura"], in["owner"], in["reverse"] = float64(s.ElementCode(rule.Aura)), float64(owner), 0
		if rule.Reversed {
			in["reverse"] = 1
		}
		v := s.Compute(rule.Program, in, &rec)
		if s.Err() != nil {
			return true
		}
		if !v.Allowed {
			rec.Reason = "gate"
			s.Emit(rec)
			continue
		}
		if !s.Claim(f, rule.ID) {
			return true
		}
		c.Reaction, c.Path = rule.ID, rule.Path
		a.Reacted = true
		rec.Applied, rec.Kind, rec.Spent = true, "reaction", min(existing, v.Aux)
		if rec.Spent > 0 {
			r.consumeAura(rule.Aura, rec.Spent)
		}
		rec.After, _ = r.elementAura(rule.Aura)
		switch rule.Path {
		case rules.Amplify:
			a.Info.Amped, a.Info.AmpType, a.Info.AmpMult = true, info.ReactionType(rule.ID), v.Value
		case rules.AddBase:
			a.Info.Catalyzed, a.Info.CatalyzedType = true, info.ReactionType(rule.ID)
			a.Info.FlatDmg += v.Value
		case rules.Product, rules.Strike:
			rec.Due = f + rule.Delay
		}
		s.Emit(rec)
		r.emitEvent(event.OnRuleReaction, r.self, a, rule.Aura)
		if rule.Path == rules.Product || rule.Path == rules.Strike {
			r.enqueueElement(a, rule, v.Value)
		}
		return true
	}
	return false
}

func elementGeneration(target info.Target) int {
	if v, ok := target.(interface{ ElementGeneration() int }); ok {
		return v.ElementGeneration()
	}
	return 0
}

func (r *Reactable) enqueueElement(a *info.AttackEvent, rule rules.ReactionRule, value float64) {
	core, self, parent := r.core, r.self, a.ElementRule
	s, key, life, frame := core.Elements, self.Key(), elementGeneration(self), core.F
	level := a.Snapshot.CharLvl
	if level < 1 {
		level = 1
		if parent.Actor >= 0 && parent.Actor < len(core.Player.Chars()) {
			level = core.Player.ByIndex(parent.Actor).Base.Level
		}
	}
	if s.Debug {
		rec := parent.Row(frame, "spawn")
		rec.Due, rec.Value, rec.Element = frame+rule.Delay, value, rule.Damage
		s.Emit(rec)
	}
	// Same-frame strikes use the task queue. They never call the matcher
	// recursively. Delayed products are bound to this instance, not its key's
	// successor. Value, triggering actor and origin frame are launch snapshots.
	core.Tasks.Add(func() {
		if !s.Claim(core.F, rule.ID) {
			return
		}
		if !self.IsAlive() || self.Key() != key || elementGeneration(self) != life {
			rec := parent.Row(core.F, "cancel")
			rec.Reason, rec.Element, rec.Due = "targetGone", rule.Damage, frame+rule.Delay
			s.Emit(rec)
			return
		}
		h := info.AttackInfo{ActorIndex: parent.Actor, Abil: rule.Name, AttackTag: attacks.AttackTagNoneStat, FlatDmg: value, IgnoreDefPercent: 1, IgnoreInfusion: true, NoImpulse: true}
		child := s.NewContact(parent.Actor, int(key), frame, rule.Name, rule.Damage, false)
		child.Request, child.Parent, child.Reaction, child.Path = true, parent.Hit, rule.ID, rule.Path
		if s.Element(rule.Damage) != nil {
			child.Custom = rule.Damage
		} else {
			h.Element, _ = attributes.ElementString(rule.Damage)
		}
		attack := info.AttackEvent{Info: h, ElementRule: child, SourceFrame: frame, Snapshot: info.Snapshot{CharLvl: level, SourceFrame: frame},
			Pattern: combat.NewSingleTargetHit(key), Order: []info.Target{self}}
		attack.Pattern.SkipTargets[info.TargettableGadget] = true
		rec := child.Row(core.F, "detonate")
		rec.Value = value
		rec.Due = frame + rule.Delay
		s.Emit(rec)
		core.Combat.ApplyAttack(&attack)
	}, rule.Delay)
}
