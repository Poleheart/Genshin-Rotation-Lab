package diluc

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	eCounter int
	a4buff   []float64
	c2buff   []float64
	c2stack  int
	c4buff   []float64

	c6Count int
}

const eWindowKey = "diluc-e-window"
const comboKey = "diluc-keep-normal"

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 40
	c.NormalHitNum = normalHitNum
	c.SkillCon = 3
	c.BurstCon = 5

	c.eCounter = 0

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.a4buff = make([]float64, attributes.EndStatType)
	c.a4buff[attributes.PyroP] = 0.2

	if c.Base.Cons >= 1 {
		c.c1()
	}
	if c.Base.Cons >= 2 {
		c.c2()
	}
	if c.Base.Cons >= 4 {
		c.c4buff = make([]float64, attributes.EndStatType)
		c.c4buff[attributes.DmgP] = 0.4
	}
	return nil
}

func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	// check if it is possible to use next skill
	if a == action.ActionSkill && c.StatusIsActive(eWindowKey) {
		return true, action.NoFailure
	}
	return c.Character.ActionReady(a, p)
}

// pyro infuse can't be overwritter
func (c *char) Snapshot(ai *info.AttackInfo) info.Snapshot {
	ds := c.Character.Snapshot(ai)

	if c.StatusIsActive(burstBuffKey) {
		// infusion to attacks only
		switch ai.AttackTag {
		case attacks.AttackTagNormal:
		case attacks.AttackTagPlunge:
		case attacks.AttackTagExtra:
		default:
			return ds
		}
		ai.Element = attributes.Pyro
	}

	return ds
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 15
	}
	return c.Character.AnimationStartDelay(k)
}

// Preserve this character's position only through the reset on the skill input.
// Dash, burst and swapping must still reset the normal sequence.
func (c *char) ResetNormalCounter() {
	if !c.StatusIsActive(comboKey) {
		c.Character.ResetNormalCounter()
	}
}

func (c *char) Condition(fields []string) (any, error) {
	left := c.StatusDuration(eWindowKey)
	switch fields[0] {
	case "searing-left":
		return left, nil
	case "searing-stage":
		if c.StatusIsActive(eWindowKey) {
			return c.eCounter, nil
		}
		return 0, nil
	case "flame-ready":
		if c.Base.Cons >= 4 && c.StatusIsActive(eWindowKey) && left <= 120 {
			return 1, nil
		}
		return 0, nil
	case "ember-count":
		if c.StatusIsActive(c2BuffKey) {
			return c.c2stack, nil
		}
		return 0, nil
	case "sword-count":
		if c.StatusIsActive("diluc-c6-dmg") {
			return max(0, 2-c.c6Count), nil
		}
		return 0, nil
	case "dawn-left":
		return c.StatusDuration(burstBuffKey), nil
	}
	return c.Character.Condition(fields)
}
