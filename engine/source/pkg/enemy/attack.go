package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"log"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

var particleIDToElement = []attributes.Element{
	attributes.NoElement,
	attributes.Pyro,
	attributes.Hydro,
	attributes.Dendro,
	attributes.Electro,
	attributes.Anemo,
	attributes.Cryo,
	attributes.Geo,
}

func (e *Enemy) HandleAttack(atk *info.AttackEvent) float64 {
	if e.phase != nil && !e.IsAlive() || e.lab != nil && e.lab.dead {
		return 0
	}
	atk.BarrierDamage = 0
	// Remember the incarnation at contact. A hit crossing a phase boundary
	// or replacing a body must not deplete the new phase's poise.
	var guarded *behaviorState
	guardStage := 0
	if b := e.behavior; b != nil && b.guard != nil && atk.Info.PoiseDMG > 0 && !atk.Info.FromEnemy &&
		atk.Info.ActorIndex >= 0 && atk.Info.ActorIndex < 4 && !e.Petrified() && e.GetAuraDurability(info.ReactionModKeyFrozen) <= info.ZeroDur {
		guarded, guardStage = b, e.behaviorStage()
	}
	if e.behavior != nil && e.behavior.current != nil {
		defer e.behavior.check(e)
	}
	atk.ContactFrame = e.Core.F
	if e.Core.Flags.LogDebug {
		trace := info.LabDecision{}
		if atk.Lab != nil {
			trace = *atk.Lab
		}
		atk.Lab = &trace
		trace.Snapshot = atk.Snapshot.SourceFrame
		if trace.Intended == 0 {
			trace.Intended = float64(atk.Info.Durability) / 25
		}
	}
	if e.Core.Elements != nil {
		e.beginElement(atk, false)
	}
	if t := e.Core.Trace; t != nil {
		defer t.Push(labtrace.Entry{Kind: "hit", Actor: atk.Info.ActorIndex, Target: labtrace.I(int(e.Key())), Hit: t.Hit(), Key: atk.Info.Abil, Value: labtrace.N(atk.SourceFrame), Unit: "frame"})()
	}
	if r := e.Core.Rules; r != nil {
		atk.Rule = r.Begin(e.Core.F, atk.Info.ActorIndex, int(e.Key()))
		ruleContext(atk)
		if e.Core.Trace != nil {
			atk.Rule.TraceSnapshot(atk.Snapshot.SourceFrame)
		}
	}
	grpMult := 1.0
	if !atk.Info.SourceIsSim && !elementReactionRequest(atk) {
		grpMult = e.GroupTagDamageMult(atk.Info.ICDTag, atk.Info.ICDGroup, atk.Info.ActorIndex)
	}
	if grpMult > 0 {
		e.Core.Combat.Events.Emit(event.OnEnemyHit, e, atk)
	}

	// the damage log keeps pointers to values that are only known further down; allocate
	// them only when logging so the hit path does not heap allocate them
	var logged *damageLogValues

	evt := e.Core.Combat.Log.NewEvent(atk.Info.Abil, glog.LogDamageEvent, atk.Info.ActorIndex)
	if t := e.Core.Trace; t != nil {
		t.LinkDamage()
	}
	if e.Core.Flags.LogDebug {
		logged = &damageLogValues{}
		evt.Write("lab_detail", atk.Lab)
		evt.Write("target", e.Key()).Write("contact_x", e.Pos().X).Write("contact_y", e.Pos().Y).
			Write("attack-tag", atk.Info.AttackTag).
			Write("ele", atk.ElementID()).
			Write("damage", &logged.dmg).
			Write("crit", &logged.crit).
			Write("amp", &logged.amp).
			Write("cata", &logged.cata).
			Write("abil", atk.Info.Abil).
			Write("source_frame", atk.SourceFrame)
		evt.WriteBuildMsg(atk.Snapshot.Logs...)
	}

	if !atk.Info.SourceIsSim && !elementReactionRequest(atk) {
		if atk.Info.ActorIndex < 0 {
			log.Println(atk)
		}
		preDmgModDebug := e.Core.Combat.Team.CombatByIndex(atk.Info.ActorIndex).ApplyAttackMods(atk, e)
		if e.Core.Flags.LogDebug {
			evt.Write("pre_damage_mods", preDmgModDebug)
		}
	}

	var probe *sceneProbe
	if e.phase != nil && e.phase.body != nil {
		probe = e.phase.body.observe(atk)
	}
	dmg, crit, applied := e.attack(atk, evt, grpMult)
	if probe != nil {
		probe.close()
	}
	row := atk.Rule
	if row != nil {
		row.Formula = dmg
		row.Crit = crit
	}
	// Target-bound changes happen after the direct formula, before the lab
	// applies shields, caps and HP. Reactions have their own settlement.
	if fields := e.Core.Combat.Fields; fields != nil {
		if group, _ := directCategory(atk, grpMult); group == rules.Direct {
			dmg = fields.Direct(e, atk.Info.ActorIndex, dmg)
		}
	}
	var labBefore, labAfter float64
	finite := e.phase != nil || e.lab != nil
	lethal := false
	if s := e.phase; s != nil {
		raw := dmg
		stage, taken := s.label, s.taken
		applies := s.dynamic && !(s.immuneUntil > 0 && e.Core.F < s.immuneUntil)
		if atk.Lab != nil && s.immuneUntil > 0 && e.Core.F < s.immuneUntil {
			atk.Lab.Immune = true
		}
		var h phaseHit
		if probe != nil {
			h = s.body.resolve(dmg, probe)
		} else {
			h = s.resolve(e, dmg, atk.Info.Arkhe)
		}
		dmg = h.lost
		labBefore, labAfter = h.before, h.before-h.lost
		lethal = h.lost > 0 && labAfter == 0
		if row != nil {
			row.HasHP = true
			row.HPDelta = dmg
			row.After = dmg
		}
		if e.Core.Flags.LogDebug {
			if s.generation > 0 {
				evt.Write("phase_name", s.name).Write("phase_slot", s.index+1).Write("phase_generation", s.generation)
				if s.owner != nil {
					evt.Write("phase_owner", s.owner.Key())
				}
			}
			if applies {
				evt.Write("phase_rate", taken).Write("phase_hit", raw*(1+taken)).Write("phase_at_hit", stage)
			}
			evt.Write("raw_hit", raw).Write("enemy_hp", labAfter).Write("enemy_gauge", s.shield).
				Write("phase_role", s.role()).Write("phase_label", s.label).Write("shield_absorbed", h.absorbed).
				Write("hp_before", h.before).Write("hp_lost", h.lost)
		}
	} else if e.lab != nil {
		// Lab encounters own a separate HP pool and resolve it at hit time.
		// The normal gcsim target remains a timer even for a finite boss.
		hp := e.lab.hp
		dmg = e.lab.hit(e, atk, dmg, applied, evt)
		labBefore, labAfter = hp, e.lab.hp
		// Only the first crossing kills the current life. A timed target can
		// still receive later packets, or revive and be defeated again.
		lethal = hp > 0 && e.lab.dead && labAfter <= 0
		if row != nil {
			row.HasHP = true
			row.HPDelta = hp - e.lab.hp
		}
	} else if row != nil {
		row.After = dmg
	}

	if guarded != nil && guarded == e.behavior && guardStage == e.behaviorStage() && !lethal && dmg > 0 && grpMult > 0 {
		guarded.damagePoise(e, atk.Info.ActorIndex, atk.Info.PoiseDMG)
	}
	if row != nil && e.Core.Flags.LogDebug {
		if e.Core.Rules.Detail {
			evt.Write("rule_trace", row)
		} else {
			// Retain only routing counts and diagnostics without a node trace.
			evt.Write("rule_path", row.Kind)
			if row.Error != "" {
				evt.Write("rule_error", row.Error)
			}
		}
	}
	// delay damage event to end of the frame
	device := e.lab != nil && e.lab.duck != nil && e.lab.idx > 0
	e.Core.Combat.Tasks.Add(func() {
		// Resolve the target before applying damage. The killing hit
		// still counts, whereas a deferred call on a removed target cannot
		// spend a pending provision or transfer it to another target.
		if row != nil && (row.Target != int(e.Key()) || e.phase == nil && !e.IsAlive()) {
			row.DetachTarget()
		}
		// apply the damage
		hp := e.hp
		actualDmg := e.applyDamage(atk, dmg)
		if e.Core.Elements != nil {
			e.elementSettle(atk, actualDmg)
		}
		if lethal {
			e.Core.Events.Emit(event.OnTargetDied, e, atk)
		}
		if out := atk.Report; out != nil {
			if finite {
				out.HasHP = true
				out.HPDelta = labBefore - labAfter
			} else if e.Core.Flags.DamageMode {
				out.HasHP = true
				out.HPDelta = hp - e.hp
			}
		}
		if row != nil {
			row.SettleDamage(actualDmg)
			row.Dealt = actualDmg
			if !finite && row.HasHP {
				row.HPDelta = hp - e.hp
			}
		}
		if t := e.Core.Trace; t != nil {
			line := labtrace.Entry{Kind: "dealt", Actor: atk.Info.ActorIndex, Key: "实际伤害", Value: labtrace.N(actualDmg), Native: labtrace.N(dmg), Unit: "damage"}
			if finite {
				line.Before = labtrace.N(labBefore)
				line.After = labtrace.N(labAfter)
			} else if e.Core.Flags.DamageMode {
				line.Before = labtrace.N(hp)
				line.After = labtrace.N(e.hp)
			} else {
				line.Note = "无限生命木桩，未扣除生命值"
			}
			t.Put(line)
		}
		// A device is a real combat target. Its hits, reactions and callbacks
		// are intact, but only direct boss HP loss and subsequent collisions
		// contribute to the boss damage ledger.
		recorded := actualDmg
		if device {
			recorded = 0
		}
		e.Core.Combat.TotalDamage += recorded
		// The existing log entry is on the contact clock. Store the exact
		// settlement alongside it, without emitting another event or polling stats.
		if logged != nil {
			evt.Write("lab_strike", atk.MeasureHit(e.Core.F, e, recorded, crit))
			if row != nil && len(row.Contributions) > 0 {
				evt.Write("lab_contributions", row.Contributions)
			}
		}
		e.Core.Combat.Events.Emit(event.OnDamageRecorded, e, atk, recorded, crit)
		// Damage dealt to a barrier can trigger Favonius/Sacrificial, etc.
		// It is explicitly separate from HP lost and from a later backlash.
		contactDmg := actualDmg
		if atk.BarrierDamage > 0 {
			contactDmg = atk.BarrierDamage
		}
		e.Core.Combat.Events.Emit(event.OnEnemyDamage, e, atk, contactDmg, crit)
		// callbacks
		cb := info.AttackCB{
			Target:      e,
			AttackEvent: atk,
			Damage:      contactDmg,
			IsCrit:      crit,
		}
		for _, f := range atk.Callbacks {
			f(cb)
		}
	}, 0)

	// the log event points at these fields, so setting them here updates the log
	if logged != nil {
		logged.dmg = dmg
		if device {
			logged.dmg = 0
		}
		logged.crit = crit
		if atk.Info.Amped {
			logged.amp = string(atk.Info.AmpType)
		}
		if atk.Info.Catalyzed {
			logged.cata = string(atk.Info.CatalyzedType)
		}
	}
	// Both the original hit and its HP delta are final at this point. A
	// backlash must not be attributed to the last direct hit or crit twice.
	if e.lab != nil && e.lab.recoil > 0 {
		e.lab.payBack(e, atk.Info.ActorIndex)
	}
	return dmg
}

