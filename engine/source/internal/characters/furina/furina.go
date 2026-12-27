package furina

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type Arkhe int

const (
	ousia Arkhe = iota
	pneuma
)

func (a Arkhe) String() string {
	switch a {
	case ousia:
		return "Ousia"
	case pneuma:
		return "Pneuma"
	}
	return "unknown"
}

type char struct {
	*tmpl.Character
	curFanfare                float64
	maxQFanfare               float64
	maxC2Fanfare              float64
	fanfareDebounceTaskQueued bool
	fanfareGeneration         uint64
	burstBuff                 []float64
	a1src                     int
	a4Buff                    []float64
	a4IntervalReduction       float64
	lastSummonSrc             int
	arkhe                     Arkhe
	c6Count                   int
	c6HealSrc                 int
}

func NewChar(s *core.Core, w *character.CharWrapper, _ info.CharacterProfile) error {
	c := char{}
	c.Character = tmpl.NewWithWrapper(s, w)

	c.EnergyMax = 60
	c.NormalHitNum = normalHitNum
	c.SkillCon = 5
	c.BurstCon = 3
	c.HasArkhe = true

	w.Character = &c

	return nil
}

func (c *char) Init() error {
	c.arkhe = ousia

	c.a1()

	c.a4()
	c.a4Tick()

	c.burstInit()

	if c.Base.Cons >= 2 {
		c.c2()
	}

	return nil
}

func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "ousia":
		return c.arkhe == ousia, nil
	case "fanfare":
		if c.StatusIsActive(burstKey) {
			return c.curFanfare, nil
		}
		return 0, nil
	case "c6-count":
		return c.c6Count, nil
	default:
		return c.Character.Condition(fields)
	}
}

func (c *char) NextQueueItemIsValid(k keys.Char, a action.Action, p map[string]int) error {
	// can use charge without attack beforehand unlike most of the other sword users
	if a == action.ActionCharge {
		return nil
	}
	return c.Character.NextQueueItemIsValid(k, a, p)
}

func (c *char) AnimationStartDelay(k info.AnimationDelayKey) int {
	if k == info.AnimationXingqiuN0StartDelay {
		return 13
	}
	return c.Character.AnimationStartDelay(k)
}

// LabActorResources exposes the same state as Condition for frame comparison.
// Expiry and hitlag are read through the normal status API. Nothing is queued.
func (c *char) LabActorResources() map[string]float64 {
	fanfare := 0.
	if c.StatusIsActive(burstKey) {
		fanfare = c.curFanfare
	}
	return map[string]float64{
		"气氛值": fanfare, "始基力": float64(c.arkhe),
		"资源 · 万众瞩目次数": float64(c.c6Count),
		"孤心沙龙剩余帧":     float64(c.StatusDuration(skillKey)),
		"普世欢腾剩余帧":     float64(c.StatusDuration(burstKey)),
		"万众瞩目剩余帧":     float64(c.StatusDuration(c6Key)),
		"荒性治疗剩余帧":     float64(c.StatusDuration(c6OusiaHealKey)),
	}
}
