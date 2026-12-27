package illuga

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character

	nightingalesSong               int
	nightingalesSongExtraConstruct int
	a1Buff                         []float64
	a1BuffGleam                    []float64
	c2QuillCounter                 int
	c4Src                          int
	c4Buff                         []float64
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 60
	c.NormalHitNum = 4
	c.SkillCon = 5
	c.BurstCon = 3
	c.Moonsign = 1

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "illuga-skill-poise", 0.5, func() bool {
		return c.Core.Player.Active() == c.Index() && c.Core.Player.CurrentState() == action.SkillState && c.Core.Player.LastAction.Param["hold"] > 0
	})
	c.burstBuffInit()
	c.a1Init()
	c.c1Init()
	c.c4Init()
	return nil
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 11
	}
	return c.Character.AnimationStartDelay(k)
}

// Keep resource inspection independent of the quill consumption hook.
func (c *char) LabActorResources() map[string]float64 {
	left := max(0, c.StatusExpiry(burstKey)-c.Core.F)
	uses, bonus := 0, 0
	if left > 0 {
		uses = c.nightingalesSong
		bonus = 15 - c.nightingalesSongExtraConstruct
	}
	return map[string]float64{"夜莺之歌 · 可用层数": float64(uses), "夜莺之歌 · 追加层数": float64(bonus), "魇夜的莺歌 · 剩余帧": float64(left)}
}
