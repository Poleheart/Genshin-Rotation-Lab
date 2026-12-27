package dehya

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	// tracking skill information
	hasRecastSkill     bool
	hasC2DamageBuff    bool
	skillArea          info.AttackPattern
	skillAttackInfo    info.AttackInfo
	skillSnapshot      info.Snapshot
	skillRedmanesBlood float64
	bloodTicks         int
	sanctumSavedDur    int
	sanctumICD         int
	burstCounter       int
	burstPunchPending  bool
	burstHitSrc        int // I am using this value as a counter because if I use frame I can get duplicates
	c1FlatDmgRatioE    float64
	c1FlatDmgRatioQ    float64
	c6Count            int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	t := tmpl.NewWithWrapper(s, w)
	c.Character = t

	c.EnergyMax = 70
	c.BurstCon = 3
	c.SkillCon = 5
	c.NormalHitNum = normalHitNum

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.Core.Player.AddConditionalPoise(c.Index(), "dehya-burst-poise", 1, func() bool {
		return c.Core.Player.Active() == c.Index() && (c.Core.Player.CurrentState() == action.BurstState || c.StatusIsActive(burstKey) || c.StatusIsActive(kickKey) || c.burstPunchPending)
	})
	c.onExitField()

	c.skillHurtHook()
	for _, member := range c.Core.Player.Chars() {
		i := member.Index()
		c.Core.Player.AddPoiseMod(i, "dehya-sanctum", func() float64 {
			if c.Core.Player.Active() != i || c.StatusDuration(dehyaFieldKey) == 0 || !c.Core.Combat.Player().IsWithinArea(c.skillArea) {
				return 0
			}
			if c.StatusDuration(goldFormKey) > 0 {
				return 1
			}
			return .3
		})
	}
	c.skillDmgHook()

	c.a4()

	c.c1()
	c.c2()
	c.c6()

	return nil
}

func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	// check if it is possible to use next skill
	if a == action.ActionSkill && c.StatusIsActive(dehyaFieldKey) && !c.hasRecastSkill {
		return true, action.NoFailure
	}
	if a == action.ActionSkill && (c.StatusIsActive(burstKey) || c.StatusIsActive(kickKey)) {
		return true, action.NoFailure
	}
	if a == action.ActionAttack && (c.StatusIsActive(burstKey) || c.StatusIsActive(kickKey)) {
		return true, action.NoFailure
	}
	return c.Character.ActionReady(a, p)
}

func (c *char) onExitField() {
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(_ ...any) {
		c.burstPunchPending = false
		if !c.StatusIsActive(burstKey) && !c.StatusIsActive(kickKey) {
			return
		}
		c.DeleteStatus(burstKey)
		if dur := c.sanctumSavedDur; dur > 0 { // place field
			c.sanctumSavedDur = 0
			c.QueueCharTask(func() { c.addField(dur) }, burstKickHitmark)
		}
	}, "dehya-exit")
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	switch k {
	case info.AnimationXingqiuN0StartDelay:
		return 22
	case info.AnimationYelanN0StartDelay:
		return 22
	default:
		return c.Character.AnimationStartDelay(k)
	}
}

func (c *char) LabActorResources() map[string]float64 {
	return map[string]float64{
		"赤鬃之血 · 待承担伤害": c.skillRedmanesBlood,
		"赤鬃之血 · 剩余次数":  float64(c.bloodTicks),
		"净焰剑狱 · 剩余帧":   float64(c.StatusDuration(dehyaFieldKey)),
		"熔金铸躯 · 剩余帧":   float64(c.StatusDuration(goldFormKey)),
		"崇诚之真 · 冷却帧":   float64(c.StatusDuration(a4ICDKey)),
	}
}
