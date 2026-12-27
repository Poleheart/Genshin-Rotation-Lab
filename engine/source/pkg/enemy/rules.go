package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

func directCategory(a *info.AttackEvent, group float64) (string, string) {
	h := a.Info
	switch {
	case h.SourceIsSim:
		return "simulation", "sim"
	case h.AttackTag.IsDirect():
		return "reaction.direct", "reaction"
	case h.AttackTag.IsReaction():
		return "reaction.transform", "reaction"
	case h.Amped:
		return "reaction.amplified", "amplified"
	case h.Catalyzed:
		return "reaction.catalyzed", "catalyzed"
	case a.Reacted:
		return "reaction.other", "reaction"
	case group <= 0:
		return "suppressed", "suppressed"
	}
	switch h.AttackTag {
	case attacks.AttackTagNone:
		return "untagged", "none"
	case attacks.AttackTagNormal:
		return rules.Direct, "normal"
	case attacks.AttackTagExtra:
		return rules.Direct, "charge"
	case attacks.AttackTagPlunge:
		return rules.Direct, "plunge"
	case attacks.AttackTagElementalArt, attacks.AttackTagElementalArtHold:
		return rules.Direct, "skill"
	case attacks.AttackTagElementalBurst:
		return rules.Direct, "burst"
	case attacks.AttackTagWeaponSkill:
		return rules.Direct, "weapon"
	case attacks.AttackTagRelicSkill:
		return rules.Direct, "artifact"
	}
	return "unsupported", "unknown"
}

func ruleContext(a *info.AttackEvent) {
	r := a.Rule
	r.AttackID, r.ContactID, r.CastID = a.ModAttack, a.ModContact, a.ModCast
	r.Ability = a.Info.Abil
	r.TagID = int(a.Info.AttackTag)
	r.Element = a.ElementID()
	r.DamageSource = int(a.Info.DamageSrc)
	r.SourceFrame = a.SourceFrame
	r.ExtraTags = r.ExtraTags[:0]
	for _, v := range a.Info.AdditionalTags {
		r.ExtraTags = append(r.ExtraTags, int(v))
	}
	if a.Pattern.Shape != nil {
		p := a.Pattern.Shape.Pos()
		r.OriginX = p.X
		r.OriginY = p.Y
	}
}
func (e *Enemy) ruleHeader(a *info.AttackEvent, kind string, dmg float64, crit bool) {
	r := a.Rule
	ruleContext(a)
	r.Kind = kind
	r.Element = a.ElementID()
	r.SnapshotFrame = a.Snapshot.SourceFrame
	r.SourceFrame = a.SourceFrame
	r.TagID = int(a.Info.AttackTag)
	r.HasHP = e.HasHealthPool()
	r.Native = map[string]float64{"final": dmg, "crit": binary(crit)}
}

func binary(v bool) float64 {
	if v {
		return 1
	}
	return 0
}

// Values below come from the current native request. Never ask a modifier
// for its value twice and never draw a second critical hit sample.
func (e *Enemy) ruleDamage(a *info.AttackEvent, damage float64, crit bool, scaling, base, bonus, ele, res, adj, defFactor, resFactor, before, after, group, roll, rawRate float64) (float64, bool) {
	r := a.Rule
	kind, tag := directCategory(a, group)
	e.ruleHeader(a, kind, damage, crit)
	r.Tag = tag
	if r.Kind != rules.Direct {
		return damage, crit
	}
	ai := &a.Info
	st := &a.Snapshot.Stats
	r.UseLaunch(a.ModLaunch)
	r.Scaling = "atk"
	if ai.UseHP {
		r.Scaling = "hp"
	} else if ai.UseDef {
		r.Scaling = "def"
	} else if ai.UseEM {
		r.Scaling = "em"
	}
	r.Inputs = map[string]float64{
		"scaling": scaling, "talent": ai.Mult, "baseBonus": ai.BaseDmgBonus, "flat": ai.FlatDmg,
		"dmgBonus": bonus, "elementBonus": ele, "universalBonus": st[attributes.DmgP],
		"actorLevel": float64(a.Snapshot.CharLvl), "targetLevel": float64(e.Level), "defAdj": adj, "ignoreDef": ai.IgnoreDefPercent,
		"resistance": res, "critRate": rawRate, "critDamage": st[attributes.CD], "weakPoint": binary(ai.HitWeakPoint),
		"roll": roll, "nativeCrit": binary(crit), "group": group, "elevation": ai.Elevation,
		"atk": st.TotalATK(), "def": st.TotalDEF(), "em": st[attributes.EM], "hp": st.MaxHP(),
		"frame": float64(r.Frame), "hit": float64(r.Hit), "actor": float64(r.Actor), "target": float64(r.Target),
		"sourceFrame": float64(r.SourceFrame), "tag": float64(r.TagID), "element": float64(ai.Element),
	}
	if c := a.ElementRule; c != nil && c.Custom != "" {
		r.Inputs["element"] = float64(e.Core.Elements.ElementCode(c.Custom))
	}
	if ai.HitWeakPoint {
		delete(r.Inputs, "roll")
	}
	r.Native = map[string]float64{
		"talent": ai.Mult, "scaled": ai.Mult * scaling * (1 + ai.BaseDmgBonus), "flat": ai.FlatDmg, "base": base,
		"bonus": bonus, "boosted": base * (1 + bonus), "defense": defFactor, "resist": resFactor, "preCrit": before,
		"crit": binary(crit), "postCrit": after, "native": damage, "final": damage,
	}
	other := ai.FlatDmg
	for _, x := range r.Contributions {
		if x.Included && x.Port == "extra" {
			other -= x.Value
		}
	}
	if other != 0 {
		r.Contributions = append(r.Contributions, rules.Contribution{Port: "extra", Unit: rules.Amount, Value: other, Source: "native.flat", Mount: "native", Included: true, Actor: r.Actor, Owner: r.Actor, Target: r.Target})
	}
	if err := e.Core.Rules.Calculate(r); err != nil && e.Core.GraphErr == nil {
		e.Core.GraphErr = err
	}
	if r.Applied {
		return r.Preview.Value, r.Preview.Crit
	}
	return damage, crit
}
