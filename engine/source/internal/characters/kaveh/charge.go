package kaveh

import (
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/pkg/core/action"
)

func (c *char) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	return c.ClaymoreStamina(k, p, 20)
}

func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	i := c.TalentLvlAttack()
	return c.SustainedCharge(p, tmpl.ClaymoreSwing{
		Limit: 10, Step: 30, Cost: 20, Loop: charge[i], Final: chargeFinal[i],
		Radius: 2.6, EndRadius: 3.3, Contact: true,
		Expanded: func() bool { return c.StatModIsActive(burstKey) }, WideRadius: 3.1, WideEndRadius: 3.6,
	})
}
