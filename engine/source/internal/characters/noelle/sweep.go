package noelle

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (c *char) c6Sweep() {
	if c.Base.Cons < 6 {
		return
	}
	c.Core.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		if !c.automatic || c.extension >= 10 || len(args) < 2 {
			return
		}
		target, ok := args[0].(info.Enemy)
		hit, valid := args[1].(*info.AttackEvent)
		if !ok || target == nil || !valid || hit == nil || hit.Info.Abil == "" {
			return
		}
		if c.ExtendStatus(burstBuffKey, 60) {
			c.extension++
		}
	}, "noelle-c6-extension")
}

// The clock follows the character's hitlag. A kill may have moved the
// expiry since this check was armed. Recasting invalidates older checks.
func (c *char) checkSweepExpiry(generation int) {
	if generation != c.burstGeneration || !c.automatic || c.extension >= 10 {
		return
	}
	if left := c.StatusDuration(burstBuffKey); left > 0 {
		c.QueueCharTask(func() { c.checkSweepExpiry(generation) }, left)
		return
	}
	// https://library.keqingmains.com/evidence/characters/geo/noelle#noelle-c6-burst-extension
	if c.Core.Player.Active() != c.Index() && c.ExtendStatus(burstBuffKey, (10-c.extension)*60) {
		c.extension = 10
	}
}

func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "sweep-left":
		return c.StatusDuration(burstBuffKey), nil
	case "sweep-extra":
		if c.StatModIsActive(burstBuffKey) {
			return c.extension, nil
		}
		return 0, nil
	case "cleanup":
		return c.a4Counter, nil
	}
	return c.Character.Condition(fields)
}
