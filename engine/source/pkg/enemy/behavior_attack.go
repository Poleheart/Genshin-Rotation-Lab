// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math"

	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// Confirmation only shortens this cast. Scheduling, cooldowns and all
// other instances retain the immutable maximum duration of the move.
func (x *behaviorCast) skipFollowUp() bool {
	return x.m.ConfirmFirst && x.m.Hits > 1 && x.part == 1 && x.resolved && !x.result.hit
}

func (x *behaviorCast) endFrame() int {
	if x.stop > 0 {
		return x.stop
	}
	if x.skipFollowUp() {
		return x.start + x.m.Windup + x.m.Active + x.m.Recovery
	}
	return x.start + x.m.length()
}

// One outcome per active interval. A miss is only known at the end.
// A saw or projectile that has already struck can still complete its travel.
func (b *behaviorState) advance(e *Enemy, x *behaviorCast) {
	f, m := e.Core.F, x.m
	strike := x.start + m.Windup + (x.part-1)*m.Gap
	if x.halted {
		b.intent.State, b.intent.Reason = "收招", "命中后停止后续判定"
		b.volume = nil
		// The projected path includes the forward motion into the follow-up
		// leap. Keep its original endpoint and timings, but no attack box.
		if f < x.start+m.Windup+m.Active*m.Hits {
			x.geometry(e, f-strike)
		}
		return
	}
	target := e.Core.Combat.Player()
	if f >= strike+m.Active && x.part < m.Hits && !x.skipFollowUp() {
		strike += m.Gap
		x.part++
		x.resolved = false
		// A new lunge always starts where the previous one ended. Without
		// re-aiming the actor keeps the locked direction instead of turning.
		if m.Shape == "charge" && !m.ContinuousCharge {
			x.origin = e.Pos()
		}
		if m.Reaim {
			x.locked = false
			if b.tracking == nil {
				x.focus = b.focus
			} else {
				x.newAim = true
			}
		}
	}
	lock := x.start + m.Lock
	if x.part > 1 && m.Reaim {
		lock = strike - min(m.Windup-m.Lock, m.Gap-m.Active)
	}
	if !x.locked {
		// A locked telegraph never bends to a newly spawned lure. A move
		// without retarget keeps the original lure's last point if it expires.
		aim := b.sampleAim(e, x)
		b.face(e, aim)
		x.dir, x.aim, x.origin = b.dir, aim, e.Pos()
		if m.Leap && b.party.settings.Mode == "auto" {
			// Freeze the final landing point, including the authored offset
			// and leash, for the warning, strike and movement alike.
			x.aim = aim.Add(x.dir.Scale(m.Offset))
			if r := b.profile.Leash; r > 0 && x.aim.Distance(b.home) > r {
				x.aim = b.home.Add(info.CalcDirection(b.home, x.aim).Scale(r))
			}
		}
		if f >= lock {
			x.locked = true
			b.note(e, x, "锁定", "", nil)
			if !b.check(e) {
				return
			}
		}
	}
	end := strike + m.Active
	b.intent = spatial.Intent{State: "瞄准", Focus: x.focus.name, Reason: x.why, Node: m.Node, Move: m.Name, Start: x.start, Lock: lock, Strike: strike, End: end, Part: x.part, X: x.aim.X, Y: x.aim.Y}
	b.volume = nil
	if f >= end {
		b.intent.State = "收招"
		return
	}
	if x.locked {
		b.intent.State = "已锁定"
	}
	elapsed := f - strike
	previous := e.Pos()
	volume, inner := x.geometry(e, elapsed)
	// A charge or leap emits OnTargetMoved during geometry. A handler can remove
	// this actor or interrupt the cast before a hit or warning is recorded.
	if e.behavior != b || !e.IsAlive() || b.current != x {
		return
	}
	b.intent.Inner = inner
	if e.Core.Combat.Scene != nil {
		shape := spatial.Geometry(volume)
		shape.Inner = inner
		b.volume = &shape
	}
	if elapsed < 0 {
		return
	}
	b.intent.State = "判定中"
	if elapsed == 0 && m.Field != nil {
		b.plant(e, m.Node, m.Field, volume.Pos(), false)
	}
	if m.Ram && b.ram(e, x, previous) {
		return
	}
	if x.resolved {
		b.intent.State = "已判定"
		return
	}
	pattern := info.AttackPattern{Shape: volume}
	inside, _ := target.AttackWillLand(pattern)
	if m.ContinuousCharge && previous.Distance(e.Pos()) <= walkTolerance {
		// Reaching the leash can leave several windows with no swept
		// distance. An occupant of that boundary was only crossed once.
		inside = false
	}
	if inside && inner > 0 {
		r := 0.
		if body, ok := target.Shape().(*info.Circle); ok {
			r = body.Radius()
		}
		inside = target.Pos().Distance(volume.Pos())+r+1e-12 >= inner
	}
	if !inside {
		if f == end-1 {
			x.resolved = true
			b.intent.State = "落空"
			b.note(e, x, "落空", "判定范围外", nil)
		}
		return
	}
	x.resolved = true
	who := e.Core.Player.Active()
	if reason := b.party.avoid(who, f); reason != "" && !m.Undodgeable {
		b.intent.State = "规避"
		b.note(e, x, "规避", reason, nil)
		b.onAvoid(e, reason)
		return
	}
	if b.stopOnContact(e, m) {
		// Finish this frame's swept contact before handing off to the next
		// decision. A miss or dodge still travels the full locked path.
		x.stop = f + 1
		b.intent.End = x.stop
	} else if m.HaltOnHit && b.party.settings.Mode == "auto" {
		// A successful contact ends the sweep. An evade does not qualify.
		x.halted = true
		b.intent.End = f + 1
	}
	b.impact(e, x, pattern)
}

