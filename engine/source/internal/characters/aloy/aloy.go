package aloy

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

func init() {
	hacks.RegisterNOSpecialChar(keys.Aloy)
}

type char struct {
	*tmpl.Character
	coilICDExpiry int
	iceStart      int
	detonate      func()
	// coil related
	coils int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 40
	c.NormalHitNum = normalHitNum
	// All six entries are locked and confer no combat talent ranks.
	c.SkillCon, c.BurstCon = 0, 0

	c.coilICDExpiry = 0

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	// A rotation is one continuous encounter. Swapping out does not leave combat.
	c.coilMod()
	return nil
}

func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "ice-bonus":
		if c.Base.Ascension < 4 || !c.StatusIsActive(rushingIceKey) {
			return 0, nil
		}
		return min(10, 1+(c.Core.F-c.iceStart)/60), nil
	case "ice-left":
		return max(0, c.StatusDuration(rushingIceKey)), nil
	case "coil":
		return c.coils, nil
	default:
		return c.Character.Condition(fields)
	}
}
