package common

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// MoonBlade holds one Traveler's permanent quest unlock and transient stacks.
// The normal attack and both hitmarks stay local to the original moves.
type MoonBlade struct {
	owner                             *tmpl.Character
	enabled                           bool
	name                              string
	limit, count                      int
	next, nextDew, refresh, blockWind int
	wind                              [4]bool
}

var windElements = [...]attributes.Element{attributes.Pyro, attributes.Hydro, attributes.Cryo, attributes.Electro}

func NewMoonBlade(owner *tmpl.Character, p info.CharacterProfile) *MoonBlade {
	v, ok := p.Params[TrueMoonParam]
	b := &MoonBlade{owner: owner, enabled: !ok || v == 1, limit: 3}
	switch owner.Base.Element {
	case attributes.Anemo:
		b.name, b.limit = "晨风之刃", 4
	case attributes.Geo:
		b.name = "古岩之刃"
	case attributes.Electro:
		b.name = "万雷之刃"
	case attributes.Dendro:
		b.name = "兰草之刃"
	case attributes.Hydro:
		b.name = "众水之刃"
	case attributes.Pyro:
		b.name, b.limit = "圣火之刃", 2
	}
	return b
}
func (b *MoonBlade) LabJourney() (string, int, int) {
	return b.name, b.count, max(0, b.refresh-b.owner.Core.F)
}

func (b *MoonBlade) InitMoonBlade() {
	if !b.enabled {
		return
	}
	c := b.owner
	hook := func(e event.Event, f func(...any)) {
		c.Core.Events.Subscribe(e, f, "traveler-moon-"+c.Base.Key.String())
	}
	gain := func(next *int, icd int) {
		if c.Core.F < *next || b.count >= b.limit {
			return
		}
		*next = c.Core.F + icd
		b.count++
	}
	switch c.Base.Element {
	case attributes.Anemo:
		hook(event.OnEnemyHit, func(args ...any) {
			ae, ok := args[1].(*info.AttackEvent)
			if !ok || ae == nil || c.Core.F < b.blockWind || ae.Info.ActorIndex < 0 || ae.Info.ActorIndex >= len(c.Core.Player.Chars()) {
				return
			}
			for i, e := range windElements {
				if !b.wind[i] && ae.Info.Element == e {
					b.wind[i] = true
					b.count++
				}
			}
		})
	case attributes.Geo:
		f := func(_ ...any) { gain(&b.next, 60) }
		hook(event.OnConstructSpawned, f)
		hook(event.OnShielded, f)
	case attributes.Electro:
		hook(event.OnBurst, func(_ ...any) { gain(&b.next, 0) })
	case attributes.Dendro:
		hook(event.OnDendroCore, func(_ ...any) { gain(&b.next, 240) })
		hook(event.OnVerdantDew, func(_ ...any) { gain(&b.nextDew, 240) })
	case attributes.Hydro:
		delta := func(i int, n float64) {
			if i >= 0 && i < len(c.Core.Player.Chars()) && n >= .05*c.Core.Player.Chars()[i].MaxHP() {
				gain(&b.next, 240)
			}
		}
		hook(event.OnHeal, func(args ...any) { delta(args[1].(int), args[2].(float64)-args[3].(float64)) })
		hook(event.OnPlayerHPDrain, func(args ...any) { d := args[0].(*info.DrainInfo); delta(d.ActorIndex, d.Amount) })
	case attributes.Pyro:
		hook(event.OnNightsoulBurst, func(_ ...any) { gain(&b.next, 0) })
	}
}

// Resolve the conversion exactly once per action. Contact effects are shared by
// both slashes and all targets, and ordinary attacks keep their original ICD.
func (b *MoonBlade) MoonCharge(ai *info.AttackInfo, end int, amulet func()) (float64, info.AttackCBFunc) {
	c := b.owner
	need := b.limit
	if c.Base.Element == attributes.Anemo {
		need = 2
	}
	if !b.enabled || b.count < need || b.refresh > c.Core.F {
		return 0, nil
	}
	b.count = 0
	b.refresh = c.Core.F + 900
	ai.Element = c.Base.Element
	ai.IgnoreInfusion = true
	ai.ICDTag = attacks.ICDTagTravelerEnhancedCA
	once := func(f func(info.AttackCB)) info.AttackCBFunc {
		done := false
		return func(a info.AttackCB) {
			if !done && a.Target.Type() == info.TargettableEnemy {
				done = true
				f(a)
			}
		}
	}
	extra := func(el attributes.Element, name string, rate float64, delay int, ap info.AttackPattern, cb info.AttackCBFunc) {
		hit := info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: attacks.AttackTagExtra,
			ICDTag: attacks.ICDTagNone, ICDGroup: attacks.ICDGroupDefault, StrikeType: attacks.StrikeTypeDefault,
			Element: el, Mult: rate, Durability: 25, IgnoreInfusion: true}
		c.Core.QueueAttack(hit, ap, delay, delay, cb)
	}
	circle := func(r float64) info.AttackPattern {
		return combat.NewCircleHitOnTarget(c.Core.Combat.Player().Pos(), nil, r)
	}
	switch ai.Element {
	case attributes.Anemo:
		b.blockWind = c.Core.F + end + 2
		for i, el := range windElements {
			if b.wind[i] {
				extra(el, "风旋 · 剑风", .5, end+1, circle(2.2), nil)
			}
		}
		b.wind = [4]bool{}
		return .6, nil
	case attributes.Geo:
		return 1.2, once(func(_ info.AttackCB) {
			c.Core.Player.Shields.AddShieldBonusMod("traveler-archaic-petra", 900, func() (float64, bool) { return .2, false })
		})
	case attributes.Electro:
		return 1, once(func(a info.AttackCB) {
			extra(ai.Element, "雷岚 · 落雷", 2, 180, combat.NewCircleHitOnTarget(a.Target, nil, 2.5), once(func(_ info.AttackCB) {
				if amulet != nil {
					amulet()
				}
			}))
		})
	case attributes.Dendro:
		for _, f := range []int{240, 480} {
			extra(ai.Element, "草惠 · 蔓草莲台", 1.2, f, circle(3), nil)
		}
		return .8, nil
	case attributes.Hydro:
		if c.CurrentHPRatio() >= .5 {
			c.Core.Player.Drain(info.DrainInfo{ActorIndex: c.Index(), Abil: "重击 · 水狱", Amount: c.MaxHP() * .1})
			return 2.5, nil
		}
		return 1.5, once(func(_ info.AttackCB) {
			c.Core.Player.Heal(info.HealInfo{Caller: c.Index(), Target: c.Index(), Type: info.HealTypePercent, Message: "重击 · 水狱", Src: .25})
		})
	case attributes.Pyro:
		ai.AdditionalTags = []attacks.AttackTag{attacks.AttackTagNightsoul}
		return 2, nil
	}
	return 0, nil
}
