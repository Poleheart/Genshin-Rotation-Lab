package amber

import (
	"fmt"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

const manualExplosionAbil = "Baron Bunny (Manual Explosion)"

type Bunny struct {
	*gadget.Gadget
	info.Reactable
	ae   *info.AttackEvent
	char *char
}

func (b *Bunny) HandleAttack(atk *info.AttackEvent) float64 {
	b.Core.Events.Emit(event.OnGadgetHit, b, atk)

	b.Core.Log.NewEvent(fmt.Sprintf("baron bunny hit by %s", atk.Info.Abil), glog.LogCharacterEvent, b.char.Index())

	b.PoiseDMGCheck(atk)
	b.ShatterCheck(atk)

	// TODO: Check if sucrose E or faruzan E on Bunny is 25 dur or 50 dur

	if atk.Info.Durability > 0 {
		atk.Info.Durability *= info.Durability(b.WillApplyEle(atk.Info.ICDTag, atk.Info.ICDGroup, atk.Info.ActorIndex))
		if atk.Info.Durability > 0 && atk.Info.Element != attributes.Physical {
			existing := b.ActiveAuraString()
			applied := atk.Info.Durability
			b.React(atk)
			if b.Core.Flags.LogDebug && atk.Reacted {
				b.Core.Log.NewEvent(
					"application",
					glog.LogElementEvent,
					atk.Info.ActorIndex,
				).
					Write("attack_tag", atk.Info.AttackTag).
					Write("applied_ele", atk.Info.Element.String()).
					Write("dur", applied).
					Write("abil", atk.Info.Abil).
					Write("target", "Bunny").
					Write("existing", existing).
					Write("after", b.ActiveAuraString())
			}
		}
	}

	// apply damage delay is only there to make sure aura gets applied at the end of current frame
	// however because we can only hold cryo, we'll only call this if atk is cryo and there
	// is durability left
	if atk.Info.Element != attributes.Cryo {
		return 0
	}
	if atk.Info.Durability < info.ZeroDur {
		return 0
	}
	if atk.Reacted {
		return 0
	}
	b.Core.Combat.Tasks.Add(func() {
		b.attachEle(atk)
	}, 0)
	return 0
}

func (b *Bunny) attachEle(atk *info.AttackEvent) {
	// check for ICD first
	existing := b.ActiveAuraString()
	applied := atk.Info.Durability
	b.AttachOrRefill(atk)
	if b.Core.Flags.LogDebug {
		b.Core.Log.NewEvent(
			"application",
			glog.LogElementEvent,
			atk.Info.ActorIndex,
		).
			Write("attack_tag", atk.Info.AttackTag).
			Write("applied_ele", atk.Info.Element.String()).
			Write("dur", applied).
			Write("abil", atk.Info.Abil).
			Write("target", "Bunny").
			Write("existing", existing).
			Write("after", b.ActiveAuraString())
	}
}

func (b *Bunny) React(a *info.AttackEvent) {
	// only check the ones possible
	switch a.Info.Element {
	case attributes.Electro:
		b.TryFrozenSuperconduct(a)
		b.TrySuperconduct(a)
	case attributes.Pyro:
		b.TryMelt(a)
	// Cryo cannot react because the only allowed aura is Cryo.
	// case attributes.Cryo:
	case attributes.Hydro:
		b.TryFreeze(a)
	case attributes.Anemo:
		b.TrySwirlCryo(a)
		b.TrySwirlFrozen(a)
	case attributes.Geo:
		b.TryCrystallizeCryo(a)
		b.TryCrystallizeFrozen(a)
	case attributes.Dendro:
	}
}

func (b *Bunny) Tick() {
	// this is needed since gadget tick
	b.Gadget.Tick()
	b.Reactable.Tick()
}

func (c *char) makeBunny(bunnyPos info.Point) *Bunny {
	b := &Bunny{}
	// The planar model does not push the landing point out of colliders.
	b.Gadget = gadget.New(c.Core, bunnyPos, 1, info.GadgetTypBaronBunny)
	b.Reactable = hacks.NewReactable(b, c.Core)

	b.Duration = 484

	b.char = c

	ai := info.AttackInfo{
		Abil:       "Baron Bunny",
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagElementalArt,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeBlunt,
		PoiseDMG:   260,
		Element:    attributes.Pyro,
		Durability: 50,
		Mult:       bunnyExplode[c.TalentLvlSkill()],
	}
	snap := c.Snapshot(&ai)
	b.ae = &info.AttackEvent{
		Info:        ai,
		SourceFrame: c.Core.F,
		Snapshot:    snap,
	}
	b.ae.Callbacks = append(b.ae.Callbacks, c.makeParticleCB())
	c.bunnies = append(c.bunnies, b)
	b.OnKill = b.explode
	b.OnExpiry = b.explode
	c.Core.Combat.AddGadget(b)
	return b
}

func (b *Bunny) explode() {
	// Explode
	b.char.Core.Log.NewEvent("amber exploding bunny", glog.LogCharacterEvent, b.char.Index()).
		Write("src", b.Src())
	b.ae.Pattern = combat.NewCircleHitOnTarget(b.Pos(), nil, 3)
	b.char.Core.QueueAttackEvent(b.ae, 1)

	// remove self from list of bunnies
	for i := 0; i < len(b.char.bunnies); i++ {
		if b.char.bunnies[i] == b {
			b.char.bunnies = append(b.char.bunnies[:i], b.char.bunnies[i+1:]...)
		}
	}
}

func (c *char) makeParticleCB() info.AttackCBFunc {
	done := false
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if done {
			return
		}
		done = true
		c.Core.QueueParticle(c.Base.Key.String(), 4, attributes.Pyro, c.ParticleDelay)
	}
}

func (c *char) manualExplode() {
	// do nothing if there are no bunnies
	if len(c.bunnies) == 0 {
		c.Core.Log.NewEvent("Did not find any Bunnies", glog.LogCharacterEvent, c.Index())
		return
	}
	// only explode the first bunny
	c.bunnies[0].ae.Info.Abil = manualExplosionAbil
	c.bunnies[0].Kill()
}

// Trigger each doll independently at its current position. Killing one
// removes it from c.bunnies while siblings are still being considered.
func (c *char) reactionExplode() {
	subscribe := func(kind event.Event, radius float64) {
		c.Core.Events.Subscribe(kind, func(args ...any) {
			if len(c.bunnies) == 0 {
				return
			}
			target, ok := args[0].(info.Target)
			if !ok || kind == event.OnOverload && target.Type() != info.TargettableEnemy {
				return
			}
			atk, ok := args[1].(*info.AttackEvent)
			if !ok || atk.Info.ActorIndex != c.Index() || atk.Info.AttackTag != attacks.AttackTagExtra {
				return
			}
			area := combat.NewCircleHitOnTarget(target.Pos(), nil, radius)
			for _, v := range slices.Clone(c.bunnies) {
				if v.IsAlive() && v.IsWithinArea(area) {
					v.ae.Info.Abil = manualExplosionAbil
					v.Kill()
				}
			}
		}, "amber-bunny-explode")
	}
	subscribe(event.OnOverload, 3)
	subscribe(event.OnBurgeon, 5)
}
