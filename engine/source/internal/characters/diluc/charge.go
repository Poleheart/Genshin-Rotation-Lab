package diluc

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core/action"
)

func (c *char) chargeCost() float64 {
	if c.Base.Ascension >= 1 {
		return 10
	}
	return 20
}

func (c *char) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	return c.ClaymoreStamina(k, p, c.chargeCost())
}

func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	limit := 10
	if c.Base.Ascension >= 1 {
		limit = 16
	}
	i := c.TalentLvlAttack()
	return c.SustainedCharge(p, tmpl.ClaymoreSwing{
		Limit: limit, Step: 30, Cost: c.chargeCost(), Loop: charge[i], Final: chargeFinal[i],
		Radius: 3, EndRadius: 3.5, Contact: true,
	})
}