func (x *behaviorCast) geometry(e *Enemy, elapsed int) (info.Shape, float64) {
	m := x.m
	dir := x.dir
	origin := e.Pos()
	if m.Shape == "site" {
		origin = x.aim
		if m.Leap && e.behavior.party.settings.Mode == "auto" {
			if elapsed == 0 {
				e.behavior.step(e, origin, e.Pos().Distance(origin))
			}
			return info.NewCircle(origin, m.Reach, dir, 360), 0
		}
	}
	if m.Shape == "shot" || m.Shape == "charge" {
		origin = x.origin
	}
	origin = origin.Add(dir.Scale(m.Offset))
	duration := m.Active
	if m.ContinuousCharge {
		// All parts share the warning, origin and speed. Compute position
		// from the original lock, even if an earlier part missed or hit.
		duration *= m.Hits
		elapsed += (x.part - 1) * m.Gap
	}
	fraction := float64(max(0, elapsed+1)) / float64(duration)
	switch m.Shape {
	case "fan":
		return info.NewCircle(origin, m.Reach, dir, m.Angle), 0
	case "box":
		return info.NewRectangle(origin, m.Width, m.Reach, dir), 0
	case "sweep":
		angle := -m.Angle / 2
		if elapsed >= 0 {
			angle += float64(elapsed) / float64(max(1, m.Active-1)) * m.Angle
		}
		if x.part%2 == 0 {
			angle = -angle
		}
		d := dir.Rotate(info.DegreesToDirection(angle))
		if moltenAttack(e, m) && m.Angle == 360 {
			// The origin of the dragon's breath rotates with its mouth.
			origin = e.Pos().Add(d.Scale(m.Offset))
		}
		if elapsed >= 0 {
			e.behavior.dir = d
		}
		return info.NewRectangle(origin, m.Width, m.Reach, d), 0
	case "ring":
		if elapsed < 0 || moltenAttack(e, m) && m.After != "" {
			// The follow-up after the two slams is a stationary annulus.
			// Its centre stays hollow from the first active frame.
			return info.NewCircle(origin, m.Reach, dir, 360), max(0, m.Reach-m.Width)
		}
		r := m.Reach * fraction
		return info.NewCircle(origin, r, dir, 360), max(0, r-max(m.Width, m.Reach/float64(m.Active)))
	case "shot", "charge":
		// The near edge is the previous position. Check the entire travelled
		// interval, even if a single frame crosses the player's whole hitbox.
		autoCharge := m.Shape == "charge" && e.behavior.party.settings.Mode == "auto"
		reach := m.Reach
		if autoCharge {
			reach = e.behavior.chargeReach(x.origin, dir, reach)
		}
		if elapsed < 0 {
			return info.NewRectangle(origin, m.Width, reach, dir), 0
		}
		delta := m.Reach / float64(duration)
		a := origin.Add(dir.Scale(delta * float64(elapsed)))
		if m.Shape == "charge" {
			from := e.Pos()
			e.behavior.step(e, x.origin.Add(dir.Scale(min(reach, m.Reach*fraction))), delta)
			a = from.Add(dir.Scale(m.Offset))
			delta = from.Distance(e.Pos())
			if autoCharge {
				// A push or pull during the charge can change the actual path.
				if delta > 0 {
					dir = info.CalcDirection(from, e.Pos())
				}
				return info.NewRectangle(a, m.Width, delta, dir), 0
			}
		}
		return info.NewRectangle(a, m.Width, max(.01, delta), dir), 0
	}
	return info.NewCircle(origin, m.Reach, dir, 360), 0
}

