package blueprint

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

func (v *liveModifier) rejected(why string) (float64, bool) {
	if t := v.group.host.tape(); t != nil && t.Values() && v.slot.Source.Signature != nil {
		v.traceReason("filtered", 0, why)
	}
	return 0, false
}
func (v *liveModifier) nativeSample(a *info.AttackEvent, t info.Target) (float64, bool) {
	if !v.matchesAttack(a) {
		return 0, false
	}
	h := v.group.host
	defer h.port.selectingEffect(v.group.addr.target)()
	m := v.slot.Source
	if m.Signature != nil && m.Signature.Gate != nil && v.reading {
		bus(h.c).fail("修正 %s.%s 的适用条件回读了自身", v.group.addr.key, v.slot.ID)
		return 0, false
	}
	if a != nil {
		if len(m.Tags) > 0 || m.Signature == nil {
			match := false
			for _, tag := range m.Tags {
				if acceptsTag(tag, a.Info) {
					match = true
					break
				}
			}
			if !match {
				return v.rejected("本次攻击标签不符合")
			}
		}
		if p := h.port; p != nil && m.Signature != nil && (v.group.plan == nil || !v.group.plan.Provider) {
			old, item := p.msg, p.item
			defer func() { p.msg = old; p.item = item }()
			who := object{h: h.owner}
			p.item = who
			p.msg = &message{frame: h.c.F, owner: who, source: who, target: object{t: t}, attack: a}
		}
	}
	if !h.conditions(m.When, a) {
		return v.rejected("状态条件不符合")
	}
	if m.Signature != nil && m.Signature.Gate != nil {
		v.reading = true
		applies := h.eval(*m.Signature.Gate) != 0
		v.reading = false
		if !applies {
			return v.rejected("适用条件为假")
		}
	}
	amount := v.current()
	if math.IsNaN(amount) || math.IsInf(amount, 0) {
		bus(h.c).fail("修正 %s.%s 产生非法数值", v.group.addr.key, v.slot.ID)
		return 0, false
	}
	if h.tape() != nil && h.tape().Values() {
		v.trace("sample", amount)
	}
	return amount, true
}

// Install into exactly one native stage. A sampled stat must never be
// returned to the formula as a second, additive offer.
func (v *liveModifier) attachNative() {
	g := v.group
	in := g.host
	m := v.slot.Source
	if m.SetCount > in.setCount {
		return
	}
	m.Duration = 0
	if x := g.inline; x != nil {
		m.Hitlag = x.def.Hitlag
		m.Extra = m.Extra || x.def.Extra
		if x.until >= 0 {
			m.Duration = x.expiry() - in.clock(x.def)
		}
	} else if g.plan != nil {
		m.Hitlag = g.plan.Hitlag
		m.Extra = g.plan.Extra
		if g.until >= 0 {
			m.Duration = g.until - g.clock()
		}
	}
	b := base(m, v.nativeKey())
	b.LabTitle = v.slot.Caption
	stat := statFor(m.Stat)
	values := func(a *info.AttackEvent, t info.Target) []float64 {
		if stat < 0 {
			return nil
		}
		value, ok := v.nativeSample(a, t)
		if !ok {
			return nil
		}
		out := make([]float64, attributes.EndStatType)
		out[stat] = value
		return out
	}
	switch m.Kind {
	case "stat":
		in.owner.AddStatMod(character.StatMod{Base: b, AffectedStat: stat, Extra: m.Extra, Amount: func() []float64 { return values(nil, nil) }})
	case "attack":
		if m.Signature != nil && m.Signature.Step == rules.StepContributor {
			bus(in.c).listenContribution(v)
			return
		}
		in.owner.AddAttackMod(character.AttackMod{Base: b, Amount: func(a *info.AttackEvent, t info.Target) []float64 {
			if a == nil {
				return nil
			}
			if m.Signature != nil && m.Signature.Step == rules.StepFlat {
				// Native and custom direct formulas share this exact request.
				// No second contribution is offered to the rules collector.
				if amount, ok := v.nativeSample(a, t); ok {
					a.Info.FlatDmg += amount
					return []float64{}
				}
				return nil
			}
			return values(a, t)
		}})
	case "react":
		in.owner.AddReactBonusMod(character.ReactBonusMod{Base: b, Amount: func(ai info.AttackInfo) float64 { v, _ := v.nativeSample(&info.AttackEvent{Info: ai}, nil); return v }})
	case "poiseReduction":
		in.c.Player.AddPoiseMod(in.owner.Index(), fmt.Sprintf("bp.poise.%d", v.nativeID), func() float64 {
			if !v.alive() {
				return 0
			}
			amount, _ := v.nativeSample(nil, nil)
			return amount
		})
	case "cooldown":
		// The native queue samples once when a new recovery starts. A
		// later buff cannot shorten time already in the queue.
		in.owner.AddCooldownMod(character.CooldownMod{Base: b, Amount: func(a action.Action) float64 {
			if !v.alive() || a != action.ActionSkill && a != action.ActionBurst && a != action.ActionSpecialSkill || len(m.Tags) > 0 && !contains(m.Tags, a.String()) {
				return 0
			}
			amount, ok := v.nativeSample(nil, nil)
			if !ok {
				return 0
			}
			if amount < -1 || amount > 100 || math.IsNaN(amount) || math.IsInf(amount, 0) {
				bus(in.c).fail("动作冷却修正 %s 超出 −100%% 至 10000%% 的范围", v.slot.ID)
				return 0
			}
			return amount
		}})
	case "stamina":
		group := ""
		if m.Signature != nil {
			group = m.Signature.CostGroup
		}
		in.c.Player.AddGroupedStamPercentMod(in.owner.Index(), fmt.Sprintf("bp.stamina.%d", v.nativeID), group, -1, func(a action.Action) (float64, bool) {
			if !v.alive() {
				return 0, true
			}
			if a != action.ActionCharge && a != action.ActionDash || len(m.Tags) != 0 && !contains(m.Tags, a.String()) {
				return 0, false
			}
			amount, _ := v.nativeSample(nil, nil)
			return amount, false
		})
	case "shieldBonus":
		// Use the binding clock for refresh, cancellation and hitlag instead
		// of expiring a second time on the global frame.
		read := func() (float64, bool) {
			if !v.alive() {
				return 0, true
			}
			value, _ := v.nativeSample(nil, nil)
			return value, false
		}
		if x := g.inline; x != nil && x.def.ReplaceClaim && x.def.UniqueStatus != "" {
			in.c.Player.Shields.ShareShieldBonus(x.def.UniqueStatus, v.shieldKey(), -1, read)
		} else {
			in.c.Player.Shields.AddShieldBonusMod(v.shieldKey(), -1, read)
		}
	case "healBonus":
		in.owner.AddHealBonusMod(character.HealBonusMod{Base: b, Amount: func() float64 { v, _ := v.nativeSample(nil, nil); return v }})
	}
}
