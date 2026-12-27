package dendrocore

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

const (
	BloomMultiplier      = 2
	BurgeonMultiplier    = 3
	HyperbloomMultiplier = 3
	Delay                = 30
)

type Gadget struct {
	*gadget.Gadget
	srcFrame    int
	CharIndex   int
	bountiful   bool
	burstRadius float64
	hit, origin int
}

func (s *Gadget) LabGadget() (string, int) {
	if s.bountiful {
		return "丰穰之核", s.CharIndex
	}
	return "草原核", s.CharIndex
}

func New(c *core.Core, shp info.Shape, a *info.AttackEvent) *Gadget {
	s := &Gadget{
		srcFrame:  c.F,
		CharIndex: a.Info.ActorIndex,
	}

	if a.ElementRule != nil {
		s.hit = a.ElementRule.Hit
		s.origin = a.ElementRule.Target
	}
	circ, ok := shp.(*info.Circle)
	if !ok {
		panic("rectangle target hurtbox is not supported for dendro core spawning")
	}

	// for simplicity, seeds spawn randomly at radius + 0.5
	r := circ.Radius() + c.Elements.Param("core", "extra", .5)
	s.Gadget = gadget.New(c, info.CalcRandomPointFromCenter(circ.Pos(), r, r, c.Rand), 2, info.GadgetTypDendroCore)
	s.Duration = c.Elements.Frames("core", "duration", 300)

	char := s.Core.Player.ByIndex(a.Info.ActorIndex)

	explode := func(reason string) func() {
		return func() {
			delay := c.Elements.Frames("core", "delay", 1)
			s.recordCore("coreEnd", reason, s.CharIndex, s.Core.F+delay)
			radius := c.Elements.Param("core", "radius", 5)
			var modify func(*info.AttackInfo)
			if s.bountiful {
				radius = s.burstRadius
				// Keep AttackTagBloom for general Bloom bonuses. The ICD tag
				// distinguishes this particular source of Bloom damage.
				modify = func(ai *info.AttackInfo) { ai.ICDTag = attacks.ICDTagBountifulCoreDamage }
				if c.Flags.LogDebug {
					c.Log.NewEvent("bountiful core burst", glog.LogElementEvent, char.Index()).Write("core_id", s.Key())
				}
			}
			s.Core.Tasks.Add(func() {
				ai, snap := newBloomAttack(char, s, modify, c.Elements.Param("core", "power", BloomMultiplier))
				ap := combat.NewCircleHitOnTarget(s, nil, radius)
				c.QueueAttackWithSnap(ai, snap, ap, 0)

				// self damage
				ai.Abil += info.SelfDamageSuffix
				ai.FlatDmg = s.Core.Elements.Param("core", "self", .02) * ai.FlatDmg
				ap.SkipTargets[info.TargettablePlayer] = false
				ap.SkipTargets[info.TargettableEnemy] = true
				ap.SkipTargets[info.TargettableGadget] = true
				c.QueueAttackWithSnap(ai, snap, ap, 0)

				if modify != nil {
					return
				}
				c.Log.NewEvent(
					"dendro core "+reason,
					glog.LogElementEvent,
					char.Index(),
				).Write("src", s.Src())
			}, delay)
		}
	}
	s.OnExpiry = explode("expired")
	s.OnKill = explode("killed")

	return s
}

// Record the live post-conversion duration and actual object key. Observing
// a core never creates a second request or rolls another spawn position.
func (s *Gadget) RecordBirth(target int) {
	s.origin = target
	name := "bloom"
	if s.bountiful {
		name = "bountiful"
	}
	s.recordCore("coreBirth", name, s.CharIndex, s.Core.F+s.Duration)
}
func (s *Gadget) recordCore(kind, reason string, actor, due int) {
	if session := s.Core.Elements; session != nil && session.Debug {
		session.Emit(rules.ElementRecord{Kind: kind, Reason: reason, Frame: s.Core.F, SourceFrame: s.srcFrame, Parent: s.hit,
			Owner: s.CharIndex + 1, Actor: actor, Target: s.origin, Object: int(s.Key()), Due: due, Element: "dendro"})
	}
}

// MakeBountiful mutates the live core in place. Other subscribers of the same
// creation event must see this core, including a later non-explosive conversion.
// Do not reset the creation frame, reassign the owner or consume a second slot.
func (s *Gadget) MakeBountiful(duration int, radius float64) {
	s.bountiful, s.burstRadius, s.Duration = true, radius, duration
	if s.Core.Flags.LogDebug {
		s.Core.Log.NewEvent("bountiful core created", glog.LogElementEvent, s.CharIndex).
			Write("core_id", s.Key()).Write("expiry", s.Core.F+duration)
	}
}

func (s *Gadget) Bountiful() bool { return s.bountiful }

