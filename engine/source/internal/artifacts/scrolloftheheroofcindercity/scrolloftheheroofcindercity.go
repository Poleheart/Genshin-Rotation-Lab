package scrolloftheheroofcindercity

import (
	"fmt"
	"slices"

	"github.com/genshinsim/gcsim/internal/template/nightsoul"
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

	c             *core.Core
	char          *character.CharWrapper
	buff          []float64
	nightsoulBuff []float64
}

func (s *Set) SetIndex(idx int) { s.Index = idx }
func (s *Set) GetCount() int    { return s.Count }
func (s *Set) Init() error      { return nil }

func (s *Set) buffCB(elements [2]attributes.Element, gadgetEmit bool) func(args ...any) {
	return func(args ...any) {
		trg := args[0].(info.Target)
		if gadgetEmit && trg.Type() != info.TargettableGadget {
			return
		}
		if !gadgetEmit && trg.Type() != info.TargettableEnemy {
			return
		}

		ae := args[1].(*info.AttackEvent)
		if ae.Info.ActorIndex != s.char.Index() {
			return
		}

		hasNightsoul := s.char.StatusIsActive(nightsoul.NightsoulBlessingStatus)
		for _, other := range s.c.Player.Chars() {
			for _, ele := range elements {
				if ele == attributes.NoElement {
					continue
				}
				stat := attributes.EleToDmgP(ele)
				other.AddStatMod(character.StatMod{
					Base:         modifier.NewBaseWithHitlag(fmt.Sprintf("scroll-4pc-%v", ele), 15*60).ShareSlot(),
					AffectedStat: stat,
					Amount: func() []float64 {
						clear(s.buff)
						s.buff[stat] = 0.12
						return s.buff
					},
				})

				if !hasNightsoul {
					continue
				}
				other.AddStatMod(character.StatMod{
					Base:         modifier.NewBaseWithHitlag(fmt.Sprintf("scroll-4pc-nightsoul-%v", ele), 20*60).ShareSlot(),
					AffectedStat: stat,
					Amount: func() []float64 {
						clear(s.nightsoulBuff)
						s.nightsoulBuff[stat] = 0.28
						return s.nightsoulBuff
					},
				})
			}
		}
	}
}

func NewSet(c *core.Core, char *character.CharWrapper, count int, param map[string]int) (info.Set, error) {
	s := Set{
		Count:         count,
		c:             c,
		char:          char,
		buff:          make([]float64, attributes.EndStatType),
		nightsoulBuff: make([]float64, attributes.EndStatType),
	}
	// 2 Piece: When a nearby party member triggers a Nightsoul Burst, the equipping
	// character regenerates 6 Elemental Energy.
	if count >= 2 {
		c.Combat.Events.Subscribe(event.OnNightsoulBurst, func(args ...any) {
			char.AddEnergy("scroll-2pc", 6)
		}, fmt.Sprintf("scroll-2pc-%v", char.Base.Key.String()))
	}
	// 4 Piece: After the equipping character triggers a reaction related to their
	// Elemental Type, all nearby party members gain a 12% Elemental DMG Bonus for
	// the Elemental Types involved in the elemental reaction for 15s. If the
	// equipping character is in the Nightsoul's Blessing state when triggering this
	// effect, all nearby party members gain an additional 28% Elemental DMG Bonus
	// for the Elemental Types involved in the elemental reaction for 20s. The
	// equipping character can trigger this effect while off-field, and the DMG bonus
	// from Artifact Sets with the same name do not stack.
	if count >= 4 {
		for evt := event.ReactionEventStartDelim + 1; evt < event.ReactionEventEndDelim; evt++ {
			elements := info.ReactionBonusElements(evt)
			if elements[0] == attributes.NoElement || !slices.Contains(elements[:], char.Base.Element) {
				continue
			}
			gadget := evt == event.OnBurgeon || evt == event.OnHyperbloom
			c.Combat.Events.Subscribe(evt, s.buffCB(elements, gadget), fmt.Sprintf("scroll-4pc-%v-%v", evt, char.Base.Key.String()))
		}
	}

	return &s, nil
}
