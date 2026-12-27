package lavawalker

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Set struct {
	Index int
	Count int
}

func (s *Set) SetIndex(idx int) { s.Index = idx }
func (s *Set) GetCount() int    { return s.Count }
func (s *Set) Init() error      { return nil }

func NewSet(c *core.Core, char *character.CharWrapper, count int, param map[string]int) (info.Set, error) {
	s := Set{Count: count}

	if count >= 2 {
		m := make([]float64, attributes.EndStatType)
		m[attributes.PyroRes] = .4
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBase("lavawalker-2pc", -1),
			AffectedStat: attributes.PyroRes,
			Amount:       func() []float64 { return m },
		})
	}
	if count >= 4 {
		m := make([]float64, attributes.EndStatType)
		m[attributes.DmgP] = 0.35
		char.AddAttackMod(character.AttackMod{
			Base: modifier.NewBase("lavawalker-4pc", -1),
			Amount: func(atk *info.AttackEvent, t info.Target) []float64 {
				r, ok := t.(core.Reactable)
				if !ok {
					return nil
				}

				if r.AuraContains(attributes.Pyro) {
					return m
				}
				return nil
			},
		})
	}

	return &s, nil
}
