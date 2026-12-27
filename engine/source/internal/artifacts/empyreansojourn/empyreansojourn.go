// 遥天奉翠华引. Only the effects available in the 7.3 release.
package empyreansojourn

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func init() { core.RegisterSetFunc(keys.EmpyreanSojourn, NewSet) }

type Set struct{ count, index int }

func (s *Set) SetIndex(i int) { s.index = i }
func (s *Set) GetCount() int  { return s.count }
func (s *Set) Init() error    { return nil }

func NewSet(_ *core.Core, owner *character.CharWrapper, count int, _ map[string]int) (info.Set, error) {
	s := &Set{count: count}
	if count < 2 {
		return s, nil
	}
	er := make([]float64, attributes.EndStatType)
	er[attributes.ER] = .20
	owner.AddStatMod(character.StatMod{Base: modifier.NewBase("empyreansojourn-2pc", -1), AffectedStat: attributes.ER, Amount: func() []float64 { return er }})
	if count >= 4 {
		bonus := make([]float64, attributes.EndStatType)
		bonus[attributes.DmgP] = .25
		owner.AddAttackMod(character.AttackMod{Base: modifier.NewBase("empyreansojourn-4pc", -1), Amount: func(hit *info.AttackEvent, _ info.Target) []float64 {
			switch hit.Info.AttackTag {
			case attacks.AttackTagElementalArt, attacks.AttackTagElementalArtHold, attacks.AttackTagElementalBurst:
				return bonus
			}
			return nil
		}})
	}
	return s, nil
}
