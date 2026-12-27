package amber

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var skillFrames []int

const (
	skillStart = 5  // cd start and bunny release frame on tap e
	bunnyLand  = 45 // bunny land/spawn on tap e
)

func init() {
	skillFrames = frames.InitAbilSlice(33) // E -> E (C4+)
	skillFrames[action.ActionAttack] = 32  // E -> N1
	skillFrames[action.ActionBurst] = 32   // E -> Q
	skillFrames[action.ActionDash] = 8     // E -> D
	skillFrames[action.ActionJump] = 8     // E -> J
	skillFrames[action.ActionSwap] = 23    // E -> Swap
}

func (c *char) Skill(p map[string]int) (action.Info, error) {
	hold := max(0, p["hold"])
	// A tap lands around 1.3-1.5 m in front. Use a measured landing
	// distance if given. Hold time controls release, not launch speed.
	aim := 140
	if v, ok := p["aim_cm"]; ok {
		aim = max(0, min(1500, v))
	}
	c.Core.Tasks.Add(func() {
		player := c.Core.Combat.Player()
		point := info.CalcOffsetPoint(player.Pos(), info.Point{Y: float64(aim) / 100}, player.Direction())
		c.Core.Tasks.Add(func() {
			c.makeBunny(point)
		}, bunnyLand-skillStart)
	}, skillStart+hold)

	if c.Base.Cons >= 4 {
		c.SetCDWithDelay(action.ActionSkill, 720, skillStart+hold)
	} else {
		c.SetCDWithDelay(action.ActionSkill, 900, skillStart+hold)
	}

	return action.Info{
		Frames:          func(next action.Action) int { return skillFrames[next] + hold },
		AnimationLength: skillFrames[action.InvalidAction] + hold,
		CanQueueAfter:   skillStart + hold,
		State:           action.SkillState,
	}, nil
}
