package character

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

func (c *Character) CalcHealAmount(hi *info.HealInfo) (float64, float64) {
	hp, given, received := c.healParts(hi)
	return hp, 1 + received + given
}

func (c *Character) healParts(hi *info.HealInfo) (float64, float64, float64) {
	var hp float64
	switch hi.Type {
	case info.HealTypeAbsolute:
		hp = hi.Src
	case info.HealTypePercent:
		hp = c.MaxHP() * hi.Src
	}
	return hp, hi.Bonus, c.HealBonus()
}

func (c *Character) Heal(hi *info.HealInfo) (float64, float64) {
	// Keep event ids independent of the selected frame range. The tape
	// filters in append after assigning the request and result sequence.
	tape := c.Core.Trace
	if tape.Values() {
		defer tape.Push(labtrace.Entry{Kind: "healRequest", Actor: hi.Caller, Recipient: labtrace.I(c.Index()), Key: hi.Message})()
	}
	hp, given, received := c.healParts(hi)
	bonus := 1 + received + given

	// save previous hp related values for logging
	prevHPRatio := c.CurrentHPRatio()
	prevHP := c.CurrentHP()
	prevHPDebt := c.CurrentHPDebt()

	// calc original heal amount
	healAmt := hp * bonus

	// change hp and hp debt
	var heal float64
	if c.CharWrapper.HealingBlocked(hi.Caller, hi.Message) {
		// Still report the attempted amount and zero effective healing to OnHeal.
		heal = 0
	} else if rate := c.CharWrapper.HealConversionRate(hi.Caller); !hi.BypassDebtConversion && rate > 0 && healAmt > 0 {
		c.ModifyHPDebtByAmount(healAmt * rate)
	} else {
		heal = c.CharWrapper.ReceiveHeal(hi, healAmt)
	}

	// calc overheal
	overheal := prevHP + heal - c.MaxHP()
	if overheal < 0 {
		overheal = 0
	}

	if tape.Values() {
		after := c.CurrentHP()
		tape.Put(labtrace.Entry{
			Kind: "healing", Key: hi.Message, Actor: hi.Caller, Recipient: labtrace.I(c.Index()),
			Port: "heal", Before: labtrace.N(prevHP), After: labtrace.N(after), Value: labtrace.N(healAmt), Unit: "amount",
			Healing: &labtrace.Healing{Base: hp, Given: given, Received: received,
				Raw: healAmt, BeforeDebt: prevHPDebt, AfterDebt: c.CurrentHPDebt(), Accepted: heal, Actual: after - prevHP, Overflow: overheal},
		})
	}

	if c.Core.Flags.LogDebug {
		c.Core.Log.NewEvent(hi.Message, glog.LogHealEvent, c.Index()).
			Write("previous_hp_ratio", prevHPRatio).
			Write("previous_hp", prevHP).
			Write("previous_hp_debt", prevHPDebt).
			Write("base amount", hp).
			Write("bonus", bonus).
			Write("final amount", healAmt).
			Write("received amount", heal).
			Write("overheal", overheal).
			Write("current_hp_ratio", c.CurrentHPRatio()).
			Write("current_hp", c.CurrentHP()).
			Write("current_hp_debt", c.CurrentHPDebt()).
			Write("max_hp", c.MaxHP())
	}

	c.Core.Events.Emit(event.OnHeal, hi, c.Index(), heal, overheal, healAmt)

	return heal, healAmt
}

func (c *Character) Drain(di *info.DrainInfo) float64 {
	prevHPRatio := c.CurrentHPRatio()
	prevHP := c.CurrentHP()
	c.ModifyHPByAmount(-di.Amount)

	if c.Core.Flags.LogDebug {
		c.Core.Log.NewEvent(di.Abil, glog.LogHurtEvent, di.ActorIndex).
			Write("previous_hp_ratio", prevHPRatio).
			Write("previous_hp", prevHP).
			Write("amount", di.Amount).
			Write("current_hp_ratio", c.CurrentHPRatio()).
			Write("current_hp", c.CurrentHP()).
			Write("max_hp", c.MaxHP())
	}
	c.Core.Events.Emit(event.OnPlayerHPDrain, di)
	return di.Amount
}

func (c *Character) ReceiveHeal(hi *info.HealInfo, healAmt float64) float64 {
	// calc actual heal amount considering hp debt
	// TODO: assumes that healing can occur in the same heal as debt being cleared, could also be that it can only occur starting from next heal
	// example: hp debt is 10, heal is 11, so char will get healed by 11 - 10 = 1 instead of receiving no healing at all
	heal := healAmt - c.CurrentHPDebt()
	if heal < 0 {
		heal = 0
	}

	// update hp debt based on original heal amount
	c.ModifyHPDebtByAmount(-healAmt)

	// perform heal based on actual heal amount
	c.ModifyHPByAmount(heal)

	return heal
}