// Count a contact only after checking collision and evasion. Keep the actual
// part number for logs, application ICDs, and follow-up events. The last
// specified multiplier remains in effect for longer unbroken sequences.
func (x *behaviorCast) hitPower() float64 {
	m := x.m
	if m.ContactFrames > 0 && x.contacts > 0 && len(m.PartPowers) > 0 {
		return m.partPower(min(x.contacts, m.PartPowers[len(m.PartPowers)-1].Part))
	}
	return m.partPower(x.part)
}

// Use the standard contact and avatar pipeline. In particular the attack is
// attached to the enemy key. No player snapshot, outgoing damage or reaction
// ICD is borrowed. Shields and before/after-hit listeners still see this hit.
func (b *behaviorState) impact(e *Enemy, x *behaviorCast, pattern info.AttackPattern) {
	c, m := e.Core, x.m
	who := c.Player.Active()
	result := &info.HostileReceipt{Actor: who, Reactive: m.Reactive}
	if !x.detached {
		result.InnerRadius = b.intent.Inner
	}
	if m.ContactFrames > 0 && !x.detached {
		if c.F-x.lastHit >= m.ContactFrames {
			x.contacts = 0
		}
		x.contacts++
		x.lastHit = c.F
	}
	damage := b.party.settings.Damage * x.hitPower()
	el := m.Element
	if x.detached {
		damage *= x.scale
	} else {
		damage *= e.EnemyATKMultiplier() * b.strength(e)
		el = b.element(e, m)
		if damage > 0 && (m.DebtPct > 0 || m.DebtMulti > 0) {
			result.DebtBefore = c.Player.ByIndex(who).CurrentHPDebt()
			if result.DebtBefore > 0 && m.DebtMulti > 0 {
				result.DebtMultiplier = m.DebtMulti
				damage *= m.DebtMulti
			}
		}
	}
	if damage > 0 {
		pattern.SkipTargets[info.TargettableEnemy] = true
		pattern.SkipTargets[info.TargettableGadget] = true
		atk := info.AttackEvent{
			Info:        info.AttackInfo{ActorIndex: who, Abil: m.Name, FromEnemy: true, SourceIsSim: true, DamageSrc: e.Key(), Element: el, FlatDmg: damage, PoiseDMG: m.Poise},
			SourceFrame: x.start, Snapshot: info.Snapshot{CharLvl: e.Level, SourceFrame: x.start},
			Hostile: result, Pattern: pattern,
		}
		// The same cast can contact several times. A dodge or a miss never
		// comes here, so neither can start the application cooldown.
		if m.Aura > 0 && el >= a.Pyro && el <= a.Cryo {
			result.Element = b.aura(e, x, who)
		}
		c.Combat.ApplyContacts(&atk, nil)
		if !x.detached && (m.DebtPct > 0 || m.DebtMulti > 0) {
			b.bindHunt(e, x, result)
		}
		if result.Element != nil && result.Element.Units > 0 && !c.Player.Fallen(who) && !m.Reactive {
			if p, ok := c.Combat.Player().(interface {
				ApplyCharacterAura(int, a.Element, info.Durability, int)
			}); ok {
				p.ApplyCharacterAura(who, el, info.Durability(m.Aura*25), 570)
				result.Element.Applied = m.Aura
			}
		} else if result.Element != nil && m.Reactive {
			b.aftermath(e, x, result)
		}
	}
	verdict := "命中"
	if damage <= 0 {
		verdict = "仅判定"
	} else if result.Absorbed > 0 && result.Lost <= 0 {
		verdict = "护盾吸收"
	}
	if !x.detached {
		b.intent.State = verdict
	}
	b.note(e, x, verdict, "", result)
}

