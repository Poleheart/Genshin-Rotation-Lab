package xingqiu

import (
	"github.com/genshinsim/gcsim/pkg/avatar"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

const (
	rainGuard = "xingqiu-rain-guard"
	rainLock  = "xingqiu-unbreakable"
	rainDelay = "xingqiu-shatter-icd"
)

// The orbit is shared by skill and burst. Neither refreshing it nor
// switching the on-field character counts as a shattered sword.
type rainState struct {
	count       int
	last, burst float64
	preferBurst bool
}

func (c *char) protect() {
	p := c.Core.Player
	ready := func(i int) bool { return p.Active() == i && c.rain.count > 0 && c.StatusDuration(orbitalKey) > 0 }
	c.Core.Events.Subscribe(event.OnPlayerHit, func(args ...any) {
		if len(args) < 3 || !ready(args[0].(int)) {
			return
		}
		hit, ok := args[2].(*info.IncomingHit)
		if !ok || hit == nil {
			return
		}
		switch args[1].(*info.AttackEvent).Info.AttackTag {
		case attacks.AttackTagBloom, attacks.AttackTagBountifulCore, attacks.AttackTagBurgeon, attacks.AttackTagHyperbloom:
			// Self damage can still shatter a rain sword.
			return
		}
		bonus := c.rain.last
		if c.rain.preferBurst && c.StatusDuration(rainLock) > 0 {
			bonus = c.rain.burst
		}
		hit.Change -= bonus
	}, rainGuard)
	for i := range p.Chars() {
		p.AddPoiseMod(i, rainGuard, func() float64 {
			if ready(i) {
				return .70
			}
			return 0
		})
	}
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) { c.rain.preferBurst = false }, rainGuard)
	c.Core.Events.Subscribe(event.OnPlayerStruck, func(args ...any) {
		if !ready(args[0].(int)) || c.StatusDuration(rainLock) > 0 || c.StatusDuration(rainDelay) > 0 || args[2].(float64) <= 0 {
			return
		}
		c.AddStatus(rainDelay, 90, false)
		c.rain.count--
		c.restore(1)
	}, rainGuard)
}

func (c *char) restore(n int) {
	if c.Base.Ascension < 1 || n <= 0 {
		return
	}
	c.Core.Player.Heal(info.HealInfo{Caller: c.Index(), Target: c.Core.Player.Active(), Message: "Hydropathic",
		Src: .06 * float64(n) * c.MaxHP(), Bonus: c.Stat(attributes.Heal)})
}

func (c *char) renew(duration int, burst bool) int {
	c.rain.count = 3
	if c.Base.Cons >= 1 {
		c.rain.count++
	}
	c.rain.last = (20+float64(min(9, c.TalentLvlSkill())))/100 + min(.24, max(0, .2*c.NonExtraStat(attributes.HydroP)))
	if burst {
		c.rain.preferBurst = true
		c.rain.burst = c.rain.last
		c.AddStatus(rainLock, duration, true)
	} else {
		if target, ok := c.Core.Combat.Player().(*avatar.Player); ok {
			target.ApplyCharacterAura(c.Index(), attributes.Hydro, 25, 6)
		}
		duration = max(duration, c.StatusDuration(rainLock))
	}
	c.QueueCharTask(func() {
		if c.StatusDuration(orbitalKey) > 0 {
			return
		}
		n := c.rain.count
		c.rain.count = 0
		c.restore(n)
	}, duration)
	return duration
}
