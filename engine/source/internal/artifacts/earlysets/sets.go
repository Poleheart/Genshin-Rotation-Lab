// Package earlysets implements combat effects for the early-game sets
// accepted by the inventory and the four one-piece circlets.
package earlysets

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type set struct{ count, index int }

func (s *set) SetIndex(idx int) { s.index = idx }
func (s *set) GetCount() int    { return s.count }
func (*set) Init() error        { return nil }

func init() {
	for key, el := range map[keys.Set]attributes.Element{
		keys.PrayersForIllumination: attributes.Pyro,
		keys.PrayersForDestiny:      attributes.Hydro,
		keys.PrayersForWisdom:       attributes.Electro,
		keys.PrayersToSpringtime:    attributes.Cryo,
	} {
		core.RegisterSetFunc(key, func(_ *core.Core, owner *character.CharWrapper, count int, _ map[string]int) (info.Set, error) {
			if count >= 1 {
				boost(owner, key.String()+"-1pc", attributes.AuraDurationReduction(el), .4, -1)
			}
			return &set{count: count}, nil
		})
	}
	for _, key := range []keys.Set{keys.Adventurer, keys.LuckyDog, keys.TravelingDoctor, keys.TinyMiracle} {
		core.RegisterSetFunc(key, func(c *core.Core, owner *character.CharWrapper, count int, _ map[string]int) (info.Set, error) {
			if count >= 2 {
				equip(c, owner, key, count)
			}
			return &set{count: count}, nil
		})
	}
}

func boost(owner *character.CharWrapper, name string, stat attributes.Stat, amount float64, frames int) {
	values := make([]float64, attributes.EndStatType)
	values[stat] = amount
	owner.AddStatMod(character.StatMod{Base: modifier.NewBase(name, frames), AffectedStat: stat, Amount: func() []float64 { return values }})
}

func equip(c *core.Core, owner *character.CharWrapper, key keys.Set, count int) {
	name := key.String() + "-2pc"
	listener := key.String() + "-4pc-" + owner.Base.Key.String()
	switch key {
	// Chests and currency pickups have no combat event.
	case keys.Adventurer:
		boost(owner, name, attributes.HP, 1000, -1)
	case keys.LuckyDog:
		boost(owner, name, attributes.DEF, 100, -1)
	case keys.TravelingDoctor:
		owner.AddHealBonusMod(character.HealBonusMod{Base: modifier.NewBase(name, -1), Amount: func() float64 { return .2 }})
		if count >= 4 {
			c.Events.Subscribe(event.OnBurst, func(...any) {
				i := owner.Index()
				if c.Player.Active() == i {
					c.Player.Heal(info.HealInfo{Caller: i, Target: i, Type: info.HealTypePercent, Message: "游医 · 施放元素爆发", Src: .2, Bonus: owner.Stat(attributes.Heal)})
				}
			}, listener)
		}
	case keys.TinyMiracle:
		values := make([]float64, attributes.EndStatType)
		for _, el := range []attributes.Element{attributes.Pyro, attributes.Hydro, attributes.Anemo, attributes.Electro, attributes.Dendro, attributes.Cryo, attributes.Geo} {
			values[attributes.ResistanceStat(el)] = .2
		}
		owner.AddStatMod(character.StatMod{Base: modifier.NewBase(name, -1), Amount: func() []float64 { return values }})
		if count >= 4 {
			// Only actual elemental damage to the wearer starts this shared
			// cooldown. The hit is already settled when its resistance changes.
			ready := c.F
			c.Events.Subscribe(event.OnPlayerStruck, func(args ...any) {
				if c.F < ready || args[0].(int) != owner.Index() || args[4].(float64) <= 0 {
					return
				}
				stat := attributes.ResistanceStat(args[1].(*info.AttackEvent).Info.Element)
				if stat == attributes.NoStat || stat == attributes.PhysicalRes {
					return
				}
				ready = c.F + 600
				boost(owner, "tinymiracle-4pc", stat, .3, 600)
			}, listener)
		}
	}
}