// Log only transitions, never one event per movement frame.
type moveLog struct {
	AimSlot        int                  `json:"aimSlot,omitempty"`
	HitPower       *float64             `json:"hitPower,omitempty"`
	DebtBefore     float64              `json:"debtBefore,omitempty"`
	DebtAfter      float64              `json:"debtAfter,omitempty"`
	DebtMultiplier float64              `json:"debtMultiplier,omitempty"`
	Focus          string               `json:"focus,omitempty"`
	Contact        *info.HostileElement `json:"contact,omitempty"`
	Frame          int                  `json:"frame"`
	Field          bool                 `json:"field,omitempty"`
	Slot           int                  `json:"slot"`
	Target         int                  `json:"target"`
	Actor          int                  `json:"actor"`
	Enemy          string               `json:"enemy"`
	Node           string               `json:"node"`
	Name           string               `json:"name"`
	State          string               `json:"state"`
	Why            string               `json:"why,omitempty"`
	Start          int                  `json:"start"`
	Part           int                  `json:"part"`
	Element        string               `json:"element"`
	X              float64              `json:"x"`
	Y              float64              `json:"y"`
	AimX           float64              `json:"aimX"`
	AimY           float64              `json:"aimY"`
	Damage         float64              `json:"damage"`
	Absorbed       float64              `json:"absorbed"`
	Lost           float64              `json:"lost"`
}

func (b *behaviorState) note(e *Enemy, x *behaviorCast, state, why string, r *info.HostileReceipt) {
	c := e.Core
	if b.counters != nil {
		b.counters.record(c.F, state, r)
	}
	if c.Flags.LogDebug {
		aim := x.aim

		item := moveLog{AimSlot: x.aimSlot, Focus: x.focus.name, Frame: c.F, Slot: b.slot + 1, Target: int(e.Key()), Actor: c.Player.Active(), Enemy: b.profile.Name, Node: x.m.Node, Name: x.m.Name,
			State: state, Why: why, Start: x.start, Part: x.part, Element: b.element(e, x.m).String(),
			X: e.Pos().X, Y: e.Pos().Y, AimX: aim.X, AimY: aim.Y}
		if x.detached {
			item.X, item.Y = x.origin.X, x.origin.Y
			item.Element = x.m.Element.String()
			item.Field = true
		}
		if r != nil {
			item.Actor, item.Contact = r.Actor, r.Element
			if !x.detached && len(x.m.PartPowers) > 0 && (state == "命中" || state == "护盾吸收" || state == "仅判定") {
				v := x.hitPower()
				item.HitPower = &v
			}
			item.DebtBefore, item.DebtAfter, item.DebtMultiplier = r.DebtBefore, r.DebtAfter, r.DebtMultiplier
			if state == "生命流失" {
				item.Element = "none"
				item.Focus = ""
				item.AimSlot = 0
			}
			item.Damage, item.Absorbed, item.Lost = r.Amount, r.Absorbed, r.Lost
		}
		msg := fmt.Sprintf("%s · %s · %s", b.profile.Name, x.m.Name, state)
		if x.focus.name != "" {
			msg += " · 诱敌 " + x.focus.name
		}
		if item.Contact != nil && item.Contact.Name != "" {
			msg += " · " + item.Contact.Name
		}
		if why != "" {
			msg += " · " + why
		}
		if r != nil && r.Amount > 0 {
			msg += fmt.Sprintf(" · 吸收 %.0f · 扣血 %.0f", math.Round(r.Absorbed), math.Round(r.Lost))
		}
		c.Log.NewEvent(msg, glog.LogEnemyEvent, -1).Write("target", e.Key()).Write("enemyAction", item)
	}
	if !x.detached {
		b.signal(e, x, state, r)
	}
}
