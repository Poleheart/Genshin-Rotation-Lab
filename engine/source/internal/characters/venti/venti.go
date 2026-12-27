package venti

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	updraftPos          info.Point
	updraftEnd          int
	odeExtensions       int
	qPos                info.Point
	qAbsorb             attributes.Element
	absorbCheckLocation info.AttackPattern
	aiAbsorb            info.AttackInfo
	snapAbsorb          info.Snapshot
	c4bonus             []float64
}

func NewChar(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	hex, ok := p.Params["hexerei"]
	c.IsHexerei = !ok || hex != 0
	c.EnergyMax = 60
	c.NormalHitNum = normalHitNum
	c.BurstCon = 3
	c.SkillCon = 5

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "venti-skill-poise", 1, func() bool {
		return c.Core.Player.Active() == c.Index() && c.Core.Player.CurrentState() == action.SkillState
	})
	c.a1()
	c.initOde()
	// C4:
	// When Venti picks up an Elemental Orb or Particle, he receives a 25% Anemo DMG Bonus for 10s.
	if c.Base.Cons >= 4 {
		c.c4()
	}
	return nil
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 9
	}
	return c.Character.AnimationStartDelay(k)
}
