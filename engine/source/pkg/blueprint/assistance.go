package blueprint

import (
	"fmt"
	"math"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

// A ticket is attached to a particular cast, even when the cast keeps running
// in a summon after its owner has begun a new action. Distinct recipients are
// independent. A multi-hit heal is not a new cast on every tick.
type aidTicket struct {
	id, owner int
	seen      map[int]uint8
}
type aidTracker struct {
	serial  int
	active  map[int]*aidTicket
	issuing *aidTicket
}

const (
	aidStat = 1 + iota
	aidHeal
	aidShield
	aidEnergy
)

func (b *signalBus) beginAid(owner int) *aidTicket {
	t := b.aid
	t.serial++
	x := &aidTicket{id: t.serial, owner: owner, seen: map[int]uint8{}}
	t.active[owner] = x
	return x
}
func (p *endpoint) issueAid() func() {
	b := p.bus
	if b.aid == nil {
		return func() {}
	}
	old := b.aid.issuing
	b.aid.issuing = p.ticket
	deferRestore := func() { b.aid.issuing = old }
	return deferRestore
}
func (b *signalBus) help(owner, target, kind int, amount float64, key string) {
	t := b.aid
	if t == nil || target < 0 || target == owner || owner < 0 || b.actor(target).h == nil {
		return
	}
	x := t.issuing
	if x == nil || x.owner != owner {
		x = t.active[owner]
	}
	if x == nil {
		return
	}
	mask := uint8(1 << kind)
	if x.seen[target]&mask != 0 {
		return
	}
	first := x.seen[target] == 0
	x.seen[target] |= mask
	src := b.actor(owner)
	b.post(&message{name: "core.support", key: key, source: src, owner: src, target: b.actor(target), node: "core.support", cast: x.id,
		args: map[string]float64{"kind": float64(kind), "first": num(first), "castID": float64(x.id), "amount": amount}}, "team", nil)
}
func (b *signalBus) watchAid() {
	if b.aid != nil {
		return
	}
	b.aid = &aidTracker{active: map[int]*aidTicket{}}
	listen := func(e event.Event, run event.Hook) { b.c.Events.Subscribe(e, run, "bp.aid") }
	listen(event.OnCastOrigin, func(a ...any) {
		owner, act := a[0].(int), a[1].(action.Action)
		switch act {
		case action.ActionSkill, action.ActionBurst, action.ActionCharge, action.ActionAttack, action.ActionLowPlunge, action.ActionHighPlunge:
			b.beginAid(owner)
		}
	})
	listen(event.OnHeal, func(a ...any) {
		hi := a[0].(*info.HealInfo)
		if hi.Src > 0 {
			b.help(hi.Caller, a[1].(int), aidHeal, max(0, a[2].(float64)-a[3].(float64)), hi.Message)
		}
	})
	listen(event.OnShielded, func(a ...any) {
		s := a[0].(shield.Shield)
		dst := s.ShieldTarget()
		if dst < 0 {
			dst = b.c.Player.Active()
		}
		if s.CurrentHP() > 0 {
			b.help(s.ShieldOwner(), dst, aidShield, s.CurrentHP(), s.Desc())
		}
	})
	listen(event.OnEnergyChange, func(a ...any) {
		if len(a) < 5 || a[4] == true {
			return
		}
		n, ok := a[2].(float64)
		if !ok || n <= 0 {
			return
		}
		who := a[0].(*character.CharWrapper)
		source, _ := a[3].(string)
		owner := -1
		if t := b.aid.issuing; t != nil {
			owner = t.owner
		} else {
			// A native entry without an attributable source must not be assigned
			// to whoever happens to be on field at the time.
			for _, h := range b.c.Player.Chars() {
				if strings.EqualFold(source, h.Base.Key.String()) {
					owner = h.Index()
					break
				}
			}
		}
		b.help(owner, who.Index(), aidEnergy, n, source)
	})
}

// Timed by the source even when a different party member is protected.
// A cast ending early still imposes its own (global) deadline.
type sourceTimedShield struct {
	*shield.Tmpl
	owner    *character.CharWrapper
	frame    *int
	deadline int
}

func (s *sourceTimedShield) Expiry() int {
	return min(s.Expires, *s.frame+max(0, s.deadline-s.owner.EndFrameClock()))
}

// Match only live shields created by this graph owner. Dismiss a snapshot
// because break listeners can install a new shield during the operation.
func (o *abilityOverride) namedShield(name string, dismiss bool) float64 {
	hp, _ := o.shieldState(name, dismiss)
	return hp
}

func (o *abilityOverride) shieldState(name string, dismiss bool) (float64, int) {
	left := 0
	if o.port == nil || o.port.bus == nil || name == "" {
		return 0, 0
	}
	key := o.statusKey("shield." + name)
	h := o.c.Player.Shields
	var total float64
	var matches []shield.Shield
	for _, s := range h.List() {
		if s.ShieldOwner() == o.owner.Index() && o.port.bus.shieldKeys[s.Type()] == key {
			total += s.CurrentHP()
			left = max(left, s.Expiry()-o.c.F)
			if dismiss {
				matches = append(matches, s)
			}
		}
	}
	for _, s := range matches {
		h.Dismiss(s)
	}
	return total, left
}

// Edit live shields in place. Reapplying them would undo absorbed
// damage and notify listeners as if a new shield had been created.
func (o *abilityOverride) editLiveShields(name string, change func(shield.Shield)) {
	if o.port == nil || o.port.bus == nil || name == "" {
		return
	}
	key := o.statusKey("shield." + name)
	changed := false
	for _, s := range o.c.Player.Shields.List() {
		if s.ShieldOwner() != o.owner.Index() || o.port.bus.shieldKeys[s.Type()] != key || s.CurrentHP() <= 0 || s.Expiry() <= o.c.F {
			continue
		}
		change(s)
		changed = true
	}
	if changed {
		o.c.Events.Emit(event.OnShieldAdjusted)
	}
}

func (o *abilityOverride) setShieldLife(name string, frames int) {
	if frames < 1 || frames > 36000 {
		return
	}
	o.editLiveShields(name, func(s shield.Shield) {
		switch q := s.(type) {
		case *sourceTimedShield:
			q.deadline = q.owner.EndFrameClock() + frames
		case *shield.Tmpl:
			q.Expires = o.c.F + frames
		}
	})
}

func (o *abilityOverride) boostShield(name string, amount float64) {
	if amount <= 0 || math.IsNaN(amount) || math.IsInf(amount, 0) {
		return
	}
	o.editLiveShields(name, func(s shield.Shield) {
		switch q := s.(type) {
		case *sourceTimedShield:
			q.HP += amount
		case *shield.Tmpl:
			q.HP += amount
		}
	})
}

// A neutral shield takes the ordinary simultaneous shield path. One slot per
// source node and recipient. Recasting that node replaces its earlier value.
func (o *abilityOverride) giveShield(a CharAction, c *Command, target int, value float64) {
	if value <= 0 || c.Duration < 1 || c.CastShield && o.vars["casting"] == 0 {
		return
	}
	b := o.port.bus
	if b.shields == nil {
		b.shields = map[string]shield.Type{}
	}
	key := fmt.Sprintf("%d/%s/%s", o.owner.Index(), o.port.id, a.Node)
	tag, ok := b.shields[key]
	if !ok {
		tag = shield.EndType + shield.Type(len(b.shields)) + 1
		b.shields[key] = tag
	}
	name := c.Key
	if name == "" {
		name = "护盾"
	}
	if b.shieldKeys == nil {
		b.shieldKeys = make(map[shield.Type]string)
	}
	b.shieldKeys[tag] = o.statusKey("shield." + name)
	s := &shield.Tmpl{ActorIndex: o.owner.Index(), Target: target, ShieldType: tag, Src: o.c.F, Name: name, HP: value, Expires: o.c.F + c.Duration}
	if c.ShieldElement != "" && c.ShieldElement != "none" {
		s.Ele = abilityElement(c.ShieldElement)
	}
	if c.CastShield {
		kept := o.castShields[:0]
		for _, t := range o.castShields {
			if t.ShieldType != tag || t.Target != target {
				kept = append(kept, t)
			}
		}
		o.castShields = append(kept, s)
	}
	if c.Hitlag {
		s.Expires = math.MaxInt
		o.c.Player.Shields.Add(&sourceTimedShield{Tmpl: s, owner: o.owner, frame: &o.c.F, deadline: o.owner.EndFrameClock() + c.Duration})
		return
	}
	o.c.Player.Shields.Add(s)
}
