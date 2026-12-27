package linnea

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	recastCount       int
	skillRecastSrc    int
	skillPendingUntil int
	skillSrc          int
	skillHitNum       int // skill Hit num is used to track the attack sequence when in Super Power form
	c1Stacks          int
}

func NewChar(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 60
	c.NormalHitNum = normalHitNum
	c.SkillCon = 3
	c.BurstCon = 5
	c.Moonsign = 1

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "linnea-skill-poise", 0.85, func() bool {
		return c.Core.Player.Active() == c.Index() && c.Core.Player.CurrentState() == action.SkillState
	})
	c.a4Init()
	c.moonsignInit()
	c.c1Init()
	c.c2Init()
	c.c4Init()
	c.c6Init()
	return nil
}

func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	if a == action.ActionSkill && c.Core.F < c.skillPendingUntil {
		return false, action.SkillCD
	}
	return c.Character.ActionReady(a, p)
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	switch k {
	case info.AnimationXingqiuN0StartDelay:
		return 12
	case info.AnimationYelanN0StartDelay:
		return 5
	default:
		return c.Character.AnimationStartDelay(k)
	}
}

// The input window has closed, but the 18 s cooldown starts only after
// the windup. Do not allow a second deployment to spend the same charge.
func (c *char) Cooldown(a action.Action) int {
	if a == action.ActionSkill && c.skillPendingUntil > c.Core.F {
		return c.skillPendingUntil - c.Core.F
	}
	return c.Character.Cooldown(a)
}

func (c *char) LabActorResources() map[string]float64 {
	left, stacks := c.StatusDuration(c1Key), 0
	if left > 0 {
		stacks = c.c1Stacks
	}
	return map[string]float64{"历览编录 · 层数": float64(stacks), "历览编录 · 剩余帧": float64(left), "露米 · 连按剩余帧": float64(c.StatusDuration(skillRecastKey))}
}