// damageLogValues holds the damage log values that are set after the log event is written
type damageLogValues struct {
	dmg  float64
	crit bool
	amp  string
	cata string
}

// loggedAuras returns the active auras for the application logs, or nil when logging is
// disabled, so hits don't format aura names that nothing reads
func (e *Enemy) loggedAuras() []string {
	if !e.Core.Flags.LogDebug {
		return nil
	}
	return e.ActiveAuraString()
}

func (e *Enemy) attack(atk *info.AttackEvent, evt glog.Event, grpMult float64) (float64, bool, float64) {
	// if target is frozen prior to attack landing, set impulse to 0
	// let the break freeze attack to trigger actual impulse
	if e.Petrified() || e.GetAuraDurability(info.ReactionModKeyFrozen) > info.ZeroDur {
		atk.Info.NoImpulse = true
	}

	// check poise dmg and then shatter first
	if original, ok := e.Reactable.(interface{ OriginalImpact(*info.AttackEvent) bool }); !ok || !original.OriginalImpact(atk) {
		e.PoiseDMGCheck(atk)
		e.ShatterCheck(atk)
	}

	applied := e.resolveApplication(atk)

	damage, isCrit := e.calc(atk, evt, grpMult)

	// check for hitlag
	if e.Core.Combat.EnableHitlag {
		willapply := true
		if atk.Info.HitlagOnHeadshotOnly {
			willapply = atk.Info.HitWeakPoint
		}
		dur := atk.Info.HitlagHaltFrames
		if e.Core.Flags.DefHalt && atk.Info.CanBeDefenseHalted {
			dur += 3.6
		}
		dur = math.Ceil(dur)
		if willapply && dur > 0 {
			// apply hit lag to enemy
			e.ApplyHitlag(atk.Info.HitlagFactor, dur)
			// also apply hitlag to reactable
			// e.Reactable.ApplyHitlag(atk.Info.HitlagFactor, dur)
		}
	}

	// check for particle drops
	count, element := e.tryHPDropParticle()
	if count > 0 {
		e.Core.Log.NewEvent("particle hp threshold triggered", glog.LogEnemyEvent, atk.Info.ActorIndex)
		e.Core.Tasks.Add(
			func() {
				e.Core.Player.DistributeParticle(character.Particle{
					Source: "hp_drop",
					Num:    count,
					Ele:    element,
				})
			},
			100, // TODO: should be subject to global delay maybe??
		)
	}

	return damage, isCrit, applied
}

