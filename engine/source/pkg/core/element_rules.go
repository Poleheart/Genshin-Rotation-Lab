package core

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// ElementInputs snapshots only the values available to all reaction stages.
// Matrix slots use one-based party positions. Target is the stable combat key.
func (c *Core) ElementInputs(ai info.AttackInfo, target, lvl int, em float64, element string) map[string]float64 {
	return map[string]float64{
		"frame": float64(c.F), "actor": float64(ai.ActorIndex + 1), "target": float64(target),
		"tag": float64(ai.AttackTag), "actorLevel": float64(lvl), "em": em,
		"element": float64(c.Elements.ElementCode(element)), "levelBase": combat.CalcReactionBaseDmg(lvl),
	}
}

// No additional stat, modifier or chance query occurs in a formula preview.
// The target of a transformative calculation is its origin (e.g. a core),
// before the area request is distributed to the actual hit targets.
func (c *Core) ElementFormula(path string, ai info.AttackInfo, contact *rules.ElementContact, target, lvl int, em, bonus, mult, scaling, native float64) float64 {
	v, _ := c.EvaluateElementFormula(path, ai, contact, target, lvl, em, bonus, mult, scaling, native)
	return v
}

// The applied flag lets direct damage report the effective multiplier and
// keep the original breakdown when the graph declined the current hit.
func (c *Core) EvaluateElementFormula(path string, ai info.AttackInfo, contact *rules.ElementContact, target, lvl int, em, bonus, mult, scaling, native float64) (float64, bool) {
	s := c.Elements
	if s == nil || s.NativeStep(path) == nil {
		return native, false
	}
	element := ai.Element.String()
	in := c.ElementInputs(ai, target, lvl, em, element)
	in["reactBonus"] = bonus
	switch path {
	case rules.NativeDirect:
		in["scaling"], in["talent"], in["multiplier"], in["baseBonus"], in["flat"] = scaling, ai.Mult, mult, ai.BaseDmgBonus, ai.FlatDmg
	case rules.NativeSpecial:
		in["multiplier"], in["baseBonus"], in["flat"], in["elevation"] = mult, ai.BaseDmgBonus, ai.FlatDmg, ai.Elevation
	case rules.NativeAmplify:
		in["multiplier"] = mult
	}
	rec := rules.ElementRecord{Frame: c.F, SourceFrame: c.F, Actor: ai.ActorIndex, Target: target, Ability: ai.Abil, Element: element}
	if contact != nil {
		rec = contact.Row(c.F, "native")
	}
	rec.Kind, rec.Path = "native", path
	if path == rules.NativeTransform || path == rules.NativeSpecial {
		rec.Object = int(ai.DamageSrc)
	}
	rec.Reaction = string(ai.AmpType)
	if ai.Catalyzed {
		rec.Reaction = string(ai.CatalyzedType)
	}
	return s.NativeValue(rec, in, native)
}

// TransformDamage evaluates once at the native damage origin. The caller
// retains the per-reaction multiplier, AoE, delay and ICD.
func (c *Core) TransformDamage(char *character.CharWrapper, ai info.AttackInfo, em float64, origin info.TargetKey) (float64, info.Snapshot) {
	lvl := char.Base.Level
	if c.Elements == nil || c.Elements.NativeStep(rules.NativeTransform) == nil {
		return combat.CalcReactionDmg(lvl, char, ai, em)
	}
	bonus := char.ReactBonus(ai)
	value, snap := combat.ReactionSnapshot(lvl, bonus, em)
	return c.ElementFormula(rules.NativeTransform, ai, nil, int(origin), lvl, em, bonus, 0, 0, value), snap
}

func (c *Core) SpecialReactionDamage(lvl int, bonus float64, ai info.AttackInfo, em float64, origin info.TargetKey) float64 {
	native := combat.CalcSpecialReactionDmg(lvl, bonus, ai, em)
	if c.Elements == nil || c.Elements.NativeStep(rules.NativeSpecial) == nil {
		return native
	}
	mult := combat.SpecialReactionMultiplier(ai.AttackTag)
	if s := c.Elements; s.Original() != nil {
		switch ai.AttackTag {
		case attacks.AttackTagReactionLunarCharge:
			mult = s.Param("cloud", "reaction", mult)
		case attacks.AttackTagReactionLunarCrystallize:
			mult = s.Param("moondrift", "reaction", mult)
		case attacks.AttackTagReactionStellarSwirl:
			mult = s.Param("vortex", "reaction", mult)
		}
	}
	return c.ElementFormula(rules.NativeSpecial, ai, nil, int(origin), lvl, em, bonus, mult, 0, native)
}
