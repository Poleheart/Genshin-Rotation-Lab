package kuki

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// C4:
// When the Normal, Charged, or Plunging Attacks of the character affected by Shinobu's Grass Ring of Sanctification hit opponents,
//
//	a Thundergrass Mark will land on the opponent's position and deal AoE Electro DMG based on 9.7% of Shinobu's Max HP.
//
// This effect can occur once every 5s.
func (c *char) c4() {
	// TODO: idk if the damage is instant or not
	const c4IcdKey = "kuki-c4-icd"
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		ae := args[1].(*info.AttackEvent)
		trg := args[0].(info.Target)
		// ignore if C4 on icd
		if c.StatusDuration(c4IcdKey) > 0 {
			return
		}
		// On normal,charge and plunge attack
		if ae.Info.AttackTag != attacks.AttackTagNormal && ae.Info.AttackTag != attacks.AttackTagExtra && ae.Info.AttackTag != attacks.AttackTagPlunge {
			return
		}
		// make sure the person triggering the attack is on field still
		if ae.Info.ActorIndex != c.Core.Player.Active() {
			return
		}
		if c.Core.Status.Duration(ringKey) == 0 {
			return
		}
		c.AddStatus(c4IcdKey, 300, true) // 5s * 60

		// TODO:frames for this and ICD tag
		ai := info.AttackInfo{
			ActorIndex: c.Index(),
			Abil:       "Thundergrass Mark (C4)",
			AttackTag:  attacks.AttackTagElementalArt,
			ICDTag:     attacks.ICDTagNone,
			ICDGroup:   attacks.ICDGroupDefault,
			StrikeType: attacks.StrikeTypeDefault,
			Element:    attributes.Electro,
			Durability: 25,
			Mult:       0,
			FlatDmg:    c.MaxHP() * 0.097,
		}
		c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(trg, nil, 2), 5, 5, c.particleCB())
	}, "kuki-c4")
}

// C6:
// When Kuki Shinobu takes lethal DMG, this instance of DMG will not take her down.
// This effect will automatically trigger when her HP reaches 1 and will trigger once every 60s.
// When Shinobu's HP drops below 25%, she will gain 150 Elemental Mastery for 15s. This effect will trigger once every 60s.
func (c *char) c6() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.EM] = 150
	const (
		guard   = "kuki-c6-protection"
		mastery = "kuki-c6-mastery"
	)
	// Protect only an otherwise fatal loss. The mastery cooldown has no
	// bearing on the floor, including a hit taken at exactly one HP.
	c.Core.Events.Subscribe(event.OnLossCheck, func(args ...any) {
		x := args[0].(*player.Loss)
		if x.Target == c.Index() && c.StatusDuration(guard) == 0 && x.AvoidFatal(1, x.Remaining+1) {
			x.Follow = func() { c.AddStatus(guard, 3600, false) }
		}
	}, guard)
	// Test this transaction's threshold crossing after the floor is applied.
	c.Core.Events.Subscribe(event.OnLossSettled, func(args ...any) {
		x := args[0].(*player.Loss)
		if x.Target != c.Index() || x.HP < .25*x.MaxHP || x.Actual <= 0 || c.CurrentHP() <= 0 ||
			c.CurrentHPRatio() >= .25 || c.StatusDuration(mastery) > 0 {
			return
		}
		c.AddStatus(mastery, 3600, false)
		c.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag("kuki-c6", 900),
			AffectedStat: attributes.EM,
			Amount:       func() []float64 { return m },
		})
	}, mastery)
}
