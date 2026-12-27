package cyno

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	revelation     bool
	burstEM        []float64
	burstExtension int
	burstSrc       int
	c1AtkSpd       []float64
	c1EM           []float64
	c2Stacks       int
	c2RevStacks    [4]int
	c4Counter      int
	c6Stacks       int
	a1Extended     bool
	normalBCounter int
}

func NewChar(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 80
	c.BurstCon = 3
	c.SkillCon = 5
	c.NormalHitNum = normalHitNum

	revelation, ok := p.Params["revelation"]
	if !ok {
		revelation = 1
	}
	c.revelation = revelation > 0

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "cyno-pact-poise", 0.5, func() bool { return c.StatusIsActive(burstKey) })
	c.burstInit()
	c.a1Extension()
	c.c1Init()
	c.c2Init()
	c.c4Init()

	return nil
}

func (c *char) AdvanceNormalIndex() {
	if c.StatusIsActive(burstKey) {
		c.normalBCounter++
		if c.normalBCounter == burstHitNum {
			c.normalBCounter = 0
		}
		return
	}
	c.NormalCounter++
	if c.NormalCounter == c.NormalHitNum {
		c.NormalCounter = 0
	}
}

func (c *char) ResetNormalCounter() {
	c.normalBCounter = 0
	c.NormalCounter = 0
}

func (c *char) NextNormalCounter() int {
	if c.StatusIsActive(burstKey) {
		return c.normalBCounter + 1
	}
	return c.NormalCounter + 1
}

func (c *char) NextQueueItemIsValid(k keys.Char, a action.Action, p map[string]int) error {
	if a == action.ActionCharge && c.StatusIsActive(burstKey) {
		// Burst needs to check separate normal counter for valid CA
		if c.normalBCounter == 0 {
			return player.ErrInvalidChargeAction
		}
		return nil
	}
	return c.Character.NextQueueItemIsValid(k, a, p)
}

func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	if a != action.ActionSkill {
		return c.Character.ActionReady(a, p)
	}
	if c.StatusIsActive(burstKey) {
		if c.AvailableCDCharge[action.ActionSpecialSkill] <= 0 {
			return false, action.SkillCD
		}
		return true, action.NoFailure
	}
	if c.AvailableCDCharge[action.ActionSkill] <= 0 {
		return false, action.SkillCD
	}
	return true, action.NoFailure
}

func (c *char) ReduceActionCooldown(a action.Action, v int) {
	c.Character.ReduceActionCooldown(a, v)
	if a == action.ActionSkill {
		c.Character.ReduceActionCooldown(action.ActionSpecialSkill, v)
	}
}

func (c *char) ResetActionCooldown(a action.Action) {
	c.Character.ResetActionCooldown(a)
	if a == action.ActionSkill {
		c.Character.ResetActionCooldown(action.ActionSpecialSkill)
	}
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	switch k {
	case info.AnimationXingqiuN0StartDelay:
		if c.StatusIsActive(burstKey) {
			return 12
		}
		return 10
	default:
		return c.Character.AnimationStartDelay(k)
	}
}

// Expose effective values only. Expired windows may still have a stored count.
func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "pact":
		return c.StatusDuration(burstKey), nil
	case "eye", "jackal", "restores":
		if c.StatusDuration(burstKey) == 0 {
			return 0, nil
		}
		if fields[0] == "eye" {
			return c.StatusDuration(a1Key), nil
		}
		if fields[0] == "restores" {
			return c.c4Counter, nil
		}
		if c.StatusDuration(c6Key) == 0 {
			return 0, nil
		}
		return c.c6Stacks, nil
	case "electro":
		if c.StatusDuration(c2Key) == 0 {
			return 0, nil
		}
		return c.c2Stacks, nil
	case "shining":
		if c.StatusDuration(c1RevKey) == 0 {
			return 0, nil
		}
		return c.c2RevStacks[c.Index()], nil
	}
	return c.Character.Condition(fields)
}