func (e *Enemy) tryHPDropParticle() (float64, attributes.Element) {
	// use particle drops from the enemy profile
	if e.prof.ParticleDrops != nil {
		if e.particleDropIndex >= len(e.prof.ParticleDrops) {
			return 0, attributes.NoElement
		}
		info := e.prof.ParticleDrops[e.particleDropIndex]
		if (e.HP() / e.MaxHP()) > info.HpPercent {
			return 0, attributes.NoElement
		}
		e.particleDropIndex++
		// 22010017: 1 particle geo
		if info.DropId <= 22010000 || info.DropId >= 22010100 {
			return 0, attributes.NoElement
		}
		count := (info.DropId / 10) % 10 // 2nd digit is particle count
		if count <= 0 {
			return 0, attributes.NoElement
		}
		element := particleIDToElement[info.DropId%10] // 1st digit is particle type
		return float64(count), element
	}

	// use particle drops from gcsl
	if e.prof.ParticleDropThreshold <= 0 {
		return 0, attributes.NoElement
	}
	next := int(e.damageTaken / e.prof.ParticleDropThreshold)
	if next <= e.lastParticleDrop {
		return 0, attributes.NoElement
	}
	// check the count too
	count := next - e.lastParticleDrop
	e.lastParticleDrop = next
	return e.prof.ParticleDropCount * float64(count), e.prof.ParticleElement
}

