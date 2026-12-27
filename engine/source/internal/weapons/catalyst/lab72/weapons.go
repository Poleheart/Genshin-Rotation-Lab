package lab72

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

func init() {
	core.RegisterWeaponFunc(keys.StarsealedEdict, NewEdict)
	core.RegisterWeaponFunc(keys.WhirlingHymn, NewHymn)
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

func stat(holder *character.CharWrapper, key string, t attributes.Stat, value float64) {
	m := make([]float64, attributes.EndStatType)
	m[t] = value
	holder.AddStatMod(character.StatMod{Base: modifier.NewBase(key, -1), AffectedStat: t, Amount: func() []float64 { return m }})
}

func NewEdict(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	const crystal = "starsealededict-crystal"
	r := float64(p.Refine + 3)
	stat(h, "starsealededict-cd", attributes.CD, 0.06*r)
	stacks := 0
	em := make([]float64, attributes.EndStatType)
	c.Events.Subscribe(event.OnSkill, func(args ...any) {
		if c.Player.Active() != h.Index() {
			return
		}
		stacks = 0
		h.AddStatMod(character.StatMod{
			Base: modifier.NewBaseWithHitlag(crystal, 20*60), AffectedStat: attributes.EM,
			Amount: func() []float64 { em[attributes.EM] = r * (12 + 6*float64(stacks)); return em },
		})
	}, "starsealededict-cast-"+h.Base.Key.String())
	onReaction := func(args ...any) {
		if stacks >= 3 || h.StatusDuration(crystal) == 0 {
			return
		}
		a, ok := args[1].(*info.AttackEvent)
		if !ok || a.Info.ActorIndex < 0 || a.Info.ActorIndex >= len(c.Player.Chars()) {
			return
		}
		stacks++
	}
	for ev := event.ReactionEventStartDelim + 1; ev < event.ReactionEventEndDelim; ev++ {
		c.Events.Subscribe(ev, onReaction, "starsealededict-law-"+h.Base.Key.String())
	}
	cd := make([]float64, attributes.EndStatType)
	h.AddAttackMod(character.AttackMod{
		Base: modifier.NewBase("starsealededict-stellar", -1),
		Amount: func(a *info.AttackEvent, t info.Target) []float64 {
			if a.Info.AttackTag != attacks.AttackTagDirectStellarConduct || h.StatusDuration(crystal) == 0 || !h.StatusIsActive(reactable.PolestarFieldKey) {
				return nil
			}
			cd[attributes.CD] = 0.03 * r * float64(stacks)
			return cd
		},
	})
	return &weapon{read: func() (string, int) {
		if h.StatusDuration(crystal) == 0 {
			return "炬中法度", 0
		}
		return "炬中法度", stacks
	}}, nil
}

func NewHymn(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	const boost = "whirlinghymn-boost"
	r := float64(p.Refine + 3)
	stat(h, "whirlinghymn-heal", attributes.Heal, 0.01*r)
	// Separate timers prevent a later heal from extending every older stack.
	var expiry [3]int
	count := func() int {
		n := 0
		for _, end := range expiry {
			if end > c.F {
				n++
			}
		}
		return n
	}
	strength := func() float64 {
		n := float64(count())
		if h.StatusDuration(boost) > 0 {
			n *= 1.75
		}
		return n
	}
	next := 0
	c.Events.Subscribe(event.OnHeal, func(args ...any) {
		hi := args[0].(*info.HealInfo)
		if hi.Caller != h.Index() || args[4].(float64) <= 0 {
			return
		}
		expiry[next] = c.F + 10*60
		h.AddStatus(fmt.Sprintf("whirlinghymn-stack-%d", next), 10*60, false)
		next = (next + 1) % len(expiry)
	}, "whirlinghymn-heal-"+h.Base.Key.String())
	for _, ev := range []event.Event{event.OnFrozen, event.OnStellarSwirl} {
		c.Events.Subscribe(ev, func(args ...any) {
			atk := args[1].(*info.AttackEvent)
			if atk.Info.ActorIndex >= 0 && atk.Info.ActorIndex < len(c.Player.Chars()) {
				h.AddStatus(boost, 5*60, false)
			}
		}, "whirlinghymn-boost-"+h.Base.Key.String())
	}
	hp := make([]float64, attributes.EndStatType)
	h.AddStatMod(character.StatMod{
		Base: modifier.NewBase("whirlinghymn-hp", -1), AffectedStat: attributes.HPP,
		Amount: func() []float64 { hp[attributes.HPP] = 0.01 * r * strength(); return hp },
	})
	return &weapon{read: func() (string, int) { return "告真的蜜酿", count() }, setup: func() {
		for _, other := range c.Player.Chars() {
			atk := make([]float64, attributes.EndStatType)
			other.AddStatMod(character.StatMod{
				Base: modifier.NewBase("whirlinghymn-atk-"+h.Base.Key.String(), -1), AffectedStat: attributes.ATKP, Extra: true,
				Amount: func() []float64 {
					if c.Player.Active() != other.Index() || strength() == 0 {
						return nil
					}
					maxHP := h.SelectStat(true, attributes.BaseHP, attributes.HPP, attributes.HP).MaxHP()
					atk[attributes.ATKP] = strength() * r * 0.001 * min(20, max(0, (maxHP-40000)/1000))
					return atk
				},
			})
		}
	}}, nil
}
