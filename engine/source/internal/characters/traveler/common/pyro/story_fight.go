package pyro

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// Only the story fight against Gosoythoth grants these extra effects.
// It is distinct from both the world boss and permanent Traveler unlocks.
func (c *Traveler) storyFightInit() {
	if !c.gosoythoth || c.Base.Cons < 1 {
		return
	}
	const story = "travelerpyro-gosoythoth-"
	active := c.nightsoulState.HasBlessing
	buff := make([]float64, attributes.EndStatType)
	buff[attributes.ATKP] = .4
	buff[attributes.DamageTaken] = -.4
	if c.Base.Cons >= 6 {
		buff[attributes.MoveSpeed] = .2
	}
	c.AddStatMod(character.StatMod{
		Base: modifier.NewBase(story+"blessing", -1), Amount: func() []float64 {
			if active() {
				return buff
			}
			return nil
		},
	})
	c.Core.Player.AddConditionalPoise(c.Index(), story+"guard", .5, active)
	if c.Base.Cons >= 2 {
		c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
			e, ok := args[0].(*enemy.Enemy)
			a := args[1].(*info.AttackEvent)
			if !ok || !active() || a.Info.ActorIndex != c.Index() || a.Info.Element != attributes.Pyro {
				return
			}
			// Alternate the refreshed slot per target. The last hit is always
			// the newest live stack, even if the other stack has since expired.
			const first = story + "last-a"
			key := story + "res-a"
			if e.StatusIsActive(first) {
				e.DeleteStatus(first)
				key = story + "res-b"
			} else {
				e.AddStatus(first, 360, true)
			}
			e.AddResistMod(info.ResistMod{Base: modifier.NewBaseWithHitlag(key, 360), Ele: attributes.Pyro, Value: -.20})
		}, story+"shred")
	}
	if c.Base.Cons >= 3 {
		permanent := make([]float64, attributes.EndStatType)
		permanent[attributes.PyroP] = .4
		if c.Base.Cons >= 5 {
			permanent[attributes.CR] = .2
			permanent[attributes.CD] = .4
		}
		c.AddStatMod(character.StatMod{Base: modifier.NewBase(story+"constant", -1), Amount: func() []float64 { return permanent }})
	}
	if c.Base.Cons >= 4 {
		c.Core.Events.Subscribe(event.OnBurst, func(...any) {
			if c.Core.Player.Active() != c.Index() {
				return
			}
			c.Core.Player.Heal(info.HealInfo{Caller: c.Index(), Target: -1, Type: info.HealTypePercent, Message: "燎灼的烈火", Src: .4, Bonus: c.Stat(attributes.Heal)})
			for tick := 1; tick <= 10; tick++ {
				c.Core.Tasks.Add(func() { c.AddEnergy("燎灼的烈火", 4) }, tick*60)
			}
		}, story+"heal")
	}
	if c.Base.Cons < 6 {
		return
	}
	c.Core.Player.AddStamPercentMod(story+"stamina", -1, func(_ action.Action) (float64, bool) {
		if c.Core.Player.Active() == c.Index() && active() {
			return -.30, false
		}
		return 0, false
	})
	slash := func(...any) {
		if c.Core.Player.Active() != c.Index() || !active() {
			return
		}
		ai := info.AttackInfo{ActorIndex: c.Index(), Abil: "永燃的圣火 · 流火", AttackTag: attacks.AttackTagNone, AdditionalTags: []attacks.AttackTag{attacks.AttackTagNightsoul},
			ICDTag: attacks.ICDTagNone, ICDGroup: attacks.ICDGroupDefault, StrikeType: attacks.StrikeTypeDefault, Element: attributes.Pyro, IgnoreInfusion: true, Durability: 25, Mult: .96}
		c.Core.QueueAttack(ai, combat.NewBoxHitOnTarget(c.Core.Combat.Player(), nil, 2.5, 8), 12, 12)
	}
	c.Core.Events.Subscribe(event.OnAttack, slash, story+"attack")
	c.Core.Events.Subscribe(event.OnChargeAttack, slash, story+"charge")
}
