package thoma

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/internal/template/minazuki"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

type char struct {
	*tmpl.Character
	a1Stack      int
	c6buff       []float64
	burstWatcher *minazuki.Watcher
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 80
	c.NormalHitNum = normalHitNum
	c.BurstCon = 5
	c.SkillCon = 3

	c.a1Stack = 0

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.a1()
	if c.Base.Cons >= 1 {
		const gate = "thoma-c1"
		c.Core.Events.Subscribe(event.OnPlayerHit, func(args ...any) {
			i := args[0].(int)
			if i == c.Index() || i != c.Core.Player.Active() || c.StatusIsActive(gate) {
				return
			}
			s := c.Core.Player.Shields.Get(shield.ThomaSkill)
			if s == nil || s.ShieldOwner() != c.Index() || s.CurrentHP() <= 0 {
				return
			}
			c.AddStatus(gate, 20*60, true)
			c.ReduceActionCooldown(action.ActionSkill, 3*60)
			c.ReduceActionCooldown(action.ActionBurst, 3*60)
		}, gate)
	}
	if c.Base.Cons >= 6 {
		c.c6buff = make([]float64, attributes.EndStatType)
		c.c6buff[attributes.DmgP] = .15
	}

	w, err := minazuki.New(
		minazuki.WithMandatory(keys.Thoma, "thoma burst", burstKey, burstICDKey, 60, c.summonFieryCollapse, c.Core),
		minazuki.WithAnimationDelayCheck(info.AnimationXingqiuN0StartDelay, c.shouldDelay),
	)
	if err != nil {
		return err
	}
	c.burstWatcher = w

	return nil
}

func (c *char) maxShieldHP() float64 {
	return shieldppmax[c.TalentLvlSkill()]*c.MaxHP() + shieldflatmax[c.TalentLvlSkill()]
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 11
	}
	return c.Character.AnimationStartDelay(k)
}

func (c *char) shouldDelay() bool {
	return c.Core.Player.ActiveChar().NormalCounter == 1
}
