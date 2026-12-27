package defenderswill

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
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

	// 2 Piece: DEF +30%
	if count >= 2 {
		m := make([]float64, attributes.EndStatType)
		m[attributes.DEFP] = 0.30
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBase("defenderswill-2pc", -1),
			AffectedStat: attributes.DEFP,
			Amount: func() []float64 {
				return m
			},
		})
	}
	if count >= 4 {
		// Wait for the complete team. Repeated elements grant the bonus once.
		c.Events.Subscribe(event.OnInitialize, func(...any) {
			m := make([]float64, attributes.EndStatType)
			for _, member := range c.Player.Chars() {
				key := attributes.ResistanceStat(member.Base.Element)
				if key != attributes.NoStat && key != attributes.PhysicalRes {
					m[key] = .30
				}
			}
			char.AddStatMod(character.StatMod{
				Base:   modifier.NewBase("defenderswill-4pc", -1),
				Amount: func() []float64 { return m },
			})
		}, "defenderswill-4pc-"+char.Base.Key.String())
	}
	return &s, nil
}
