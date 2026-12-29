// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Bond of Life belongs to the receiver. A wound is the additional ongoing
// loss applied by a hunter. A debt from equipment alone never starts a wound.
type huntWound struct {
	source *Enemy
	owner  *behaviorState
	cast   behaviorCast
	next   int
}

func (b *behaviorState) usesHunt() bool {
	if b == nil || b.profile == nil {
		return false
	}
	for _, m := range b.profile.Moves {
		if m.DebtPct > 0 {
			return true
		}
	}
	return false
}

func huntSource(e *Enemy) *encounter {
	if a := e.lab; a != nil && !a.dead && (a.Rule == "hunt" || a.Rule == "debt") {
		return a
	}
	return nil
}

func (b *behaviorState) beginHunt(e *Enemy, x *behaviorCast) {
	if x.m.DebtPct <= 0 || b.party.settings.Damage <= 0 || x.m.partPower(1) <= 0 {
		return
	}
	if a := huntSource(e); a != nil {
		a.hp = min(a.hp, max(1, a.hp-.05*a.HP))
		a.note(e, "猎杀起手 · 消耗生命值")
	}
}

func (b *behaviorState) bindHunt(e *Enemy, x *behaviorCast, r *info.HostileReceipt) {
	c, who := e.Core, r.Actor
	hero := c.Player.ByIndex(who)
	if x.part == 1 && x.m.DebtPct > 0 && r.Amount > 0 {
		if a := huntSource(e); a != nil {
			a.hp = min(a.HP, a.hp+.1*a.HP)
			a.note(e, "猎杀命中 · 回复生命值")
		}
		// A shield absorbs the attack, not the bond. Healing still pays down
		// this ordinary character debt before recovering any HP.
		if !c.Player.Fallen(who) && hero.CurrentHP() > 0 {
			hero.ModifyHPDebtByAmount(b.party.settings.Damage * x.m.DebtPct / 100)
			if interval := x.m.BleedFrames; interval > 0 && hero.CurrentHPDebt() > 0 {
				// Reapplication stacks the debt, not duplicate damage clocks. It
				// cannot postpone an already scheduled loss on the same recipient.
				next := c.F + interval
				if old := b.party.wounds[who]; old != nil {
					next = min(next, old.next)
				}
				b.party.wounds[who] = &huntWound{e, b, *x, next}
			}
		}
	}
	r.DebtAfter = hero.CurrentHPDebt()
}

func (p *behaviorParty) bindWounds(c *core.Core) {
	enabled := false
	for _, profile := range p.settings.Profiles {
		for _, m := range profile.Moves {
			if m.BleedFrames > 0 {
				enabled = true
				break
			}
		}
		if enabled {
			break
		}
	}
	if !enabled || p.settings.Damage <= 0 {
		return
	}
	// Also observe a clear followed by unrelated new debt on the same frame.
	c.Events.Subscribe(event.OnHPDebt, func(args ...any) {
		who := args[0].(int)
		if who >= 0 && who < len(p.wounds) && p.wounds[who] != nil && c.Player.ByIndex(who).CurrentHPDebt() <= 0 {
			p.wounds[who] = nil
		}
	}, "enemy-wound-clear")
	c.Events.Subscribe(event.OnTick, func(...any) {
		for who, v := range p.wounds {
			if v == nil {
				continue
			}
			hero := c.Player.ByIndex(who)
			if c.Player.Fallen(who) || hero.CurrentHP() <= 0 || hero.CurrentHPDebt() <= 0 {
				p.wounds[who] = nil
				continue
			}
			if c.F < v.next {
				continue
			}
			x := v.cast
			v.next = c.F + x.m.BleedFrames
			loss := .004*hero.MaxHP() + 72
			if who != c.Player.Active() {
				loss = min(loss, hero.CurrentHP()-.05*hero.MaxHP())
			}
			if loss <= 0 {
				continue
			}
			r := &info.HostileReceipt{Actor: who, DebtBefore: hero.CurrentHPDebt(), Amount: loss}
			r.Lost = c.Player.Drain(info.DrainInfo{ActorIndex: who, Abil: "生命之契 · 生命流失", Amount: loss})
			r.DebtAfter = hero.CurrentHPDebt()
			if hero.CurrentHP() <= 0 && p.wounds[who] == v {
				p.wounds[who] = nil
			}
			// No new contact, iframe, aura, shield, poise or moveHit event.
			x.focus = behaviorFocus{}
			v.owner.note(v.source, &x, "生命流失", "生命之契", r)
		}
	}, "enemy-wound-loss")
}
