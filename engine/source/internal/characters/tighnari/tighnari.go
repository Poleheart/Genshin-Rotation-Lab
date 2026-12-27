package tighnari

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	fieldSerial, fieldMembers int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 40
	c.NormalHitNum = normalHitNum
	c.BurstCon = 3
	c.SkillCon = 5

	w.Character = &c

	return nil
}

func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "suffusion":
		if c.StatusIsActive(vijnanasuffusionStatus) {
			return c.Tag(wreatharrows), nil
		}
		return 0, nil
	case "occupants":
		return c.fieldMembers, nil
	case "dendro-bonus":
		if c.Base.Cons >= 2 && (c.fieldMembers > 0 || c.StatusIsActive(afterField)) {
			return 20, nil
		}
		return 0, nil
	}
	return c.Character.Condition(fields)
}

func (c *char) Init() error {
	if c.Base.Cons >= 2 {
		c.c2()
	}
	c.a4()
	if c.Base.Cons >= 1 {
		c.c1()
	}
	if c.Base.Cons >= 4 {
		c.c4()
	}

	return nil
}
