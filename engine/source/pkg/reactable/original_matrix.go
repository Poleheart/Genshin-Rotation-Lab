package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

var stockMods = map[string]info.ReactionModKey{
	"hydro": info.ReactionModKeyHydro, "pyro": info.ReactionModKeyPyro, "dendro": info.ReactionModKeyDendro,
	"cryo": info.ReactionModKeyCryo, "electro": info.ReactionModKeyElectro, "frozen": info.ReactionModKeyFrozen,
	"quicken": info.ReactionModKeyQuicken, "burning": info.ReactionModKeyBurning, "fuel": info.ReactionModKeyBurningFuel,
}

var conversions = map[string]string{
	"superconduct": StellarConductEnableKey, "stellar-conduct": StellarConductEnableKey,
	"electrocharged": LunarChargeEnableKey, "lunarcharged": LunarChargeEnableKey,
	"bloom": LunarBloomEnableKey, "lunarbloom": LunarBloomEnableKey,
	"crystallize-hydro": LunarCrystallizeEnableKey, "lunarcrystallize": LunarCrystallizeEnableKey,
	"swirl-cryo": StellarSwirlEnableKey, "stellar-swirl": StellarSwirlEnableKey,
}

// Admission precedes OnElementApplied, matrix selection and the immediate
// blueprint contact callback. The end-of-frame write reuses this decision.
func (r *Reactable) admitOriginal(a *info.AttackEvent, def rules.OriginalAttachment, mod info.ReactionModKey) (rules.OriginalAdmission, bool) {
	s := r.core.Elements
	in, rec := r.core.OriginalInputs(a, int(r.self.Key()), a.Info.Durability)
	before := r.GetAuraDurability(mod)
	rec.Kind, rec.Path, rec.Rule, rec.Aura = "permit", rules.OriginalApply, def.ID, def.ID
	rec.Before, rec.After = float64(before)/25, float64(before)/25
	in["aura"], in["existingRaw"], in["existing"] = float64(def.Code), float64(before), rec.Before
	v := s.Compute(def.Program, in, &rec)
	if !v.Allowed {
		rec.Kind, rec.Reason = "blocked", "gate"
	}
	s.Emit(rec)
	return rules.OriginalAdmission{Raw: float64(a.Info.Durability), Amount: v.Value, Decay: v.Aux}, v.Allowed
}

func (r *Reactable) attachOriginal(a *info.AttackEvent, mod info.ReactionModKey) bool {
	s := r.core.Elements
	def := s.Original().Attachment(mod.String())
	c := a.ElementRule
	var admission rules.OriginalAdmission
	if c != nil && c.Admission.Raw == float64(a.Info.Durability) && c.Admission.Amount > 0 {
		admission = c.Admission
	} else {
		// A standalone aura or a partial remainder has a different input.
		var ok bool
		admission, ok = r.admitOriginal(a, def, mod)
		if !ok {
			return false
		}
	}
	before := r.GetAuraDurability(mod)
	amount, length := info.Durability(admission.Amount), info.Durability(admission.Decay)
	if def.Policy == "refresh" {
		r.attachOverlapRefreshDuration(mod, amount, length, a.Info.ActorIndex)
	} else {
		r.attachOverlap(mod, amount, length, a.Info.ActorIndex)
	}
	if s.Debug {
		rec := rules.ElementRecord{Frame: r.core.F, Actor: a.Info.ActorIndex, Target: int(r.self.Key()), Ability: a.Info.Abil, SourceFrame: a.SourceFrame, Element: def.ID, From: def.ID}
		if c != nil {
			rec = c.Row(r.core.F, "attach")
		}
		rec.Kind, rec.Path, rec.Rule, rec.Aura = "attach", rules.OriginalApply, def.ID, def.ID
		rec.Before, rec.After = float64(before)/25, float64(r.GetAuraDurability(mod))/25
		rec.Incoming, rec.Value, rec.Owner, rec.Applied = admission.Raw/25, admission.Amount, rec.Actor+1, true
		s.Emit(rec)
	}
	return true
}

// OriginalImpact is scheduled before normal application and its ICD. Even
// physical attacks with zero incoming units can break a Frozen target.
func (r *Reactable) OriginalImpact(a *info.AttackEvent) bool {
	o := r.core.Elements.Original()
	if o == nil || a.ElementRule == nil {
		return false
	}
	r.runOriginal(a, o, "impact")
	return true
}

// A multi-aura hit can visit several rows. Re-sample after every mutation.
// The graph never mutates the target. Only admitted rows issue commands.
func (r *Reactable) runOriginal(a *info.AttackEvent, o *rules.OriginalPrograms, trigger string) bool {
	accepted := false
	for _, row := range o.Routes(trigger) {
		if r.evalOriginal(a, o, row) {
			accepted = true
		}
		if r.core.Elements.Err() != nil {
			break
		}
	}
	return accepted
}
func (r *Reactable) evalOriginal(a *info.AttackEvent, o *rules.OriginalPrograms, row *rules.OriginalRule) bool {
	s := r.core.Elements
	mod := stockMods[row.Aura]
	incoming := a.Info.Durability
	if row.Trigger == "quicken" {
		incoming = r.GetAuraDurability(info.ReactionModKeyQuicken)
	}
	before := r.GetAuraDurability(mod)
	in, rec := r.core.OriginalInputs(a, int(r.self.Key()), incoming)
	rec.Kind, rec.Rule, rec.Reaction, rec.Path, rec.Aura = "stockSkip", row.ID, row.Reaction, row.Formula.Steps[0].ID, row.Aura
	rec.Before, rec.After = float64(before)/25, float64(before)/25
	if row.Trigger == "quicken" {
		rec.Element = "quicken"
		in["element"] = float64(s.ElementCode(rec.Element))
	}
	if row.Disabled {
		if s.Detail {
			rec.Reason = "disabled"
			s.Emit(rec)
		}
		return false
	}
	in["aura"], in["existingRaw"], in["existing"] = float64(s.ElementCode(row.Aura)), float64(before), rec.Before
	for k, m := range stockMods {
		in[k] = float64(r.GetAuraDurability(m))
	}
	if flag := conversions[row.Reaction]; flag != "" {
		if _, ok := r.core.Flags.Custom[flag]; ok {
			in["converted"] = 1
		}
	}
	if r.crystallizeGCD == -1 || r.core.F >= r.crystallizeGCD {
		in["ready"] = 1
	}
	v := s.Compute(row.Program, in, &rec)
	if !v.Allowed {
		if s.Detail {
			rec.Reason = "gate"
			s.Emit(rec)
		}
		// The native crystal contact also checks burning during shard cooldown.
		if row.Trigger == "geo" && row.Aura == "pyro" && (before > info.ZeroDur || r.GetAuraDurability(info.ReactionModKeyBurning) > info.ZeroDur) {
			r.burningCheck()
		}
		return false
	}
	rec.Kind, rec.Applied, rec.Coefficient = "stock", true, v.Aux
	r.executeOriginal(a, o, row, mod, incoming, info.Durability(v.Value), v.Aux)
	rec.After = float64(r.GetAuraDurability(mod)) / 25
	rec.Spent = max(0, rec.Before-rec.After)
	s.Emit(rec)
	return true
}

// Refills only apply to normal attachable elements. The other aura IDs are
// deliberately absent, since a frozen or burning status has a different life.
func (r *Reactable) originalRefill(a *info.AttackEvent) {
	if a.Reacted {
		return
	}
	if a.Info.Element == attributes.Electro || a.Info.Element == attributes.Hydro {
		r.attachOriginal(a, stockMods[a.Info.Element.String()])
	}
}
