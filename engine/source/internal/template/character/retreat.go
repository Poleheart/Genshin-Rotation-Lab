package character

import "github.com/genshinsim/gcsim/pkg/core/info"

// QueueRetreat samples the current facing and movement bonuses on the step frame.
// A zero distance preserves the initial position in existing rotations.
func (c *Character) QueueRetreat(params map[string]int, delay int) {
	if cm := min(500, params["retreat_cm"]); cm > 0 {
		reportDistance := !info.HasMovementOverride(params)
		c.Core.Tasks.Add(func() {
			player := c.Core.Combat.Player()
			from := player.Pos()
			end := from.Add(player.Direction().Scale(-float64(cm) / 100 * c.MovementScale()))
			c.Core.MovePlayerBySkill(end, reportDistance)
		}, delay)
	}
}

// QueueSkillSlide steps relative to the current facing. Omitting slide_cm
// uses the skill's estimate. An explicit zero always requests a stationary cast.
func (c *Character) QueueSkillSlide(params map[string]int, delay, defaultCM int) {
	cm, ok := params["slide_cm"]
	if !ok {
		cm = defaultCM
	}
	cm = min(1000, cm)
	if cm <= 0 {
		return
	}
	step := info.Point{Y: -1}
	switch params["slide_dir"] {
	case 1:
		step = info.Point{Y: 1}
	case 2:
		step = info.Point{X: -1}
	case 3:
		step = info.Point{X: 1}
	}
	report := !info.HasMovementOverride(params)
	c.Core.Tasks.Add(func() {
		if c.Core.Player.Active() != c.Index() {
			return
		}
		player := c.Core.Combat.Player()
		delta := step.Rotate(player.Direction()).Scale(float64(cm) / 100 * c.MovementScale())
		c.Core.MovePlayerBySkill(player.Pos().Add(delta), report)
	}, delay)
}
