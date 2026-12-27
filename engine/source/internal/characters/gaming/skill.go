package gaming

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
)

var skillFrames []int

const (
	skillCD      = 6 * 60
	skillCDStart = 4
)

func init() {
	skillFrames = frames.InitAbilSlice(64)
	skillFrames[action.ActionLowPlunge] = 23
	skillFrames[action.ActionHighPlunge] = 23
	skillFrames[action.ActionJump] = 63
	skillFrames[action.ActionWalk] = 62
	skillFrames[action.ActionSwap] = 63
}

// Keep the original leap frame. With a specified distance, require a real
// contact by that frame unless the user supplies an explicit terrain result.
func (c *char) Skill(p map[string]int) (action.Info, error) {
	c.SetCDWithDelay(action.ActionSkill, skillCD, skillCDStart)
	// A rush without enemy or terrain contact ends on the ground. Use the
	// ordinary leap cue as the end frame until a separate measurement exists.
	miss, manual := p["miss"]
	contact := 0.4
	if miss > 0 {
		contact = -1
	}
	end := skillFrames[action.ActionLowPlunge]
	path := c.Rush(p, c.SkillDistance(p, "rush_cm", 0, 1000), 0, end, contact)
	auto := path != nil && !manual
	c.missedRush = miss > 0 || auto
	if c.missedRush {
		delay := p[manChaiParam]
		c.Core.Tasks.Add(func() {
			if auto && len(path.Contacts) != 0 {
				c.missedRush = false
				return
			}
			if c.StatusIsActive(burstKey) && c.CurrentHPRatio() > 0.5 {
				c.manChaiWalkBack = 92
				if delay > 0 {
					c.manChaiWalkBack = delay
				}
				c.queueManChai()
			}
		}, end)
	}
	return action.Info{
		Frames:          frames.NewAbilFunc(skillFrames),
		AnimationLength: skillFrames[action.InvalidAction],
		CanQueueAfter:   skillFrames[action.ActionLowPlunge], // earliest cancel
		State:           action.SkillState,
	}, nil
}