func (s *Gadget) Tick() {
	// this is needed since gadget tick
	s.Gadget.Tick()
}

func (s *Gadget) HandleAttack(atk *info.AttackEvent) float64 {
	s.Core.Events.Emit(event.OnGadgetHit, s, atk)
	s.Attack(atk, nil)
	return 0
}

// Evaluate the actual contact on the core, including its birth attack. This
// is not a second hit on the enemy that produced the core.
func (s *Gadget) matchTrigger(atk *info.AttackEvent) (float64, bool) {
	session := s.Core.Elements
	if atk.Info.Element != attributes.Pyro && atk.Info.Element != attributes.Electro {
		return 0, false
	}
	for _, row := range session.Original().Routes(atk.Info.Element.String() + ".core") {
		in, rec := s.Core.OriginalInputs(atk, int(s.Key()), atk.Info.Durability)
		rec.Kind, rec.Path, rec.Rule, rec.Reaction, rec.Aura = "stockSkip", rules.OriginalMatch, row.ID, row.Reaction, "core"
		rec.Parent, rec.Object, rec.Owner = s.hit, int(s.Key()), s.CharIndex+1
		if s.bountiful {
			in["bountiful"] = 1
		}
		if row.Disabled {
			if session.Detail {
				rec.Reason = "disabled"
				session.Emit(rec)
			}
			continue
		}
		v := session.Compute(row.Program, in, &rec)
		if !v.Allowed {
			if session.Detail {
				rec.Reason = "gate"
				session.Emit(rec)
			}
			continue
		}
		rec.Kind, rec.Applied, rec.Coefficient = "stock", true, v.Aux
		rec.Due = s.Core.F + session.Frames(row.Reaction, "delay", 1)
		session.Emit(rec)
		return v.Aux, true
	}
	return 0, false
}
func (s *Gadget) Attack(atk *info.AttackEvent, evt glog.Event) (float64, bool) {
	var scale float64
	if s.Core.Elements.Original() != nil {
		var ok bool
		scale, ok = s.matchTrigger(atk)
		if !ok {
			return 0, false
		}
	} else {
		if s.bountiful || atk.Info.Durability < info.ZeroDur {
			return 0, false
		}
		if atk.Info.Element == attributes.Electro {
			scale = HyperbloomMultiplier
		} else {
			scale = BurgeonMultiplier
		}
	}

	char := s.Core.Player.ByIndex(atk.Info.ActorIndex)
	// only contact with pyro/electro to trigger burgeon/hyperbloom accordingly
	switch atk.Info.Element {
	case attributes.Electro:
		delay := s.Core.Elements.Frames("hyperbloom", "delay", 60)
		s.recordCore("coreEnd", "hyperbloom", char.Index(), s.Core.F+delay)
		// trigger hyperbloom targets the nearest enemy
		// it can also do damage to player in small aoe
		s.Core.Tasks.Add(func() {
			ai, snap := newHyperbloomAttack(char, s, scale)
			// queue dmg nearest enemy within radius 15
			enemy := s.Core.Combat.ClosestEnemyWithinArea(combat.NewCircleHitOnTarget(s.Gadget, nil, s.Core.Elements.Param("hyperbloom", "search", 15)), nil)
			if enemy != nil {
				ap := combat.NewCircleHitOnTarget(enemy, nil, s.Core.Elements.Param("hyperbloom", "radius", 1))
				s.Core.QueueAttackWithSnap(ai, snap, ap, 0)

				// also queue self damage
				ai.Abil += info.SelfDamageSuffix
				ai.FlatDmg = s.Core.Elements.Param("core", "self", .02) * ai.FlatDmg
				ap.SkipTargets[info.TargettablePlayer] = false
				ap.SkipTargets[info.TargettableEnemy] = true
				ap.SkipTargets[info.TargettableGadget] = true
				s.Core.QueueAttackWithSnap(ai, snap, ap, 0)
			}
		}, delay)

		s.OnKill = nil
		s.Kill()
		s.Core.Events.Emit(event.OnHyperbloom, s, atk)
		s.Core.Log.NewEvent(
			"hyperbloom triggered",
			glog.LogElementEvent,
			char.Index(),
		).
			Write("dendro_core_char", s.CharIndex).
			Write("dendro_core_src", s.Src())
	case attributes.Pyro:
		delay := s.Core.Elements.Frames("burgeon", "delay", 1)
		s.recordCore("coreEnd", "burgeon", char.Index(), s.Core.F+delay)
		// trigger burgeon, aoe dendro damage
		// self damage
		s.Core.Tasks.Add(func() {
			ai, snap := newBurgeonAttack(char, s, scale)
			ap := combat.NewCircleHitOnTarget(s, nil, s.Core.Elements.Param("burgeon", "radius", 5))
			s.Core.QueueAttackWithSnap(ai, snap, ap, 0)

			// queue self damage
			ai.Abil += info.SelfDamageSuffix
			ai.FlatDmg = s.Core.Elements.Param("core", "self", .02) * ai.FlatDmg
			ap.SkipTargets[info.TargettablePlayer] = false
			ap.SkipTargets[info.TargettableEnemy] = true
			ap.SkipTargets[info.TargettableGadget] = true
			s.Core.QueueAttackWithSnap(ai, snap, ap, 0)
		}, delay)

		s.OnKill = nil
		s.Kill()
		s.Core.Events.Emit(event.OnBurgeon, s, atk)
		s.Core.Log.NewEvent(
			"burgeon triggered",
			glog.LogElementEvent,
			char.Index(),
		).
			Write("dendro_core_char", s.CharIndex).
			Write("dendro_core_src", s.Src())
	default:
		return 0, false
	}

	return 0, false
}

