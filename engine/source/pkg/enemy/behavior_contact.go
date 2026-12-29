// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

type contactKey struct {
	actor int
	node  string
	area  bool
}

// The owning state already distinguishes incarnations. Contact by the landing
// and by its residual pulses uses separate clocks, even for the same node.
func (b *behaviorState) aura(e *Enemy, x *behaviorCast, who int) *info.HostileElement {
	m, f := x.m, e.Core.F
	if m.AuraICD > 0 {
		k := contactKey{who, m.Node, x.detached}
		if at, ok := b.nextAura[k]; ok && at > f {
			return &info.HostileElement{Cooldown: at - f}
		}
		if b.nextAura == nil {
			b.nextAura = make(map[contactKey]int)
		}
		b.nextAura[k] = f + m.AuraICD
	}
	return &info.HostileElement{Units: m.Aura}
}

type chargedContact struct {
	source *Enemy
	owner  *behaviorState
	cast   behaviorCast
}
type chargeBody interface {
	IncomingCharged(int, bool, *info.HostileElement) bool
}

func (b *behaviorState) aftermath(e *Enemy, x *behaviorCast, r *info.HostileReceipt) {
	c, t, who := e.Core, r.Element, r.Actor
	if t == nil || t.Name == "" || c.Player.Active() != who || c.Player.Fallen(who) {
		return
	}
	switch t.Name {
	case "冻结":
		n := x.m.FreezeFrames
		if n == 0 {
			n = 60
		}
		// Dedicated source range. A phase transition must not cancel this
		// independent control window, and a resisted freeze cannot report one.
		if c.Player.ControlBy(who, (1<<28)+who, n) {
			t.Frozen = n
		}
	case "超载":
		b.extraHit(e, x, r, a.Pyro, 2.75)
	case "超导":
		b.extraHit(e, x, r, a.Cryo, 1.5)
	case "感电":
		body, ok := c.Combat.Player().(chargeBody)
		if !ok {
			return
		}
		b.party.charged[who] = &chargedContact{e, b, *x}
		if c.F >= b.party.nextPulse[who] && body.IncomingCharged(who, true, t) {
			b.party.nextPulse[who] = c.F + 60
			b.extraHit(e, x, r, a.Electro, 2)
		}
	}
}

// This is a second damage packet on that character, not a second overlap
// test. Passing the actual element matters for shields and resistances. The
// character may be defeated by the first hit, in which case it stops here.
func (b *behaviorState) extraHit(e *Enemy, x *behaviorCast, r *info.HostileReceipt, el a.Element, k float64) {
	c, who := e.Core, r.Actor
	if c.Player.Active() != who || c.Player.Fallen(who) {
		return
	}
	base := x.m.ReactionBase
	if base == 0 {
		base = combat.CalcReactionBaseDmg(e.Level)
	}
	extra := &info.HostileReceipt{Actor: who}
	player := c.Combat.Player()
	hit := info.AttackEvent{
		Info: info.AttackInfo{ActorIndex: who, FromEnemy: true, SourceIsSim: true, DamageSrc: e.Key(),
			Abil: x.m.Name + " · " + r.Element.Name, Element: el, FlatDmg: base * k, IgnoreDefPercent: 1},
		SourceFrame: x.start, Snapshot: info.Snapshot{CharLvl: e.Level, SourceFrame: x.start},
		Hostile: extra, Pattern: combat.NewSingleTargetHit(player.Key()),
	}
	player.HandleAttack(&hit)
	r.Element.Extra, r.Element.ExtraLost, r.Element.ExtraShield = extra.Amount, extra.Lost, extra.Absorbed
	r.Amount += extra.Amount
	r.Lost += extra.Lost
	r.Absorbed += extra.Absorbed
}

// Pulses neither count as another casting contact nor satisfy another
// "moveHit" subscription. Unlike a field, the status lives on the recipient.
func (p *behaviorParty) bindCharged(c *core.Core) {
	c.Events.Subscribe(event.OnTick, func(...any) {
		for who, v := range p.charged {
			if v == nil {
				continue
			}
			body, ok := c.Combat.Player().(chargeBody)
			if !ok || c.Player.Active() != who || c.Player.Fallen(who) || !body.IncomingCharged(who, false, nil) {
				p.charged[who] = nil
				continue
			}
			if c.F < p.nextPulse[who] || !body.IncomingCharged(who, true, nil) {
				continue
			}
			p.nextPulse[who] = c.F + 60
			r := &info.HostileReceipt{Actor: who, Element: &info.HostileElement{Name: "感电"}}
			v.owner.extraHit(v.source, &v.cast, r, a.Electro, 2)
			x := v.cast
			m := *x.m
			m.Element = a.Electro
			x.m = &m
			x.aim = c.Combat.Player().Pos()
			v.owner.note(v.source, &x, "反应伤害", "感电持续", r)
		}
	}, "enemy-behavior-incoming-charge")
}
