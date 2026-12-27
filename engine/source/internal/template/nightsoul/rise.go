package nightsoul

import "github.com/genshinsim/gcsim/pkg/core/action"

// Rise models the time and extra points spent ascending. The ordinary
// six-frame drain continues on its original schedule, including partial
// steps. Height does not move the actor in the horizontal hit test.
func (s *State) Rise(p map[string]int, landing []int, flight *int, spend func(float64)) action.Info {
	duration, ok := p["rise"]
	if !ok {
		duration = 15
	}
	duration = max(1, min(duration, 120))
	extra := 13.
	switch p["diagonal"] {
	case 1:
		extra = 27
	case 2:
		extra = 7.75
	}
	start, source := s.c.F, *flight
	var step func()
	step = func() {
		if source != *flight || !s.HasBlessing() {
			return
		}
		spend(extra / 60)
		if s.c.F-start < duration && source == *flight {
			s.c.Tasks.Add(step, 1)
		}
	}
	s.c.Tasks.Add(step, 1)
	end := -1
	return action.Info{
		AnimationLength: duration, CanQueueAfter: 1, State: action.JumpState,
		Frames: func(next action.Action) int {
			if *flight == source && s.HasBlessing() {
				return duration
			}
			if end < 0 {
				end = s.c.F
			}
			return end - start + landing[next]
		},
	}
}