func reactionDamage(char *character.CharWrapper, src info.Target, ai info.AttackInfo, em float64) (float64, info.Snapshot) {
	if v, ok := src.(*Gadget); ok {
		return v.Core.TransformDamage(char, ai, em, src.Key())
	}
	return combat.CalcReactionDmg(char.Base.Level, char, ai, em)
}

func NewBloomAttack(char *character.CharWrapper, src info.Target, modify func(*info.AttackInfo)) (info.AttackInfo, info.Snapshot) {
	return newBloomAttack(char, src, modify, BloomMultiplier)
}

func newBloomAttack(char *character.CharWrapper, src info.Target, modify func(*info.AttackInfo), power float64) (info.AttackInfo, info.Snapshot) {
	em := char.Stat(attributes.EM)
	ai := info.AttackInfo{
		ActorIndex:       char.Index(),
		DamageSrc:        src.Key(),
		Element:          attributes.Dendro,
		AttackTag:        attacks.AttackTagBloom,
		ICDTag:           attacks.ICDTagBloomDamage,
		ICDGroup:         attacks.ICDGroupReactionA,
		StrikeType:       attacks.StrikeTypeDefault,
		Abil:             string(info.ReactionTypeBloom),
		IgnoreDefPercent: 1,
	}
	if modify != nil {
		modify(&ai)
	}
	flatdmg, snap := reactionDamage(char, src, ai, em)
	ai.FlatDmg = power * flatdmg
	return ai, snap
}

func NewBurgeonAttack(char *character.CharWrapper, src info.Target) (info.AttackInfo, info.Snapshot) {
	return newBurgeonAttack(char, src, BurgeonMultiplier)
}

func newBurgeonAttack(char *character.CharWrapper, src info.Target, power float64) (info.AttackInfo, info.Snapshot) {
	em := char.Stat(attributes.EM)
	ai := info.AttackInfo{
		ActorIndex:       char.Index(),
		DamageSrc:        src.Key(),
		Element:          attributes.Dendro,
		AttackTag:        attacks.AttackTagBurgeon,
		ICDTag:           attacks.ICDTagBurgeonDamage,
		ICDGroup:         attacks.ICDGroupReactionA,
		StrikeType:       attacks.StrikeTypeDefault,
		Abil:             string(info.ReactionTypeBurgeon),
		IgnoreDefPercent: 1,
	}
	flatdmg, snap := reactionDamage(char, src, ai, em)
	ai.FlatDmg = power * flatdmg
	return ai, snap
}

func NewHyperbloomAttack(char *character.CharWrapper, src info.Target) (info.AttackInfo, info.Snapshot) {
	return newHyperbloomAttack(char, src, HyperbloomMultiplier)
}

func newHyperbloomAttack(char *character.CharWrapper, src info.Target, power float64) (info.AttackInfo, info.Snapshot) {
	em := char.Stat(attributes.EM)
	ai := info.AttackInfo{
		ActorIndex:       char.Index(),
		DamageSrc:        src.Key(),
		Element:          attributes.Dendro,
		AttackTag:        attacks.AttackTagHyperbloom,
		ICDTag:           attacks.ICDTagHyperbloomDamage,
		ICDGroup:         attacks.ICDGroupReactionA,
		StrikeType:       attacks.StrikeTypeDefault,
		Abil:             string(info.ReactionTypeHyperbloom),
		IgnoreDefPercent: 1,
	}
	flatdmg, snap := reactionDamage(char, src, ai, em)
	ai.FlatDmg = power * flatdmg
	return ai, snap
}

func (s *Gadget) SetDirection(trg info.Point) {}
func (s *Gadget) SetDirectionToClosestEnemy() {}
func (s *Gadget) CalcTempDirection(trg info.Point) info.Point {
	return info.DefaultDirection()
}
