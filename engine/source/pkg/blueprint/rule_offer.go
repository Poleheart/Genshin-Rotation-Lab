package blueprint

import (
	"fmt"
	"reflect"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// A grant addresses the receiving character. Optional targets and conditions
// are evaluated on the arriving hit, without rerunning the creation graph.
type OfferSpec struct {
	Quota, Policy, Native string
	Limit                 int
	Free                  *Expr
	Port                  string
	Unit                  rules.Unit
	Priority              int
	Gate                  *Expr
	Targets               *Objects
}

func (a *OfferSpec) check() error {
	if !simpleKey.MatchString(a.Port) || a.Priority < -10000 || a.Priority > 10000 || !contains([]string{"amount", "number", "factor", "percent", "boolean"}, string(a.Unit)) {
		return fmt.Errorf("修正端口 %q、单位或优先级无效", a.Port)
	}
	if a.Limit < 0 || a.Limit > 1000000 || a.Limit > 0 && (!simpleKey.MatchString(a.Quota) || !contains([]string{"hit", "selected", "dealt"}, a.Policy)) || a.Limit == 0 && (a.Quota != "" || a.Policy != "" || a.Free != nil) {
		return fmt.Errorf("端口 %s 的扣次组、次数或扣次条件无效", a.Port)
	}
	if a.Native != "" && (a.Policy != "hit" || a.Port != "extra" || a.Unit != rules.Amount) {
		return fmt.Errorf("原生来源替代 %s 要求按命中扣次的基础伤害附加值", a.Native)
	}
	if a.Free != nil {
		if err := validateExpr(*a.Free, 0); err != nil {
			return err
		}
	}
	if a.Gate != nil {
		if err := validateExpr(*a.Gate, 0); err != nil {
			return err
		}
	}
	if a.Targets != nil {
		return a.Targets.check(0)
	}
	return nil
}
func checkQuotas(d *ClosureDef) error { return checkPools(d.Key, d.Effects) }
func checkPools(key string, slots []ClosureEffect) error {
	pools := map[string]*OfferSpec{}
	replacements := map[string]string{}
	for _, slot := range slots {
		m := slot.Source.Provide
		if m == nil || m.Limit == 0 {
			continue
		}
		if m.Native != "" {
			if prior := replacements[m.Native]; prior != "" {
				return fmt.Errorf("创建 Buff %s · %s 不能由槽 %s 和 %s 同时替代", key, m.Native, prior, slot.ID)
			}
			replacements[m.Native] = slot.ID
		}
		if prev := pools[m.Quota]; prev != nil {
			if m.Native != "" || prev.Native != "" || prev.Policy != m.Policy || prev.Limit != m.Limit || !reflect.DeepEqual(prev.Free, m.Free) {
				return fmt.Errorf("创建 Buff %s · 扣次组 %s 的次数、条件或豁免不一致。替代原生来源的槽须独立计次", key, m.Quota)
			}
		}
		pools[m.Quota] = m
	}
	return nil
}
func (d *Document) checkOffers() error {
	if d.setup == nil {
		return nil
	}
	check := func(who, id string, tree any) error {
		return inspectIR(reflect.ValueOf(tree), func(x any) error {
			var key string
			var slots []ClosureEffect
			switch def := x.(type) {
			case ClosureDef:
				key, slots = def.Key, def.Effects
			case BindPlan:
				key, slots = def.Key, def.Slots
			}
			if slots != nil {
				for _, effect := range slots {
					m := &effect.Source
					if m.Provide == nil && (m.Signature == nil || m.Signature.Alias == "") {
						continue
					}
					ref := m.signaturePort()
					if m.Provide != nil && m.Provide.Native != "" {
						if err := d.setup.Claim(m.Provide.Native, who, id); err != nil {
							return err
						}
					}
					port, ok := d.setup.Port(ref.ID)
					if !ok || !m.matches(port) {
						return fmt.Errorf("%s / %s · 来源 %s · 槽 %s · 修正端口 %s 缺失、未公开或单位不匹配（%s → %s），需 %s / %s / %s，实际 %s / %s / %s", who, id, key, effect.ID, ref.ID, ref.Unit, port.Unit, ref.Stage(), ref.Participant(), ref.Stat, port.Stage(), port.Participant(), port.Stat)
					}
				}
			}

			return nil
		})
	}
	for _, item := range d.Items {
		if err := check(item.Who, item.Spec.ID, &item.Spec); err != nil {
			return err
		}
	}
	for _, a := range d.Avatars {
		for _, slot := range a.slots() {
			if g := a.Moves[slot].Graph; g != nil {
				if err := check(a.ID, "skill."+slot, g); err != nil {
					return err
				}
			}
		}
		for _, slot := range a.traitKeys() {
			if g := a.Traits[slot]; g != nil {
				if err := check(a.ID, "skill."+slot, g); err != nil {
					return err
				}
			}
		}
	}
	return nil
}

func (v *liveModifier) attachOffer() {
	g := v.group
	in := g.host
	s := in.c.Rules
	if s == nil || in.port == nil {
		return
	}
	slot := v.slot
	m := slot.Source.Provide
	p := in.port
	source := in.spec.Name
	if source == "" {
		source = in.spec.ID
	}
	data := rules.Contribution{Port: m.Port, NativeSource: m.Native, Unit: m.Unit, Priority: v.priority, Source: source, Mount: p.id, Key: g.addr.key, Serial: g.addr.generation, Slot: slot.ID, Owner: p.owner.Index(), Actor: in.owner.Index(),
		BindingID: v.id, Holder: g.addr.owner, Generation: g.addr.generation, Receiver: int(g.addr.target.id()), Sample: v.slotSample()}
	if sig := slot.Source.Signature; sig != nil {
		data.Definition = sig.Node
		data.Path = sig.Path
	}
	if g.addr.target.t != nil {
		data.Actor = -1
	}
	offer := &rules.Offer{Addr: slot.Source.Addr, Data: data, Alive: v.alive, Quota: v.quota}
	if g.state != nil {
		offer.Cause = g.state.traceID
	}
	v.offer = offer
	offer.Sampled = func() int { return v.sampled }
	if data.Sample == "launch" {
		offer.AtLaunch = func(attack, cast int) (float64, bool) {
			if !g.accepts(attack, 0, cast) {
				return 0, false
			}
			return v.current(), true
		}
	}
	offer.Sample = func(r *rules.Record) (float64, bool, bool) {
		if offer.AtLaunch == nil && !g.accepts(r.AttackID, r.ContactID, r.CastID) {
			return 0, false, false
		}
		before, current, index := p.msg, p.item, p.index
		defer func() { p.msg = before; p.item = current; p.index = index }()
		target := p.bus.object(-1 - float64(r.Target))
		if g.addr.target.t != nil && g.addr.target != target {
			return 0, false, false
		}
		who := p.bus.actor(r.Actor)
		a := &info.AttackEvent{Info: info.AttackInfo{ActorIndex: r.Actor, AttackTag: attacks.AttackTag(r.TagID), Abil: r.Ability, Element: abilityElement(r.Element)}, SourceFrame: r.SourceFrame}
		a.Info.DamageSrc = info.TargetKey(r.DamageSource)
		for _, tag := range r.ExtraTags {
			a.Info.AdditionalTags = append(a.Info.AdditionalTags, attacks.AttackTag(tag))
		}
		p.msg = &message{id: r.Hit, frame: r.Frame, owner: who, source: who, target: target, attack: a, pos: info.Point{X: r.OriginX, Y: r.OriginY}}
		p.item = who
		p.index = 0
		if m.Targets != nil && !member(p.selectObjects(m.Targets), target) {
			if s.Tape != nil {
				r.FilteredOffer(offer, "目标不在接收集合")
			}
			return 0, false, false
		}
		if m.Gate != nil && in.eval(*m.Gate) == 0 {
			if s.Tape != nil {
				r.FilteredOffer(offer, "生效条件为假")
			}
			return 0, false, false
		}
		if !in.conditions(slot.Source.When, a) {
			if s.Tape != nil {
				r.FilteredOffer(offer, "攻击类型或状态不匹配")
			}
			return 0, false, false
		}
		value := 0.0
		if offer.AtLaunch == nil {
			value = v.current()
		}
		return value, true, m.Free != nil && in.eval(*m.Free) != 0
	}
	s.Register(offer)
}

// RuleManifest is available after Parse without installing an avatar,
// starting a sample, or mutating the global registry.
func (d *Document) RuleManifest() rules.Manifest { return d.setup.Manifest() }
