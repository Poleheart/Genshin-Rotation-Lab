package kachina

import (
	"github.com/genshinsim/gcsim/internal/template/crystallize"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A moving construct never takes a slot away from the three limited constructs.
// Mounting and recalling it change its position without a new spawn event.
type turboTwirly struct {
	c   *char
	pos info.Point
}

func (t *turboTwirly) Key() int                         { return -33554432 - t.c.Index() }
func (t *turboTwirly) Type() construct.GeoConstructType { return construct.GeoConstructKachinaSkill }
func (t *turboTwirly) Pos() info.Point                  { return t.pos }
func (t *turboTwirly) Direction() info.Point            { return info.DefaultDirection() }
func (t *turboTwirly) Count() int                       { return 1 }
func (t *turboTwirly) IsLimited() bool                  { return false }
func (t *turboTwirly) Expiry() int                      { return -1 }
func (t *turboTwirly) OnDestruct() {
	if t.c.twirly == t {
		t.c.twirly = nil
		t.c.endTwirly()
	}
}
func (c *char) collectShards() {
	if c.Base.Cons < 1 {
		return
	}
	var near []*crystallize.Shard
	for _, g := range c.Core.Combat.Gadgets() {
		if q, ok := g.(*crystallize.Shard); ok && q.Ready() && q.Pos().Distance(c.Core.Combat.Player().Pos()) <= 6 {
			near = append(near, q)
		}
	}
	for _, q := range near {
		q.AddShieldKillShard()
	}
}
func (c *char) initTwirly() {
	c.Core.Events.Subscribe(event.OnCharacterSwap, func(args ...any) {
		if c.mounted && args[0].(int) == c.Index() {
			c.setMounted(false)
		}
	}, "kachina-unmount")
	c.Core.Events.Subscribe(event.OnTick, func(_ ...any) {
		if !c.mounted || c.twirly == nil {
			return
		}
		c.twirly.pos = c.Core.Combat.Player().Pos()
		switch c.Core.Player.CurrentState() {
		case action.WalkState, action.DashState:
			c.moving++
			if c.moving >= 65 {
				c.moving -= 65
				c.consumeTwirlyPoints(1)
			}
		}
	}, "kachina-ride")
}
