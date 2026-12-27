package character

import "github.com/genshinsim/gcsim/pkg/modifier"

// A conversion consumes the incoming heal after bonuses and before paying
// existing debt. Competing effects use the strongest applicable rate once.
type healConversion struct {
	modifier.Base
	rate       float64
	alliesOnly bool
}

func (c *CharWrapper) AddHealConversion(key string, rate float64, duration int, hitlag, alliesOnly bool) {
	m := &healConversion{Base: modifier.NewBase(key, duration), rate: rate, alliesOnly: alliesOnly}
	m.Hitlag = hitlag
	m.SetExpiry(*c.f)
	overwrote, prev := modifier.Add(&c.mods, m, *c.f)
	modifier.LogAdd("heal conversion", c.Index(), m, c.log, overwrote, prev)
}

// Use the same inclusive boundary as the status owning the conversion.
func (c *CharWrapper) HealConversionRate(caller int) float64 {
	var rate float64
	for _, mod := range c.mods {
		m, ok := mod.(*healConversion)
		if !ok || m.Expiry() < *c.f || m.alliesOnly && (caller < 0 || caller == c.Index()) {
			continue
		}
		rate = max(rate, m.rate)
	}
	return rate
}

// Healing restrictions are evaluated before debt conversion or repayment.
// A named exception only accepts healing originating from the recipient.
type healRestriction struct {
	modifier.Base
	allowSelf string
}

func (c *CharWrapper) RestrictHealing(key, allowSelf string, duration int, hitlag bool) {
	if duration == 0 {
		duration = -1
	}
	m := &healRestriction{Base: modifier.NewBase(key, duration), allowSelf: allowSelf}
	m.Hitlag = hitlag && duration > 0
	m.SetExpiry(*c.f)
	overwrote, prev := modifier.Add(&c.mods, m, *c.f)
	modifier.LogAdd("healing restriction", c.Index(), m, c.log, overwrote, prev)
}

func (c *CharWrapper) HealingBlocked(caller int, source string) bool {
	for _, mod := range c.mods {
		m, ok := mod.(*healRestriction)
		if !ok || m.Expiry() != -1 && m.Expiry() < *c.f {
			continue
		}
		if caller != c.Index() || m.allowSelf == "" || source != m.allowSelf {
			return true
		}
	}
	return false
}
