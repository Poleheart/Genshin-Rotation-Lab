package eula

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func (c *char) c4() {
	m := make([]float64, attributes.EndStatType)
	m[attributes.DmgP] = 0.25
	c.AddAttackMod(character.AttackMod{
		Base: modifier.NewBase("eula-c4", -1),
		Amount: func(atk *info.AttackEvent, t info.Target) []float64 {
			if atk.Info.Abil != burstLightfallAbil && atk.Info.Abil != shatteredSword {
				return nil
			}

			x, ok := t.(*enemy.Enemy)
			if !ok || !x.HasHealthPool() {
				return nil
			}
			if x.HP()/x.MaxHP() >= 0.5 {
				return nil
			}
			return m
		},
	})
}
