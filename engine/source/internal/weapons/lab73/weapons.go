// Character-independent combat effects for 7.3 weapons.
package lab73

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func init() {
	core.RegisterWeaponFunc(keys.Silverdawn, newSilverdawn)
	core.RegisterWeaponFunc(keys.TorrentsOfSpring, newSpring)
	core.RegisterWeaponFunc(keys.BlazingLionfang, newLionfang)
}

type weapon struct {
	index int
	setup func()
	read  func() (string, int)
}

func (w *weapon) SetIndex(i int) { w.index = i }
func (w *weapon) Init() error {
	if w.setup != nil {
		w.setup()
	}
	return nil
}
func (w *weapon) LabWeaponStacks() (string, int) { return w.read() }

func attack(holder *character.CharWrapper, key string, amount float64, enabled func() bool) {
	m := make([]float64, attributes.EndStatType)
	m[attributes.ATKP] = amount
	holder.AddStatMod(character.StatMod{Base: modifier.NewBase(key, -1), AffectedStat: attributes.ATKP, Amount: func() []float64 {
		if enabled != nil && !enabled() {
			return nil
		}
		return m
	}})
}

func newSilverdawn(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	id := "silverdawn-" + h.Base.Key.String()
	rate := .40 + .12*float64(p.Refine-1)
	energy := 10 + .5*float64(p.Refine-1)
	until, extensions, nextExtension, nextEnergy := 0, 0, 0, 0
	active := func() bool { return until > 0 && c.F < until }
	attack(h, "silverdawn-atk", rate, active)
	cd := make([]float64, attributes.EndStatType)
	cd[attributes.CD] = rate
	h.AddAttackMod(character.AttackMod{Base: modifier.NewBase("silverdawn-cd", -1), Amount: func(x *info.AttackEvent, _ info.Target) []float64 {
		if active() && x.Info.AttackTag.IsStellarDirect() {
			return cd
		}
		return nil
	}})
	c.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
		x := args[1].(*info.AttackEvent)
		if x.Info.ActorIndex == h.Index() && active() && x.Info.AttackTag.IsStellarReact() {
			x.Snapshot.Stats[attributes.CD] += rate
		}
	}, id)
	for _, ev := range []event.Event{event.OnSkill, event.OnBurst} {
		c.Events.Subscribe(ev, func(...any) {
			if c.Player.Active() == h.Index() {
				until, extensions, nextExtension = c.F+360, 0, c.F
			}
		}, id)
	}
	trigger := func() {
		if active() && extensions < 8 && c.F >= nextExtension {
			extensions++
			nextExtension = c.F + 6
			until += 180
		}
		// Energy can trigger even without an active gift.
		if c.F >= nextEnergy {
			nextEnergy = c.F + 1080
			h.AddEnergy("silverdawn-energy", energy)
		}
	}
	for _, ev := range []event.Event{event.OnStellarConduct, event.OnStellarSwirl, event.OnEnemyDamage} {
		c.Events.Subscribe(ev, func(args ...any) {
			x := args[1].(*info.AttackEvent)
			if x.Info.ActorIndex != h.Index() {
				return
			}
			if ev == event.OnEnemyDamage && (!x.Info.AttackTag.IsStellar() || args[2].(float64) <= 0) {
				return
			}
			trigger()
		}, id)
	}
	return &weapon{read: func() (string, int) {
		if active() {
			return "白冕的遗礼·延长次数", extensions
		}
		return "白冕的遗礼·延长次数", 0
	}}, nil
}

func newSpring(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	id := "torrentsofspring-" + h.Base.Key.String()
	atk, bonus := .04*float64(p.Refine+3), .05*float64(p.Refine+3)
	until, strong := 0, false
	live := func() bool { return until > 0 && c.F < until }
	empowered := func() bool { return live() && strong }
	attack(h, "torrentsofspring-atk", atk, nil)
	attack(h, "torrentsofspring-boost", atk, empowered)
	// The weapon empowers the triggering direct hit, whose ATK snapshot
	// was already taken. Preserve that distinction for every target hit by
	// this application, without doubling the bonus on later applications.
	missing := false
	c.Events.Subscribe(event.OnApplyAttack, func(args ...any) {
		x := args[0].(*info.AttackEvent)
		if x.Info.ActorIndex == h.Index() && x.Info.AttackTag == attacks.AttackTagDirectStellarConduct {
			missing = !empowered()
		}
	}, id)
	c.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		x := args[1].(*info.AttackEvent)
		if x.Info.ActorIndex != h.Index() {
			return
		}
		if x.Info.Element == attributes.Electro {
			if !live() {
				strong = false
			}
			until = c.F + 900
		}
		if live() && x.Info.AttackTag == attacks.AttackTagDirectStellarConduct {
			strong = true
		}
	}, id)
	c.Events.Subscribe(event.OnStellarConduct, func(args ...any) {
		x := args[1].(*info.AttackEvent)
		if x.Info.ActorIndex == h.Index() && live() {
			strong = true
		}
	}, id)
	hit := make([]float64, attributes.EndStatType)
	hit[attributes.ATKP] = atk
	h.AddAttackMod(character.AttackMod{Base: modifier.NewBase("torrentsofspring-hit", -1), Amount: func(x *info.AttackEvent, _ info.Target) []float64 {
		if missing && empowered() && x.Info.AttackTag == attacks.AttackTagDirectStellarConduct {
			return hit
		}
		return nil
	}})
	return &weapon{setup: func() {
		for i, u := range c.Player.Chars() {
			u.AddReactBonusMod(character.ReactBonusMod{Base: modifier.NewBase(id+"-damage", -1), Amount: func(ai info.AttackInfo) float64 {
				if c.Player.Active() != i || !live() || ai.AttackTag != attacks.AttackTagDirectStellarConduct {
					return 0
				}
				if strong {
					return bonus * 2
				}
				return bonus
			}})
		}
	}, read: func() (string, int) {
		if empowered() {
			return "侍者的律准", 2
		}
		if live() {
			return "侍者的律准", 1
		}
		return "侍者的律准", 0
	}}, nil
}

func newLionfang(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	id := "blazinglionfang-" + h.Base.Key.String()
	scale := float64(p.Refine + 3)
	next, exit, enter := 0, 0, 0
	acquired, off := false, false
	active := func() bool {
		if off {
			return acquired || c.F >= exit+300
		}
		return acquired && c.F < enter+600
	}
	attack(h, "blazinglionfang-atk", scale*.05, active)
	c.Events.Subscribe(event.OnInitialize, func(...any) { off = c.Player.Active() != h.Index(); exit = c.F }, id)
	c.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
		if args[0].(int) == h.Index() {
			acquired = active()
			off, exit = true, c.F
			return
		}
		if args[1].(int) != h.Index() {
			return
		}
		acquired = active()
		off, enter = false, c.F
		if !acquired || c.F < next {
			return
		}
		next = c.F + 840
		ai := info.AttackInfo{ActorIndex: h.Index(), Abil: "炎烈狮牙 · 焕生星火", AttackTag: attacks.AttackTagWeaponSkill, Element: attributes.Physical, Mult: scale * .70, IgnoreInfusion: true, StrikeType: attacks.StrikeTypeBlunt}
		c.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Combat.Player(), nil, 4.5), 0, 0)
	}, id)
	return &weapon{read: func() (string, int) {
		if active() {
			return "焕生星火", 1
		}
		return "焕生星火", 0
	}}, nil
}
