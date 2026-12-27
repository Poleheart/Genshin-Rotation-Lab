package nighttimewhispersintheechoingwoods

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Set struct {
	Index      int
	core       *core.Core
	char       *character.CharWrapper
	generation int
	moonUntil  int
	graceUntil int
	Count      int
}

func (s *Set) SetIndex(idx int) { s.Index = idx }
func (s *Set) GetCount() int    { return s.Count }
func (s *Set) Init() error      { return nil }

func NewSet(c *core.Core, char *character.CharWrapper, count int, param map[string]int) (info.Set, error) {
	s := Set{
		core:  c,
		char:  char,
		Count: count,
	}

	if count >= 2 {
		m := make([]float64, attributes.EndStatType)
		m[attributes.ATKP] = 0.18
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBase("nighttimewhispers-2pc", -1),
			AffectedStat: attributes.ATKP,
			Amount: func() []float64 {
				return m
			},
		})
	}

	if count >= 4 {
		c.Events.Subscribe(event.OnShieldBreak, s.OnShieldBreak(), fmt.Sprintf("nighttimewhispers-4pc-%v", char.Base.Key.String()))
		c.Events.Subscribe(event.OnCharacterSwap, s.OnCharacterSwap(), fmt.Sprintf("nighttimewhispers-4pc-%v", char.Base.Key.String()))
		c.Events.Subscribe(event.OnSkill, s.OnSkill(), fmt.Sprintf("nighttimewhispers-4pc-%v", char.Base.Key.String()))
	}

	return &s, nil
}

func (s *Set) crystal() bool {
	shd := s.core.Player.Shields.Get(shield.Crystallize)
	return shd != nil && shd.Expiry() > s.core.F
}

func (s *Set) OnShieldBreak() func(args ...any) {
	return func(args ...any) {
		if args[0].(shield.Shield).Type() == shield.Crystallize && s.core.Player.Active() == s.char.Index() {
			s.graceUntil = s.core.F + 60
		}
	}
}

func (s *Set) OnCharacterSwap() func(args ...any) {
	return func(args ...any) {
		prev, active := args[0].(int), args[1].(int)
		switch s.char.Index() {
		case active:
			s.generation++
			s.moondriftTicker(s.generation)
		case prev:
			s.generation++
			if s.crystal() {
				s.graceUntil = s.core.F + 60
			}
			s.moonUntil = min(s.moonUntil, s.core.F+60)
		}
	}
}

const bonusKey = "nighttimewhispers-4pc"

func (s *Set) OnSkill() func(args ...any) {
	m := make([]float64, attributes.EndStatType)
	return func(args ...any) {
		if s.core.Player.Active() != s.char.Index() {
			return
		}
		s.char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag(bonusKey, 10*60),
			AffectedStat: attributes.GeoP,
			Amount: func() []float64 {
				m[attributes.GeoP] = 0.20
				protected := s.core.Player.Active() == s.char.Index() && s.crystal()
				if protected || s.core.F < s.graceUntil || s.core.F < s.moonUntil {
					m[attributes.GeoP] = 0.50
				}
				return m
			},
		})
		// Sampling requires the stat modifier to be installed first.
		s.generation++
		s.moondriftTicker(s.generation)
	}
}

func (s *Set) moondriftTicker(generation int) {
	if generation != s.generation || s.core.Player.Active() != s.char.Index() || !s.char.StatModIsActive(bonusKey) {
		return
	}
	moondrifts, _ := s.core.Constructs.ConstructsByType(construct.GeoConstructLunarCrystallize)
	playerPos := s.core.Combat.Player().Pos()
	for _, moondrift := range moondrifts {
		if playerPos.Distance(moondrift.Pos()) < 20 {
			// Retain through the next poll and for one second after loss.
			s.moonUntil = s.core.F + 120 + 60
			break
		}
	}
	s.core.Tasks.Add(func() { s.moondriftTicker(generation) }, 120)
}
