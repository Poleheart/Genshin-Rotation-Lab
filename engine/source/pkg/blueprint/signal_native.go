package blueprint

import (
	"maps"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

func (b *signalBus) NativeGrant(owner int, key string, limit, frames int, hold bool) {
	if len(b.byEvent["core.effectGrant"]) == 0 {
		return
	}
	source := b.actor(owner)
	b.post(&message{name: "core.effectGrant", node: key, key: key, source: source, owner: source,
		args: map[string]float64{"limit": float64(limit), "duration": float64(frames), "hold": num(hold)}}, "team", nil)
}

func num(v bool) float64 {
	if v {
		return 1
	}
	return 0
}
func (b *signalBus) actor(i int) object {
	chars := b.c.Player.Chars()
	if i < 0 || i >= len(chars) {
		return object{}
	}
	return object{h: chars[i]}
}

// Native subscriptions freeze their values at the engine boundary. A consumer
// never retains the engine argument buffer or receives mutable attack state.
func (b *signalBus) native(k string) {
	if k == "core.support" {
		b.watchAid()
		return
	}
	if b.transactionSignal(k) {
		return
	}
	events := map[string]event.Event{
		"tick": event.OnTick, "begin": event.OnInitialize, "end": event.OnSimEndedSuccessfully, "beforeReaction": event.OnSpecialReactionAttack, "beforeAttack": event.OnApplyAttack, "beforeHit": event.OnEnemyHit, "hit": event.OnEnemyHit, "damage": event.OnEnemyDamage,
		"fallen": event.OnActorFallen, "revive": event.OnActorRevived, "heal": event.OnHeal, "incoming": event.OnPlayerHit, "struck": event.OnPlayerStruck, "hurt": event.OnPlayerHPDrain, "drain": event.OnPlayerHPDrain, "swapIn": event.OnCharacterSwap, "swapOut": event.OnCharacterSwap,
		"swapAccepted": event.OnSwapDecision, "swapRejected": event.OnSwapDecision, "swapCanceled": event.OnSwapDecision, "swapCompleted": event.OnSwapDecision,
		"nightsoulBurst": event.OnNightsoulBurst, "nightsoulConsume": event.OnNightsoulConsume, "nightsoulGenerate": event.OnNightsoulGenerate,
		"harmony": event.OnMoondriftHarmony, "constructSpawn": event.OnConstructSpawned, "shardPickup": event.OnShardPickup, "particle": event.OnParticleReceived, "shield": event.OnShielded, "shieldBreak": event.OnShieldBreak, "shieldHit": event.OnShieldHit,
		"vortexCreated": event.OnStellarVortex, "vortexDetonating": event.OnStellarVortexDetonating, "vortexDetonated": event.OnStellarVortexDetonate,
		"abilityTargetAdded": event.OnAbilityTargetAdded,
		"verdantDew":         event.OnVerdantDew,
		"dendroCore":         event.OnDendroCore, "selfAura": event.OnCharacterAura, "hpDebt": event.OnHPDebt, "energy": event.OnEnergyChange, "defeat": event.OnTargetDied, "exit": event.OnTargetDied,
		"skill": event.OnSkill, "burst": event.OnBurst, "dash": event.OnDash, "aim": event.OnAimShoot, "animation": event.OnStateChange, "movement": event.OnMovement, "normal": event.OnAttack, "charge": event.OnChargeAttack, "plunge": event.OnPlunge, "action": event.OnActionExec, "actionStart": event.OnCastOrigin,
	}
	id := strings.TrimPrefix(k, "core.")
	var contacts damageContacts
	bind := func(ev event.Event) {
		b.c.Events.Subscribe(ev, func(args ...any) {
			m := &message{name: k, node: k, args: map[string]float64{}}
			a := m.args
			switch id {
			case "begin", "end", "tick":
				m.source = b.actor(b.c.Player.Active())
			case "fallen":
				m.target = b.actor(args[0].(int))
				m.source = m.target
			case "revive":
				m.source = b.actor(args[0].(int))
				m.target = b.actor(args[1].(int))
				a["amount"] = args[2].(float64)
			case "heal":
				h, ok := args[0].(*info.HealInfo)
				if !ok {
					return
				}
				m.source = b.actor(h.Caller)
				m.target = b.actor(args[1].(int))
				a["amount"], _ = args[2].(float64)
				a["overheal"], _ = args[3].(float64)
				a["beforeDebt"], _ = args[4].(float64)
				if m.target.h != nil {
					a["maxHP"] = m.target.h.MaxHP()
				}
				a["toTeam"] = num(h.Target == -1)
			case "incoming":
				recipient := args[0].(int)
				x, ok := args[1].(*info.AttackEvent)
				if !ok || x == nil {
					return
				}
				m.target, m.source = b.actor(recipient), b.actor(x.Info.ActorIndex)
				if x.Info.FromEnemy {
					m.source = b.object(-1 - float64(x.Info.DamageSrc))
				}
				m.attack = &info.AttackEvent{Info: x.Info, SourceFrame: x.SourceFrame, Lab: x.Lab}
				m.attack.Snapshot.SourceFrame = x.Snapshot.SourceFrame
				m.captureImpact(x)
				a["elementId"] = float64(x.Info.Element)
				if len(args) > 2 {
					if hit, ok := args[2].(*info.IncomingHit); ok && hit != nil {
						// Finish all changes before the shield samples this
						// attack. A delayed continuation cannot write it back.
						copy := *hit
						m.owner, m.incoming = m.source, &copy
						b.immediate(m)
						m.incoming = nil
						if b.c.GraphErr == nil {
							*hit = copy
						}
						return
					}
				}
			case "struck":
				m.target = b.actor(args[0].(int))
				m.source = m.target
				if hit, ok := args[1].(*info.AttackEvent); ok && hit != nil && hit.Info.FromEnemy {
					m.source = b.object(-1 - float64(hit.Info.DamageSrc))
				}
				a["beforeShield"], a["absorbed"], a["amount"] = args[2].(float64), args[3].(float64), args[4].(float64)
				a["elementId"] = float64(args[1].(*info.AttackEvent).Info.Element)
			case "hurt", "drain":
				d, ok := args[0].(*info.DrainInfo)
				if !ok || d.External != (id == "hurt") || d.Amount <= 0 {
					return
				}
				m.target = b.actor(d.ActorIndex)
				m.source = m.target
				a["amount"] = d.Amount
				if id == "hurt" {
					a["poiseDMG"], a["poiseLoss"], a["poiseBroken"] = d.PoiseDMG, d.PoiseLoss, num(d.PoiseBroken)
				}
				if m.target.h != nil {
					a["maxHP"] = m.target.h.MaxHP()
				}
			case "swapAccepted", "swapRejected", "swapCanceled", "swapCompleted":
				n := args[0].(player.SwapNotice)
				if !strings.EqualFold(id, "swap"+string(n.Phase)) {
					return
				}
				m.source = b.actor(n.Source)
				m.target = b.actor(n.To)
				m.args = swapArgs(n)
			case "swapIn", "swapOut":
				i, j := args[0].(int), args[1].(int)
				if id == "swapOut" {
					i, j = j, i
				}
				m.source = b.actor(j)
				m.target = m.source
				a["other"] = b.actor(i).id()
			case "harmony":
				if len(args) < 2 {
					return
				}
				target, ok := args[0].(info.Target)
				if !ok || target == nil {
					return
				}
				m.target = object{t: target}
				if origin, ok := args[1].(*info.AttackEvent); ok && origin != nil {
					m.source = b.actor(origin.Info.ActorIndex)
				}
				m.pos = target.Pos()
			case "constructSpawn":
				if len(args) == 0 {
					return
				}
				u, ok := args[0].(construct.Construct)
				if !ok || u == nil {
					return
				}
				for _, q := range b.structures() {
					if q.u.unit == u {
						m.target = q
						break
					}
				}
				if m.target.empty() {
					return
				}
				m.pos = u.Pos()
				a["distance"] = -1
				if b.c.Combat != nil && b.c.Combat.Player() != nil {
					a["distance"] = b.c.Combat.Player().Pos().Distance(u.Pos())
				}
				a["units"] = float64(u.Count())
			case "shardPickup":
				s, ok := args[1].(shield.Shield)
				if !ok {
					return
				}
				m.source = b.actor(args[0].(int))
				m.target = m.source
				a["shardOwner"] = b.actor(s.ShieldOwner()).id()
				a["strength"] = s.CurrentHP()
				a["elementId"] = float64(s.Element())
			case "shieldHit":
				r, ok := args[0].(shield.DamageReport)
				if !ok {
					return
				}
				m.source, m.target, m.key = b.actor(r.Owner), b.actor(r.Target), r.Name
				a["beforeShield"], a["absorbed"] = r.Damage, r.Absorbed
				a["priorStrength"], a["strength"] = r.Before, r.After
				a["duration"] = float64(r.Duration)
				a["elementId"], a["incomingElement"] = float64(r.Element), float64(r.Incoming)
				a["mobile"], a["shattered"], a["crystallize"] = num(r.Mobile), num(r.Broken), num(r.Crystallize)
			case "shield", "shieldBreak":
				if id == "shield" {
					replaced := false
					if len(args) > 1 {
						replaced, _ = args[1].(bool)
					}
					a["overwritten"] = num(replaced)
				}
				s, ok := args[0].(shield.Shield)
				if !ok {
					return
				}
				m.source = b.actor(s.ShieldOwner())
				m.target = b.actor(s.ShieldTarget())
				if s.ShieldTarget() == -1 {
					m.target = b.actor(b.c.Player.Active())
				}
				a["strength"] = s.CurrentHP()
				a["crystallize"] = num(s.Type() == shield.Crystallize)
				a["duration"] = float64(max(0, s.Expiry()-b.c.F))
				a["elementId"] = float64(s.Element())
				a["mobile"] = num(s.ShieldTarget() == -1)
				m.key = s.Desc()
			case "particle":
				x, ok := args[0].(character.Particle)
				if !ok || x.Num <= 0 {
					return
				}
				// A delivery is one pickup even if several characters
				// regain energy, and even if everyone is already full.
				m.source = b.actor(b.c.Player.Active())
				m.target = m.source
				m.key = x.Source
				a["amount"] = x.Num
				a["elementId"] = float64(x.Ele)
			case "animation":
				if len(args) < 3 {
					return
				}
				prev, okPrev := args[0].(action.AnimationState)
				next, okNext := args[1].(action.AnimationState)
				segment, ok := args[2].(bool)
				if !okPrev || !okNext || !ok {
					return
				}
				m.source = b.actor(b.c.Player.Active())
				m.target = m.source
				a["prevState"] = float64(prev)
				a["nextState"] = float64(next)
				a["segmented"] = num(segment)
			case "movement":
				m.source = b.actor(b.c.Player.Active())
				m.target = m.source
				a["amount"], _ = args[0].(float64)
				if a["amount"] <= 0 {
					return
				}
			case "vortexCreated", "vortexDetonating", "vortexDetonated":
				owner, idx := 1, 2
				if id == "vortexDetonated" {
					owner, idx = 0, 4
				}
				if len(args) <= idx {
					return
				}
				char, ok := args[owner].(int)
				vortex, valid := args[idx].(info.Gadget)
				if !ok || !valid || vortex == nil {
					return
				}
				m.source = b.actor(char)
				m.target = object{t: vortex}
				a["wandering"] = num(vortex.GadgetTyp() == info.GadgetTypWanderingVortex)
			case "abilityTargetAdded":
				// Registration guarantees the target, not a creator. Do not
				// attribute a delayed spawn to whoever is active this frame.
				if len(args) == 0 {
					return
				}
				t, ok := args[0].(info.Gadget)
				if !ok || t == nil || !t.GadgetTyp().TargetableByAbilities() {
					return
				}
				m.target = object{t: t}
			case "verdantDew":
				if len(args) == 0 {
					return
				}
				count, ok := args[0].(int)
				if !ok {
					return
				}
				a["amount"] = 1
				a["count"] = float64(count)
			case "dendroCore":
				if len(args) < 2 {
					return
				}
				t, ok := args[0].(info.Gadget)
				atk, _ := args[1].(*info.AttackEvent)
				if !ok || t == nil || atk == nil || t.GadgetTyp() != info.GadgetTypDendroCore {
					return
				}
				m.source = b.actor(atk.Info.ActorIndex)
				m.target = object{t: t}
				m.key = atk.Info.Abil
			case "selfAura":
				m.target = b.actor(args[0].(int))
				if m.target.h == nil {
					return
				}
				m.source = m.target
				a["elementId"] = float64(args[1].(attributes.Element))
				a["amount"] = float64(args[2].(info.Durability)) / 25 // same units as the selfAura command
			case "hpDebt":
				m.source = b.actor(args[0].(int))
				m.target = m.source
				// Core emits previous - current. Blueprint deltas follow the usual
				// sign: gaining debt is positive, clearing debt is negative.
				change, _ := args[1].(float64)
				if m.target.h == nil || change == 0 {
					return
				}
				a["amount"] = -change
				a["current"] = m.target.h.CurrentHPDebt()
				a["previous"] = a["current"] + change
			case "energy", "energyLoss":
				h, ok := args[0].(*character.CharWrapper)
				if !ok {
					return
				}
				m.target = object{h: h}
				m.source = m.target
				a["previous"], _ = args[1].(float64)
				a["current"] = h.Energy
				a["amount"] = h.Energy - a["previous"]
				if id == "energyLoss" {
					a["amount"] = -a["amount"]
					a["burstCost"] = num(ev == event.OnEnergyBurst)
				}
				if a["amount"] <= 0 {
					return
				}
				if len(args) > 4 {
					flag, _ := args[4].(bool)
					a["particle"] = num(flag)
				}
			case "nightsoulConsume", "nightsoulGenerate":
				m.source = b.actor(args[0].(int))
				m.target = m.source
				a["amount"], _ = args[1].(float64)
				if a["amount"] <= 0 {
					return
				}
			case "beforeAttack":
				pending, ok := args[0].(*info.AttackEvent)
				if !ok || pending == nil {
					return
				}
				// This stage runs once, even if the engine later copies the
				// attack to several targets. There is no actual target yet.
				m.source = b.actor(pending.Info.ActorIndex)
				b.adjustHit(m, pending)
				return
			case "beforeReaction", "beforeHit", "hit", "damage", "reaction", "defeat", "exit", "nightsoulBurst":
				var pending *info.AttackEvent
				for _, v := range args {
					switch x := v.(type) {
					case info.Target:
						m.target = object{t: x}
					case *info.AttackEvent:
						if x == nil {
							continue
						}
						m.source = b.actor(x.Info.ActorIndex)
						pending = x
						m.attack = &info.AttackEvent{Info: x.Info, SourceFrame: x.SourceFrame, Lab: x.Lab}
						m.attack.Snapshot.SourceFrame = x.Snapshot.SourceFrame
					}
				}
				m.captureImpact(pending)
				want := info.TargettableEnemy
				if id == "reaction" && (ev == event.OnHyperbloom || ev == event.OnBurgeon) {
					want = info.TargettableGadget // the Dendro Core, not the subsequent damage
				}
				if m.target.t == nil || m.target.t.Type() != want {
					return
				}
				if pending != nil && (id == "damage" || id == "reaction" || id == "hit") {
					a["attackPayload"] = pending.ModPayload
				}
				if id == "beforeHit" || id == "beforeReaction" {
					if pending != nil {
						b.adjustHit(m, pending)
					}
					return
				}
				if id == "defeat" && (m.attack == nil || m.attack.Info.Abil == "") {
					return
				}
				if (id == "hit" || id == "damage") && pending != nil {
					a["arkhe"] = float64(pending.Info.Arkhe)
				}
				if id == "damage" && len(args) >= 4 {
					a["amount"], _ = args[2].(float64)
					a["firstDamage"] = num(contacts.first(b.c.F, pending, a["amount"]))
					crit, _ := args[3].(bool)
					a["crit"] = num(crit)
					if pending != nil {
						// Capture the same immutable offensive values the hit used.
						// A deferred listener must not re-read the source's live panel.
						snapshotFields(a, pending.Snapshot.Stats)
						a["attackUnits"] = float64(pending.Info.Durability) / 25
					}
				}
				if id == "reaction" {
					a["kind"] = float64(ev)
					m.key = reactionKeys[ev]
					a["reactedElement"] = float64(reactedElement(ev))
					elements := info.ReactionBonusElements(ev)
					a["bonusElementA"], a["bonusElementB"] = float64(elements[0]), float64(elements[1])
					if ev == event.OnRuleReaction && pending != nil && pending.ElementRule != nil && b.c.Elements != nil {
						m.key = pending.ElementRule.Reaction
						aura, _ := args[2].(string)
						a["reactedElement"] = float64(b.c.Elements.ElementCode(aura))
					}
					// A reaction settles before the engine evaluates the next
					// target, even if this hit was launched by another signal.
					// Keep user broadcasts on their ordinary FIFO queue.
					m.owner = m.source
					b.immediate(m)
					return
				}
			case "action", "actionStart":
				m.source = b.actor(args[0].(int))
				kind, _ := args[1].(action.Action)
				a["kind"] = float64(kind)
			default:
				m.source = b.actor(b.c.Player.Active())
			}
			m.owner = m.source
			b.post(m, "team", nil)
		}, "bp.native."+k)
	}
	if id == "energyLoss" {
		bind(event.OnEnergyChange)
		bind(event.OnEnergyBurst)
	} else if id == "reaction" {
		if b.c.Elements != nil {
			bind(event.OnRuleReaction)
		}
		for ev := event.ReactionEventStartDelim + 1; ev < event.ReactionEventEndDelim; ev++ {
			bind(ev)
		}
	} else if ev, ok := events[id]; ok {
		bind(ev)
	}
}
func (p *endpoint) emit(id, key string, target object, args map[string]float64) {
	if p == nil || p.closed || len(p.bus.byEvent["core."+id]) == 0 {
		return
	}
	m := &message{name: "core." + id, node: p.id, pub: p, key: key, source: object{h: p.owner}, owner: object{h: p.owner}, target: target, args: args}
	if p.ability != nil && p.ability.impact != nil {
		m.cast = p.ability.impact.cast
	}
	p.bus.post(m, "team", nil)
}
func (in *instance) equipmentEvent(name string) {
	if in.port == nil {
		return
	}
	in.port.emit(name, in.spec.ID, object{h: in.owner}, map[string]float64{"current": float64(in.setCount)})
}
func (o *abilityOverride) motionEvent(name string) {
	if o.port == nil {
		return
	}
	id := map[string]string{"begin": "castBegin", "end": "castEnd", "cancel": "castCancel"}[name]
	if id == "" {
		return
	}
	o.port.emit(id, o.ability, object{h: o.owner}, nil)
	if id != "castBegin" {
		o.port.endCast()
	}
}
func (in *instance) notifyChange(x *buffInstance, name string) {
	if in.port == nil || x == nil {
		return
	}
	in.port.emit(name, x.def.Key, object{h: in.owner}, map[string]float64{"duration": float64(x.def.Duration)})
	if name != "remove" && x.until > 0 && len(in.port.bus.byEvent["core.remove"]) > 0 {
		// Follow the target's hitlag-adjusted clock even after a refresh.
		var probe func()
		probe = func() {
			if x.dead || in.port.closed {
				return
			}
			if n := x.expiry() - in.clock(x.def); n > 0 {
				in.c.Tasks.Add(probe, n)
				return
			}
			in.dropBuff(x)
		}
		in.c.Tasks.Add(probe, max(1, x.expiry()-in.clock(x.def)))
	}
}
func (p *endpoint) capture() func() func() {
	if p == nil {
		return func() func() { return func() {} }
	}
	ticket, panel := p.ticket, p.savedPanel
	var held map[string][]*bindingSet
	if in := p.effects(); in != nil {
		held = maps.Clone(in.latestMods)
	}
	for k, v := range p.pinnedMods {
		if held == nil {
			held = map[string][]*bindingSet{}
		}
		held[k] = v
	}
	m, obj, i, gate, loop := p.msg, p.item, p.index, p.gate, p.loop
	o := p.program()
	var layer *layerRef
	var cells map[string]*sharedCell
	// A deferred follow-up loses access to the hit, but is still a
	// follow-up. Never retain the strike scope or its mutable target.
	triggered := o != nil && o.triggeredStrike()
	if o != nil {
		cells = o.shared
		layer = o.layer
	}
	return func() func() {
		oldTicket, prevPanel := p.ticket, p.savedPanel
		p.savedPanel = panel
		oldPins := p.pinnedMods
		p.pinnedMods = maps.Clone(held)
		p.ticket = ticket
		old, prev, n, oldGate, oldLoop := p.msg, p.item, p.index, p.gate, p.loop
		p.loop = loop
		p.gate = gate
		p.msg = m
		p.item = obj
		p.index = i
		var prior *layerRef
		var prevCells map[string]*sharedCell
		var leaveCallback func()
		if triggered {
			leaveCallback = o.enterStrikeCallback()
		}
		if o != nil {
			prevCells, o.shared = o.shared, cells
			prior = o.layer
			o.layer = layer
		}
		return func() {
			p.msg = old
			p.ticket = oldTicket
			p.savedPanel = prevPanel
			p.pinnedMods = oldPins
			p.loop = oldLoop
			p.gate = oldGate
			p.item = prev
			p.index = n
			if leaveCallback != nil {
				leaveCallback()
			}
			if o != nil {
				o.layer, o.shared = prior, prevCells
			}
		}
	}
}

// Forwarding preserves action ownership. Visibility is always checked against
// the new publisher so that relaying a message cannot impersonate its source.
func (m *message) publisher() object {
	if m.pub != nil {
		return object{h: m.pub.owner}
	}
	return m.owner
}

type statusWatch struct {
	port      *endpoint
	target    *character.CharWrapper
	key, name string
	duration  int
}

// One notification per transition, including natural expiry across hitlag.
// A new application from another ability supersedes the old timer atomically.
func (o *abilityOverride) setStatus(key string, c *Command) {
	o.setMemberStatus(o.owner, key, c)
}
func (o *abilityOverride) setMemberStatus(w *character.CharWrapper, key string, c *Command) {
	active := w.StatusIsActive(key)
	p := o.port
	if p != nil {
		b := p.bus
		if b.statuses == nil {
			b.statuses = make(map[string]*statusWatch)
		}
		old := b.statuses[key]
		delete(b.statuses, key)
		if !active && old != nil {
			old.remove()
		}
	}
	if c.Duration == 0 {
		w.DeleteStatus(key)
		if active {
			p.emit("remove", c.Key, object{h: w}, map[string]float64{"duration": 0})
		}
		return
	}
	w.AddStatus(key, c.Duration, c.Hitlag)
	if p == nil {
		return
	}
	if len(p.bus.byEvent["core.remove"]) > 0 {
		s := &statusWatch{port: p, target: w, key: key, name: c.Key, duration: c.Duration}
		p.bus.statuses[key] = s
		o.c.Tasks.Add(s.check, c.Duration)
	}
	ev := "apply"
	if active {
		ev = "refresh"
	}
	p.emit(ev, c.Key, object{h: w}, map[string]float64{"duration": float64(c.Duration)})
}
func (s *statusWatch) remove() {
	s.port.emit("remove", s.name, object{h: s.target}, map[string]float64{"duration": float64(s.duration)})
}
func (s *statusWatch) check() {
	b := s.port.bus
	if b.statuses[s.key] != s {
		return
	}
	// Match native attack/ICD observers: the expiry frame itself can be
	// active at zero remaining frames. Recheck after the last such frame.
	if s.target.StatusIsActive(s.key) {
		b.c.Tasks.Add(s.check, max(1, s.target.StatusDuration(s.key)))
		return
	}
	delete(b.statuses, s.key)
	s.remove()
}

// The absorbed element is independent of the element on the incoming hit.
func reactedElement(ev event.Event) attributes.Element {
	switch ev {
	case event.OnSwirlPyro, event.OnCrystallizePyro:
		return attributes.Pyro
	case event.OnSwirlHydro, event.OnCrystallizeHydro, event.OnLunarCrystallize:
		return attributes.Hydro
	case event.OnSwirlElectro, event.OnCrystallizeElectro:
		return attributes.Electro
	case event.OnSwirlCryo, event.OnCrystallizeCryo, event.OnStellarSwirl:
		return attributes.Cryo
	}
	return attributes.NoElement
}
