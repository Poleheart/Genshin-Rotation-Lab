package columbina

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
)

func (c *char) Jump(p map[string]int) (action.Info, error) {
	if c.Core.Player.CanHighJump(c.CharWrapper, c.Core.Status) {
		return c.Character.Jump(p)
	}

	f := 48
	if c.Core.Player.CurrentState() == action.DashState {
		f = 52
	}

	return action.Info{
		Frames:          func(action.Action) int { return f },
		AnimationLength: f,
		CanQueueAfter:   f,
		State:           action.JumpState,
	}, nil
}