func (e *Enemy) applyDamage(atk *info.AttackEvent, damage float64) float64 {
	// The phase graph already settled this hit, including a possible death.
	if (e.phase != nil || e.lab != nil && e.lab.duck != nil) && !e.IsAlive() {
		return damage
	}
	if e.dummy != nil && e.dummy.Fixed {
		defer e.refreshDummy()
	}
	// record dmg
	// do not let hp become negative because this function can be called multiple times in same frame
	actualDmg := min(damage, e.hp) // do not let dmg be greater than remaining enemy hp
	e.hp -= actualDmg
	e.damageTaken += actualDmg // TODO: do we actually need this?

	// check if target is dead
	if e.Core.Flags.DamageMode && e.hp <= 0 {
		e.Kill()
		e.Core.Combat.RefreshFields()
		e.Core.Events.Emit(event.OnTargetDied, e, atk)
		return actualDmg
	}

	// apply auras
	if atk.Info.Durability > 0 && !atk.Reacted && atk.Info.Element != attributes.Physical {
		// check for ICD first
		existing := e.loggedAuras()
		applied := atk.Info.Durability
		e.AttachOrRefill(atk)
		if e.Core.Flags.LogDebug {
			e.Core.Log.NewEvent(
				"application",
				glog.LogElementEvent,
				atk.Info.ActorIndex,
			).
				Write("attack_tag", atk.Info.AttackTag).
				Write("applied_ele", atk.ElementID()).
				Write("dur", applied).
				Write("abil", atk.Info.Abil).
				Write("target", e.Key()).
				Write("existing", existing).
				Write("after", e.ActiveAuraString())
		}
	}
	// just return damage without considering enemy hp here for both:
	// - damage mode if target not dead (otherwise would have entered the death if statement)
	// - duration mode (no concept of killing blow)
	return damage
}

