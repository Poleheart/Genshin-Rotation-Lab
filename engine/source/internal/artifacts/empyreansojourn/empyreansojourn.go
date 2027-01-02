// 遥天奉翠华引. The party bonus requires Enlightened traits (7.4).
package empyreansojourn

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func init() { core.RegisterSetFunc(keys.EmpyreanSojourn, NewSet) }

type Set struct{ count, index int }

func (s *Set) SetIndex(i int) { s.index = i }
func (s *Set) GetCount() int  { return s.count }
func (s *Set) Init() error    { return nil }

func skillOrBurst(tag attacks.AttackTag) bool {
	switch tag {
	case attacks.AttackTagElementalArt, attacks.AttackTagElementalArtHold, attacks.AttackTagElementalBurst:
		return true
	}
	return false
}

func NewSet(c *core.Core, owner *character.CharWrapper, count int, params map[string]int) (info.Set, error) {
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
			if skillOrBurst(hit.Info.AttackTag) {
				return bonus
			}
			return nil
		}})
		if mask := params["enlightened"]; mask > 0 && mask < 16 {
			watchParty(c, owner, mask)
		}
	}
	return s, nil
}

func watchParty(c *core.Core, owner *character.CharWrapper, mask int) {
	// One slot per recipient, shared across all wearers. Register on damage
	// so the hit that activates the effect does not benefit retroactively.
	bonus := make([]float64, attributes.EndStatType)
	for _, stat := range []attributes.Stat{
		attributes.PyroP, attributes.HydroP, attributes.CryoP, attributes.ElectroP,
		attributes.AnemoP, attributes.GeoP, attributes.DendroP,
	} {
		bonus[stat] = .30
	}
	c.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		if _, ok := args[0].(*enemy.Enemy); !ok {
			return
		}
		hit := args[1].(*info.AttackEvent)
		if hit.Info.ActorIndex != owner.Index() || !skillOrBurst(hit.Info.AttackTag) {
			return
		}
		for _, member := range c.Player.Chars() {
			if mask&(1<<member.Index()) == 0 {
				continue
			}
			member.AddStatMod(character.StatMod{
				Base:         modifier.NewBase("empyreansojourn-enlightened", 10*60).ShareSlot(),
				AffectedStat: attributes.NoStat,
				Amount:       func() []float64 { return bonus },
			})
		}
	}, fmt.Sprintf("empyreansojourn-4pc-%d", owner.Index()))
}
