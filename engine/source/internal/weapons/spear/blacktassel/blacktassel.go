package blacktassel

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Weapon struct{ Index int }

func (w *Weapon) SetIndex(idx int) { w.Index = idx }
func (w *Weapon) Init() error      { return nil }

func NewWeapon(c *core.Core, char *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	r := float64(p.Refine)
	m := make([]float64, attributes.EndStatType)
	m[attributes.DmgP] = 0.30 + 0.10*r
	char.AddAttackMod(character.AttackMod{
		Base: modifier.NewBase("black-tassel", -1),
		Amount: func(_ *info.AttackEvent, t info.Target) []float64 {
			if e, ok := t.(*enemy.Enemy); ok && e.IsSlime() {
				return m
			}
			return nil
		},
	})
	return &Weapon{}, nil
}
