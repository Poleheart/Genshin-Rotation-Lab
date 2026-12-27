package aino

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type char struct {
	*tmpl.Character
	c1Buff                              []float64
	duckActive, duckNext                int
	waterShots, extraShots, energyCount int
	duckOrigin                          info.Point
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 50
	c.NormalHitNum = normalHitNum
	c.SkillCon = 5
	c.BurstCon = 3

	c.Moonsign = 1

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.c1Init()
	c.c2Init()
	c.c6Init()
	return nil
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	switch k {
	case info.AnimationXingqiuN0StartDelay:
		return 24
	case info.AnimationYelanN0StartDelay:
		return 16
	}
	return c.Character.AnimationStartDelay(k)
}

func (c *char) LabActorResources() map[string]float64 {
	left := c.StatusDuration(burstKey)
	point := info.Point{}
	if left > 0 {
		point = c.duckOrigin
	}
	return map[string]float64{
		"对点水冷域 · 剩余帧": float64(left), "对点水冷域 · 横坐标": point.X, "对点水冷域 · 纵坐标": point.Y,
		"冷静一下鸭 · 发射次数": float64(c.waterShots),
		"额外水弹 · 冷却帧":   float64(c.StatusDuration(c2IcdKey)), "额外水弹 · 发射次数": float64(c.extraShots),
		"黄油与猫与供能法则 · 冷却帧": float64(c.StatusDuration(c4IcdKey)), "黄油与猫与供能法则 · 回能次数": float64(c.energyCount),
	}
}
