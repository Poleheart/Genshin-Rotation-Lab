// 肇史之遗. Sparks are earned by actions, even when every target is missed.
package epochaladvent

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const sparkKey = "epochaladvent-sparks"
const interval = 3 * 60

func init() { core.RegisterSetFunc(keys.EpochalAdvent, NewSet) }

type Set struct {
	count, index                     int
	core                             *core.Core
	owner                            *character.CharWrapper
	sparks, deadline, left, revision int
}

func (s *Set) SetIndex(i int) { s.index = i }
func (s *Set) GetCount() int  { return s.count }
func (s *Set) Init() error    { return nil }

// Only time on the field counts. A second spark does not reset the clock.
// Suspension preserves fractional progress and invalidates the old callback.
func (s *Set) arm(frames int) {
	s.revision++
	revision := s.revision
	s.deadline = s.core.F + frames
	s.core.Tasks.Add(func() {
		if s.revision != revision || s.sparks == 0 {
			return
		}
		s.sparks--
		s.owner.SetTag(sparkKey, s.sparks)
		if s.sparks > 0 {
			s.arm(interval)
		}
	}, frames)
}
func (s *Set) earn(_ ...any) {
	if s.core.Player.Active() != s.owner.Index() || s.sparks >= 2 {
		return
	}
	s.sparks++
	s.owner.SetTag(sparkKey, s.sparks)
	if s.sparks == 1 {
		s.arm(interval)
	}
}
func (s *Set) swap(args ...any) {
	if s.sparks == 0 {
		return
	}
	if args[0].(int) == s.owner.Index() {
		s.left = max(1, s.deadline-s.core.F)
		s.revision++
	} else if args[1].(int) == s.owner.Index() {
		s.arm(s.left)
	}
}
func (s *Set) bonus(ai info.AttackInfo) float64 {
	if s.sparks == 0 || ai.Element != attributes.Cryo {
		return 0
	}
	if ai.AttackTag.IsStellar() {
		return .40
	}
	return .20
}

func NewSet(c *core.Core, owner *character.CharWrapper, count int, _ map[string]int) (info.Set, error) {
	s := &Set{core: c, owner: owner, count: count}
	if count < 2 {
		return s, nil
	}
	atk := make([]float64, attributes.EndStatType)
	atk[attributes.ATKP] = .18
	owner.AddStatMod(character.StatMod{Base: modifier.NewBase("epochaladvent-2pc", -1), AffectedStat: attributes.ATKP, Amount: func() []float64 { return atk }})
	if count < 4 {
		return s, nil
	}
	id := "epochaladvent-4pc-" + owner.Base.Key.String()
	for _, trigger := range []event.Event{event.OnSkill, event.OnBurst, event.OnAttack} {
		c.Events.Subscribe(trigger, s.earn, id)
	}
	c.Events.Subscribe(event.OnCharacterSwap, s.swap, id)
	crit := make([]float64, attributes.EndStatType)
	owner.AddAttackMod(character.AttackMod{Base: modifier.NewBase(id, -1), Amount: func(hit *info.AttackEvent, _ info.Target) []float64 {
		extra := s.bonus(hit.Info)
		if extra == 0 {
			return nil
		}
		crit[attributes.CR] = extra
		return crit
	}})
	// Stellar Swirl evaluates each character's contribution before aggregation.
	c.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
		hit := args[1].(*info.AttackEvent)
		if hit.Info.ActorIndex == owner.Index() && hit.Info.AttackTag.IsStellarReact() {
			hit.Snapshot.Stats[attributes.CR] += s.bonus(hit.Info)
		}
	}, id)
	return s, nil
}
