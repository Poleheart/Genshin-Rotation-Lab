package venti

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

const windCurrent = player.JumpAssistPrefix + "venti-a1"

func (c *char) a1() {
	if c.Base.Ascension < 1 {
		return
	}
	track := func(args ...any) {
		if c.updraftEnd > 0 {
			c.followCurrent()
		}
	}
	for _, e := range []event.Event{event.OnTick, event.OnCharacterSwap, event.OnMovement} {
		c.Core.Events.Subscribe(e, track, "venti-updraft")
	}
}

func (c *char) updraft() {
	c.updraftPos = c.Core.Combat.Player().Pos()
	c.updraftEnd = c.Core.F + 1200
	for _, u := range c.Core.Player.Chars() {
		u.DeleteStatus(windCurrent)
	}
	c.followCurrent()
}

// This model has a ground plane and jump states. The updraft grants
// access to plunges after jumping, without moving other party members.
func (c *char) followCurrent() {
	now := c.Core.F
	p := c.Core.Player
	inside := now < c.updraftEnd && c.updraftPos.Distance(c.Core.Combat.Player().Pos()) <= 6
	for i, u := range p.Chars() {
		active := u.StatusIsActive(windCurrent)
		if inside && p.Active() == i {
			if !active {
				u.AddStatus(windCurrent, c.updraftEnd-now, false)
			}
		} else if active {
			u.DeleteStatus(windCurrent)
		}
	}
	if now >= c.updraftEnd {
		c.updraftEnd = 0
	}
}
