package core

import (
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// PlayerContact delivers a zero-damage attack to a party member. It does
// not absorb shields, fake an HP loss or apply an aura. Each of those
// operations has its own conditions and is handled separately by the caller.
func (c *Core) PlayerContact(index int, ai info.AttackInfo) {
	if index < 0 || index >= len(c.Player.Chars()) || c.Player.Fallen(index) {
		return
	}
	hit := &info.AttackEvent{Info: ai, SourceFrame: c.F}
	hit.Snapshot.SourceFrame = c.F
	c.Events.Emit(event.OnPlayerHit, index, hit)
	c.Events.Emit(event.OnPlayerStruck, index, hit, 0.0, 0.0, 0.0)
}

// FixedPlayerHit applies an already calculated amount before shields. Its
// contact cannot collect a second round of damage reduction. The settled
// hit must still notify effects that react to taking damage, even when the
// target is off field and the active character is somebody else.
func (c *Core) FixedPlayerHit(index int, hit *info.AttackEvent, amount float64) {
	p := c.Player
	if index < 0 || index >= len(p.Chars()) || p.Fallen(index) || amount <= 0 {
		return
	}
	c.Events.Emit(event.OnPlayerHit, index, hit)
	left := p.Shields.OnDamage(index, p.Active(), amount, hit.Info.Element)
	absorbed, hp := max(0, amount-left), p.ByIndex(index).CurrentHP()
	var lost float64
	if left > 0 {
		lost = p.Drain(info.DrainInfo{ActorIndex: index, Abil: hit.Info.Abil, Amount: left, External: true})
	}
	c.Events.Emit(event.OnPlayerStruck, index, hit, amount, absorbed, max(0, min(hp, lost)))
}

func (c *Core) QueueAttackWithSnap(
	a info.AttackInfo,
	s info.Snapshot,
	p info.AttackPattern,
	dmgDelay int,
	callbacks ...info.AttackCBFunc,
) {
	if dmgDelay < 0 {
		panic("dmgDelay cannot be less than 0")
	}
	ae := info.AttackEvent{
		Info:        a,
		Pattern:     p,
		Snapshot:    s,
		SourceFrame: c.F,
	}
	// add callbacks only if not nil
	for _, f := range callbacks {
		if f != nil {
			ae.Callbacks = append(ae.Callbacks, f)
		}
	}
	c.labInput(&ae)
	c.queueDmg(&ae, dmgDelay)
}

// Some native normals are deployable for hitlag purposes. A normal's
// input identity must not depend on whether it freezes the attacker's clock.
func (c *Core) normalOrigin(a *info.AttackEvent) *info.NormalAttempt {
	i := a.Info.ActorIndex
	if c.Player == nil || a.Normal != nil || i < 0 || i >= len(c.Player.Chars()) || a.Info.SourceIsSim || a.Info.FromEnemy {
		return nil
	}
	if a.Info.IsDeployable && a.Info.AttackTag != attacks.AttackTagNormal &&
		!slices.Contains(a.Info.AdditionalTags, attacks.AttackTagWrioSSCN5) {
		return nil
	}
	return c.Player.ByIndex(i).LabOrigin
}

func (c *Core) labInput(a *info.AttackEvent) {
	if n := c.normalOrigin(a); n != nil {
		a.Normal = n
	}
	if c.LabRequest != 0 && a.Lab == nil && a.Info.ActorIndex == c.Player.Active() && !a.Info.SourceIsSim {
		a.Lab = &info.LabDecision{Request: c.LabRequest}
	}
}

func (c *Core) QueueAttackEvent(ae *info.AttackEvent, dmgDelay int) {
	if (c.LabRequest != 0 && ae.Lab == nil) || c.normalOrigin(ae) != nil {
		local := *ae
		c.labInput(&local)
		ae = &local
	}
	c.queueDmg(ae, dmgDelay)
}

func (c *Core) QueueAttack(
	a info.AttackInfo,
	p info.AttackPattern,
	snapshotDelay int,
	dmgDelay int,
	callbacks ...info.AttackCBFunc,
) {
	// panic if dmgDelay < snapshotDelay; this should not happen. if it happens then there's something wrong with the
	// character's code
	if dmgDelay < snapshotDelay {
		panic("dmgDelay cannot be less than snapshotDelay")
	}
	if dmgDelay < 0 {
		panic("dmgDelay cannot be less than 0")
	}
	// create attackevent
	ae := info.AttackEvent{
		Info:        a,
		Pattern:     p,
		SourceFrame: c.F,
	}
	// add callbacks only if not nil
	for _, f := range callbacks {
		if f != nil {
			ae.Callbacks = append(ae.Callbacks, f)
		}
	}

	c.labInput(&ae)
	switch {
	case snapshotDelay < 0:
		// snapshotDelay < 0 means we don't need a snapshot; optimization for reaction
		// damage essentially
		c.queueDmg(&ae, dmgDelay)
	case snapshotDelay == 0:
		c.generateSnapshot(&ae)
		c.queueDmg(&ae, dmgDelay)
	default:
		// use add task ctrl to queue; no need to track here
		c.Tasks.Add(func() {
			c.generateSnapshot(&ae)
			c.queueDmg(&ae, dmgDelay-snapshotDelay)
		}, snapshotDelay)
	}
}

// This code here should probably be handled in player not core
// since it's a convenience function wrapped around queuedamage
//
// does it make sense for core to have any knowledge of teams? probably not??
func (c *Core) generateSnapshot(a *info.AttackEvent) {
	a.Snapshot = c.Player.ByIndex(a.Info.ActorIndex).Snapshot(&a.Info)
}

func (c *Core) queueDmg(a *info.AttackEvent, delay int) {
	c.QueueSelectedAttack(a, delay, nil)
}

// QueueSelectedAttack carries an optional diagnostic snapshot through the
// same queue as any other attack. Only blueprints pre-resolve target sets.
func (c *Core) QueueSelectedAttack(a *info.AttackEvent, delay int, selection *spatial.Selection) {
	// Custom launches already captured just after their prepare callback.
	// Ordinary native attacks start their flight once the attack is queued.
	if c.Rules != nil && a.ModAttack == 0 {
		frozen := c.Rules.Capture(c.F, a.Info.ActorIndex, 0, 0)
		if frozen.Any() || a.ModLaunch.Any() {
			copy := *a
			copy.ModLaunch = frozen
			a = &copy
		}
	}
	if delay == 0 {
		c.applyQueued(a, selection)
		return
	}
	c.Tasks.Add(func() { c.applyQueued(a, selection) }, delay)
}

// Resolve a moving hitbox once, before observers, collision, or any
// callbacks. Leave the launch frame, stat snapshot, and target locks intact.
func (c *Core) applyQueued(a *info.AttackEvent, selection *spatial.Selection) {
	// Immediate procs, explosions and reactions caused by the collision are
	// not a second hit of the normal. Suspend the dispatch context while
	// resolving damage, then restore it for the next primary hit.
	if a.Normal != nil && c.Player != nil {
		actor := c.Player.ByIndex(a.Info.ActorIndex)
		if prior := actor.LabOrigin; prior != nil {
			actor.LabOrigin = nil
			defer func() { actor.LabOrigin = prior }()
		}
	}
	if area := a.Pattern.AtImpact; area != nil {
		a.Pattern.Shape = area(c.Combat.Player()).Shape
		a.Pattern.AtImpact = nil
	}
	if c.Sight != nil {
		c.AimStream(a)
		if scan, ok := c.MarkScan(a.Pattern.ViewFrames); ok {
			a.Order, selection = c.ViewTargets(scan)
			a.Pattern.Selected = map[info.TargetKey]info.Target{}
			for _, t := range a.Order {
				a.Pattern.Selected[t.Key()] = t
			}
			a.Pattern.SelectionOnly = true
		}
	}
	if selection == nil && c.Steering != nil && c.Steering.TrySweep(a, nil) {
		return
	}
	c.Combat.ApplyObserved(a, selection)
}
