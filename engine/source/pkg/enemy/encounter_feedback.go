// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// EncounterFinish only includes victory targets of native finite battles.
// A reconstituted target no longer counts as dead. Duck devices, training
// dummies and user-authored phases have independent end conditions.
func (e *Enemy) EncounterFinish() (required bool, frame int) {
	b := e.lab
	if b == nil || e.phase != nil || b.Rule == "duck" && b.idx != 0 {
		return false, -1
	}
	if !b.dead {
		return true, -1
	}
	return true, b.deathFrame
}

// A damage-displaying barrier can activate on-damage passives. The HP
// ledger, on the other hand, counts the actual HP loss only.
func (b *encounter) screenHit(at *info.AttackEvent, evt glog.Event, amount float64) {
	at.BarrierDamage = max(0, amount)
	if at.Lab != nil {
		at.Lab.Shielded = true
	}
	if at.Report != nil {
		at.Report.Absorbed = at.BarrierDamage
	}
	if evt != nil && at.BarrierDamage > 0 {
		evt.Write("display_damage", at.BarrierDamage).
			Write("shield_absorbed", at.BarrierDamage).
			Write("hp_before", b.hp).Write("hp_lost", 0.)
	}
}

// payBack apportions a capped shield backlash to the contributors, rather
// than crediting the last attacker or whoever happened to be active at expiry.
// The sum is fixed before emitting anything, including on an overkill.
func (b *encounter) payBack(e *Enemy, actor int) {
	credits := b.shares
	due := min(b.hp, b.recoil)
	b.shares, b.recoil = [4]float64{}, 0
	if b.Rule == "anchor" && due > 0 && e.Core.Flags.LogDebug {
		defer func() {
			if !b.dead {
				b.note(e, "反噬已结算 · 恢复本体承伤")
			}
		}()
	}
	total := 0.
	for _, v := range credits {
		total += v
	}
	if total <= 0 {
		b.returnDamage(e, actor, due)
		return
	}
	for i, v := range credits {
		if v <= 0 {
			continue
		}
		portion := due
		if total > v+1e-8 {
			portion = min(due, due*v/total)
		}
		b.returnDamage(e, i, portion)
		due -= portion
		total -= v
	}
}

// This is a direct loss on the finite encounter HP pool. Going through
// HandleAttack would roll crit/ICD again, trigger skills and recursively
// resolve the barrier. It must also settle if no future attack occurs.
func (b *encounter) returnDamage(e *Enemy, actor int, amount float64) {
	if amount <= 0 || math.IsNaN(amount) || b.dead || b.hp <= 0 {
		return
	}
	c := e.Core
	if actor < 0 || actor >= len(c.Player.Chars()) {
		actor = c.Player.Active()
	}
	before := b.hp
	damage := min(before, amount)
	b.hp = before - damage
	b.dead = b.hp <= 0
	if b.dead {
		b.deathFrame = c.F
		if b.Rule == "anchor" {
			b.clearWaveOnDefeat()
		}
	}
	name := "护罩反噬"
	if b.Rule == "duck" {
		name = "冲鸭机关 · 反击"
	}
	if b.Rule == "anchor" {
		name = "奋勇状态·急袭 · 反噬"
	}
	at := &info.AttackEvent{Info: info.AttackInfo{ActorIndex: actor, Abil: name, Element: a.NoElement,
		AttackTag: attacks.AttackTagNone, SourceIsSim: true, FlatDmg: damage}, SourceFrame: c.F, ContactFrame: c.F}
	c.Combat.TotalDamage += damage
	if c.Flags.LogDebug {
		c.Log.NewEvent(name, glog.LogDamageEvent, actor).
			Write("abil", name).Write("attack-tag", at.Info.AttackTag).Write("target", e.Key()).
			Write("ele", at.ElementID()).Write("source_frame", c.F).Write("crit", false).Write("amp", "").Write("cata", "").
			Write("damage", damage).Write("hp_before", before).Write("hp_lost", damage).Write("enemy_hp", b.hp).
			Write("encounter_feedback", true).Write("contact_x", e.Pos().X).Write("contact_y", e.Pos().Y).Write("lab_strike", at.MeasureHit(c.F, e, damage, false))
	}
	c.Events.Emit(event.OnDamageRecorded, e, at, damage, false)
	if b.dead {
		b.note(e, "击破目标")
		c.Events.Emit(event.OnTargetDied, e, at)
	}
}
