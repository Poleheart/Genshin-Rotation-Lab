package diona

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

// Characters shielded by Icy Paws have their Movement SPD increased by 10% and their Stamina Consumption decreased by 10%.
func (c *char) a1Init() {
	if c.Base.Ascension < 1 {
		return
	}
	c.Core.Player.AddStamPercentMod("diona-a1", -1, func(_ action.Action) (float64, bool) {
		if c.Core.Player.Shields.Get(shield.DionaSkill) != nil {
			return -0.1, false
		}
		return 0, false
	})
	for _, who := range c.Core.Player.Chars() {
		who.AddStatMod(character.StatMod{
			Base: modifier.NewBase("diona-a1-speed", -1), AffectedStat: attributes.MoveSpeed,
			Amount: func() []float64 {
				if c.Core.Player.Shields.Get(shield.DionaSkill) == nil {
					return nil
				}
				s := make([]float64, attributes.EndStatType)
				s[attributes.MoveSpeed] = .10
				return s
			},
		})
	}
}

// The penalty starts on entry. Remaining inside the mist does not renew it.
// Keep the cast position even when the primary target moves or disappears.
func (c *char) drunkenFarce(center info.Point) {
	if c.Base.Ascension < 4 {
		return
	}
	inside := map[info.TargetKey]bool{}
	end := c.Core.F + 750
	var scan func()
	scan = func() {
		for _, target := range c.Core.Combat.Enemies() {
			e, ok := target.(info.Enemy)
			if !ok || !e.IsAlive() {
				delete(inside, target.Key())
				continue
			}
			k := e.Key()
			now := e.Pos().Sub(center).MagnitudeSquared() <= 6.5*6.5
			if now && !inside[k] {
				e.AddEnemyATKMod(info.EnemyATKMod{Base: modifier.NewBase("diona-drunkards-farce", 900), Value: -.1})
			}
			inside[k] = now
		}
		if c.Core.F+1 < end {
			c.Core.Tasks.Add(scan, 1)
		}
	}
	scan()
}
