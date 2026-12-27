package hydro

import (
	"github.com/genshinsim/gcsim/internal/characters/traveler/common"
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type Traveler struct {
	*tmpl.Character
	*common.MoonBlade
	gender int
}

func NewTraveler(s *core.Core, w *character.CharWrapper, p info.CharacterProfile, gender int) (*Traveler, error) {
	c := Traveler{
		gender: gender,
	}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.Base.Element = attributes.Hydro
	c.EnergyMax = 80
	c.BurstCon = 5
	c.SkillCon = 3
	c.HasArkhe = true
	c.NormalHitNum = normalHitNum

	common.TravelerStoryBuffs(w, p)
	c.MoonBlade = common.NewMoonBlade(c.Character, p)
	return &c, nil
}

const aimGuard = "hmc-held-skill"

func (c *Traveler) Init() error {
	c.InitMoonBlade()
	c.Core.Player.AddConditionalPoise(c.Index(), aimGuard, .5, func() bool {
		return c.StatusDuration(aimGuard) > 0
	})
	return nil
}

func (c *Traveler) AnimationStartDelay(k info.AnimationDelayKey) int {
	switch k {
	case info.AnimationXingqiuN0StartDelay:
		if c.gender == 0 {
			return 8
		}
		return 7
	default:
		return c.Character.AnimationStartDelay(k)
	}
}