// ApplyElementOnly uses the same aura and reaction path as a hit, without a
// damage event, crit roll, damage modifiers, hit callbacks or HP bookkeeping.
func (e *Enemy) ApplyElementOnly(atk *info.AttackEvent) {
	if e.lab != nil && e.lab.dead {
		return
	}
	if e.phase != nil && !e.IsAlive() {
		return
	}
	if e.Core.Elements != nil {
		e.beginElement(atk, true)
	}
	var probe *sceneProbe
	if e.phase != nil && e.phase.body != nil {
		probe = e.phase.body.observe(atk)
	}
	applied := e.resolveApplication(atk)
	if e.lab != nil && applied > 0 {
		e.lab.applyOnly(e, atk, applied)
	}
	if probe != nil {
		probe.close()
		e.phase.body.resolve(0, probe)
	}
	e.Core.Combat.Tasks.Add(func() {
		if e.IsAlive() && !atk.Reacted && atk.Info.Durability > 0 {
			e.AttachOrRefill(atk)
		}
		if e.dummy != nil && e.dummy.Fixed {
			e.refreshDummy()
		}
	}, 0)
}

// Return the gauge applied by this particular attack. React can synchronously
// emit another hit, so the amount must never be stored on the shared enemy.
func (e *Enemy) resolveApplication(atk *info.AttackEvent) float64 {
	checkBurningICD := func() {
		// special global ICD for Burning DMG
		if atk.Info.ICDTag != attacks.ICDTagBurningDamage {
			return
		}
		// checks for ICD on all the other characters as well
		for i := range e.Core.Player.Chars() {
			if i == atk.Info.ActorIndex {
				continue
			}
			// burning durability wiped out to 0 if any of the other char still on icd re burning dmg
			atk.Info.Durability *= info.Durability(e.WillApplyEle(atk.Info.ICDTag, atk.Info.ICDGroup, i))
		}
	}
	// check tags
	if atk.Info.Durability > 0 {
		// check for ICD first
		incoming := atk.Info.Durability
		atk.Info.Durability *= info.Durability(e.WillApplyEle(atk.Info.ICDTag, atk.Info.ICDGroup, atk.Info.ActorIndex))
		checkBurningICD()
		if lab := atk.Lab; lab != nil {
			if lab.Intended == 0 {
				lab.Intended = float64(incoming) / 25
			}
			if lab.Group == "" {
				e.DescribeICD(lab, atk.Info.ICDTag, atk.Info.ICDGroup, atk.Info.ActorIndex)
			}
			if atk.Info.Durability <= 0 {
				lab.Suppressed = "native"
			}
		}
		if atk.Info.Durability <= 0 && e.Core.Elements != nil {
			e.elementBlocked(atk, incoming)
		}
		if atk.Info.Durability > 0 && atk.Info.Element != attributes.Physical {
			existing := e.loggedAuras()
			applied := atk.Info.Durability
			e.React(atk)
			if atk.ElementRule != nil && atk.ElementRule.Blocked {
				if atk.Lab != nil {
					atk.Lab.Suppressed = "rules"
				}
				return 0
			}
			if e.phase != nil && e.phase.body != nil {
				if p := e.phase.body.probe; p != nil && p.a == atk {
					p.applied = float64(applied) / 25
				}
			}
			if atk.Lab != nil {
				atk.Lab.Applied = float64(applied) / 25
				atk.Lab.Reacted = atk.Reacted
			}
			if out := atk.Report; out != nil {
				out.Applied = true
				out.Reacted = atk.Reacted
			}
			if e.Core.Flags.LogDebug && atk.Reacted {
				e.Core.Log.NewEvent(
					"application",
					glog.LogElementEvent,
					atk.Info.ActorIndex,
				).
					Write("attack_tag", atk.Info.AttackTag).
					Write("applied_ele", atk.ElementID()).
					Write("dur", applied).
					Write("abil", atk.Info.Abil).
					Write("target", e.Key()).
					Write("existing", existing).
					Write("after", e.ActiveAuraString())
			}
			return float64(applied) / 25
		}
	}
	return 0
}
