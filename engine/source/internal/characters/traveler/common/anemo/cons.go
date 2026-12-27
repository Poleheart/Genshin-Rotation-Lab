package anemo

import (
	"github.com/genshinsim/gcsim/internal/template/vacuum"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func (c *Traveler) vortex(duration int) {
	if c.Base.Cons >= 4 {
		c.AddStatus("amc-c4-guard", duration, false)
	}
	if c.Base.Cons < 1 {
		return
	}
	vacuum.Start(c.Core, 1, duration, func(i int) info.Point {
		p := c.Core.Combat.Player()
		return p.Pos().Add(p.Direction().Scale(1.2))
	}, func(i, weight int) vacuum.Field {
		if i >= 66 && weight > 100 {
			return vacuum.Field{}
		}
		return vacuum.Field{Radius: 5, Inner: .5, Strength: 4, Attenuation: 2}
	})
}

func (c *Traveler) c4() {
	c.Core.Player.AddConditionalPoise(c.Index(), "amc-c4-guard", .5, func() bool {
		return c.StatusDuration("amc-c4-guard") > 0
	})
	c.Core.Events.Subscribe(event.OnPlayerHit, func(args ...any) {
		if len(args) < 3 || args[0].(int) != c.Index() || c.StatusDuration("amc-c4-guard") <= 0 {
			return
		}
		x, ok := args[2].(*info.IncomingHit)
		if !ok || x == nil {
			return
		}
		switch args[1].(*info.AttackEvent).Info.AttackTag {
		case attacks.AttackTagBloom, attacks.AttackTagBountifulCore, attacks.AttackTagBurgeon, attacks.AttackTagHyperbloom:
			return
		}
		x.Change -= .10
	}, "amc-c4-guard")
}

func (c *Traveler) c2() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.ER] = .16

	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBase("amc-c2", -1),
		AffectedStat: attributes.ER,
		Amount: func() []float64 {
			return m
		},
	})
}

func c6cb(ele attributes.Element) func(a info.AttackCB) {
	return func(a info.AttackCB) {
		e, ok := a.Target.(*enemy.Enemy)
		if !ok {
			return
		}
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag("amc-c6-"+ele.String(), 600),
			Ele:   ele,
			Value: -0.20,
		})
	}
}
