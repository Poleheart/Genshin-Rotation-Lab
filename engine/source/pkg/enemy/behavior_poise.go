// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// This gauge belongs to the enemy. It neither borrows the player's poise
// nor replaces the game's existing frozen, petrified or shield gauges.
type guardState struct {
	stage       int
	remaining   float64 // at the latest debit, not rounded on individual ticks
	regenStart  int
	brokenUntil int
}

func (p *BehaviorProfile) validatePoise() error {
	if !phaseBound(p.PoiseLimit, 0, 100000) || !phaseBound(p.PoiseRegen, 0, 100000) ||
		p.PoiseBreak < 0 || p.PoiseBreak > 3600 || p.PoiseDelay < 0 || p.PoiseDelay > 10800 {
		return fmt.Errorf("敌人行为 %s 的韧性、恢复速度、延迟或破韧硬直超出范围", p.Node)
	}
	if (p.PoiseLimit > 0) != (p.PoiseBreak > 0) || (p.PoiseRegen > 0 && p.PoiseLimit == 0) ||
		(p.PoiseDelay > 0 && p.PoiseRegen == 0) {
		return fmt.Errorf("敌人行为 %s 的韧性上限与破韧硬直应同时启用，有恢复速度时才能设置恢复延迟", p.Node)
	}
	for i := range p.Moves {
		m := &p.Moves[i]
		if m.ArmorFrames < 0 || m.ArmorFrames > 10800 || m.ArmorFrames > 0 && (p.PoiseLimit == 0 || m.ArmorFrames > m.length()) {
			return fmt.Errorf("敌人招式 %s 的霸体帧需要启用韧性且不能超过出招总长", m.Node)
		}
	}
	return nil
}

func (b *behaviorState) initPoise() {
	if b.profile.PoiseLimit > 0 && b.party != nil && b.party.settings != nil && b.party.settings.Mode == "auto" {
		b.guard = &guardState{stage: 1, remaining: b.profile.PoiseLimit}
	}
}

func (b *behaviorState) poiseAt(f int) float64 {
	g, p := b.guard, b.profile
	if g.brokenUntil > 0 {
		if f >= g.brokenUntil {
			return p.PoiseLimit
		}
		return 0
	}
	return min(p.PoiseLimit, g.remaining+float64(max(0, f-g.regenStart))*p.PoiseRegen/60)
}

// A stage transition resets only this gauge. An independent scripted stun
// remains in force. Called both on tick and before contact to make the end
// of recovery inclusive even when hits are processed before enemy ticks.
func (b *behaviorState) updatePoise(e *Enemy) {
	g, f, limit := b.guard, e.Core.F, b.profile.PoiseLimit
	if stage := e.behaviorStage(); g.stage != stage {
		*g = guardState{stage: stage, remaining: limit}
		return
	}
	if g.remaining >= limit || b.poiseAt(f) < limit {
		return
	}
	reason := "韧性回满"
	if g.brokenUntil > 0 {
		reason = "破韧恢复"
	}
	before := b.poiseAt(f - 1)
	*g = guardState{stage: g.stage, remaining: limit}
	if e.IsAlive() {
		b.recordPoise(e, reason, 0, 0, before, limit, 0)
	}
}

func (b *behaviorState) damagePoise(e *Enemy, who int, input float64) {
	if !b.ready || input <= 0 || !phaseBound(input, 0, phaseLimit) {
		return
	}
	b.updatePoise(e)
	if b.disabled(e) != "" {
		return
	}
	g, f := b.guard, e.Core.F
	before := b.poiseAt(f)
	if x := b.current; x != nil && f >= x.start && f < min(x.endFrame(), x.start+x.m.ArmorFrames) {
		b.recordPoise(e, "霸体保护", who+1, input, before, before, x.start+x.m.ArmorFrames)
		return
	}
	if input < before {
		g.remaining = before - input
		g.regenStart = f + b.profile.PoiseDelay
		b.recordPoise(e, "削韧", who+1, input, before, g.remaining, 0)
		return
	}
	g.remaining, g.regenStart, g.brokenUntil = 0, 0, f+b.profile.PoiseBreak
	b.recordPoise(e, "破韧硬直", who+1, input, before, 0, 0)
	// A committed cast already started its cooldown. Cancelling does not
	// refund it, undo a contact or remove a previously detached field.
	b.cancel(e, "破韧硬直")
}

func (b *behaviorState) recordPoise(e *Enemy, reason string, source int, input, before, after float64, armorEnd int) {
	c, p, g := e.Core, b.profile, b.guard
	if !c.EnemyDecisions.Recording() || b.party.settings.OmitDecisions {
		return
	}
	f := c.F
	event := &labtrace.EnemyPoise{Source: source, Input: input, Before: before, After: after, Limit: p.PoiseLimit, ArmorEnd: armorEnd, BrokenUntil: g.brokenUntil}
	if p.PoiseRegen > 0 && after > 0 && after < p.PoiseLimit {
		event.Regen, event.RegenAt = p.PoiseRegen, g.regenStart
	}
	t := b.focus.point(c.Combat.Player().Pos())
	round := func(v float64) float64 { return math.Round(v*10000) / 10000 }
	row := labtrace.EnemyDecision{Frame: f, Slot: b.slot + 1, Target: int(e.Key()), Born: b.born, Actor: c.Player.Active(), Enemy: p.Name,
		State: "韧性", Why: reason, Poise: event, Focus: b.focus.name, FocusKey: b.focus.key, Distance: round(e.Pos().Distance(t)),
		HomeDistance: round(b.home.Distance(t)), HomeOffset: round(e.Pos().Distance(b.home)), Sight: p.Sight, Leash: p.Leash}
	if x := b.current; x != nil && f < x.endFrame() {
		row.Node, row.Name = x.m.Node, x.m.Name
		if end := x.start + x.m.Cooldown; end > f {
			event.CooldownEnd = end
		}
	}
	c.EnemyDecisions.Append(row)
}
