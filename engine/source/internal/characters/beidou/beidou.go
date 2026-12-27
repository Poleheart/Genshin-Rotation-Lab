package beidou

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

func init() {
	hacks.RegisterNOSpecialChar(keys.Beidou)
}

type char struct {
	*tmpl.Character
	burstAtk                    *info.AttackEvent
	guardStart, guardEnd, stage int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 80
	c.NormalHitNum = normalHitNum
	c.SkillCon = 3
	c.BurstCon = 5

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "beidou-skill-poise", 1, func() bool {
		return c.Core.Player.Active() == c.Index() && c.Core.Player.CurrentState() == action.SkillState
	})
	c.burstProc()
	c.protect()
	if c.Base.Cons >= 4 {
		c.c4Init()
	}
	return nil
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 22
	}
	return c.Character.AnimationStartDelay(k)
}
