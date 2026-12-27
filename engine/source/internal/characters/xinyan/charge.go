package xinyan

import (
	"github.com/genshinsim/gcsim/internal/frames"
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core/action"
)

func (c *char) chargeCost() float64 {
	if c.Base.Cons >= 6 {
		return 14
	}
	return 20
}

func (c *char) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	return c.ClaymoreStamina(k, p, c.chargeCost())
}

func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	step := 30
	if c.StatusIsActive(c1ICDKey) {
		step = frames.AtkSpdAdjust(30, .12)
	}
	i := c.TalentLvlAttack()
	return c.SustainedCharge(p, tmpl.ClaymoreSwing{
		Limit: 10, Step: step, Cost: c.chargeCost(), Loop: charge[i], Final: chargeFinal[i],
		Radius: 3, EndRadius: 3.5, Contact: true,
	}, c.makeC1CB())
}
