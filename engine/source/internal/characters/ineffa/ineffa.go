package ineffa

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
	birgittaSrc int
	skillShield *shd
	edict       info.Target
	edictFrame  int
	energyProcs int
	cloudProcs  int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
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
	c.a4Init()
	c.lunarchargeInit()

	c.c1Init()
	c.c2Init()
	c.c4Init()
	c.c6Init()
	return nil
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 12
	}
	return c.Character.AnimationStartDelay(k)
}

func (c *char) NextQueueItemIsValid(_ keys.Char, a action.Action, p map[string]int) error {
	if a == action.ActionCharge {
		switch c.Weapon.Class {
		case info.WeaponClassSword, info.WeaponClassSpear:
			if c.NormalCounter == 0 {
				return player.ErrInvalidChargeAction
			}
		}
	}
	return nil
}

func (c *char) LabActorResources() map[string]float64 {
	m := map[string]float64{
		"薇尔琪塔 · 剩余帧":    float64(c.StatusDuration(birgittaKey)),
		"惩戒敕谕 · 目标":     0,
		"敕谕未至之路 · 冷却帧":  float64(c.StatusDuration(c4IcdKey)),
		"敕谕未至之路 · 回能次数": float64(c.energyProcs),
		"献予你的明晨 · 冷却帧":  float64(c.StatusDuration(c6IcdKey)),
		"献予你的明晨 · 触发次数": float64(c.cloudProcs),
	}
	if c.edict != nil {
		m["惩戒敕谕 · 目标"] = float64(c.edict.Key())
	}
	return m
}
