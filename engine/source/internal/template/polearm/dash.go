// Package polearm models the ordinary, untransformed polearm low plunge.
package polearm

import (
	_ "embed"
	"encoding/json"
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/model"
)

// Time the right-button press from the first landing ring. Each actor
// contributes one bracket regardless of the number of recordings. Keep
// earlier separate brackets when later trials overlap. For one-session
// data prefer the two distinct offsets bracketing a mixed result
// (Rosaria +29, Illuga +14). If only two offsets exist, keep both even when
// one (Xiangling and Yun Jin) or both (Flins) are mixed.
// These are estimates for planning, not guarantees that an input lands.
// The desktop reads the same table. A missing group preserves local timing.
//
//go:embed low_dash.json
var table []byte

type group struct {
	After   *int              `json:"after"`
	Samples map[string][2]int `json:"samples"`
}

func (g group) midpoint() (int, error) {
	if len(g.Samples) == 0 {
		if g.After != nil {
			return 0, fmt.Errorf("missing bounds")
		}
		return 0, nil
	}
	sum := 0
	for id, p := range g.Samples {
		if p[0] < 0 || p[1] <= p[0] || p[1] > 60 {
			return 0, fmt.Errorf("invalid bounds for %s", id)
		}
		sum += p[0] + p[1]
	}
	n := 2 * len(g.Samples)
	frames := (sum + n - 1) / n // round once after taking the mean
	if g.After == nil || frames != *g.After {
		return 0, fmt.Errorf("group timing should be %d", frames)
	}
	return frames, nil
}

var after = func() map[info.BodyType]int {
	var groups map[string]group
	if err := json.Unmarshal(table, &groups); err != nil {
		panic(err)
	}
	out := map[info.BodyType]int{}
	for name, g := range groups {
		value, ok := model.BodyType_value[name]
		if !ok || value == 0 {
			panic("unknown polearm body type " + name)
		}
		frames, err := g.midpoint()
		if err != nil {
			panic(fmt.Errorf("polearm %s: %w", name, err))
		}
		if frames > 0 {
			out[info.ConvertBodyType(model.BodyType(value))] = frames
		}
	}
	return out
}()

// ApplyDash adjusts one transition. Keep the original impact time, other
// cancels, and the end of the animation. Never modify a shared frame table.
func ApplyDash(m action.Info, body info.BodyType, impact int) action.Info {
	offset := after[body]
	if offset == 0 {
		return m
	}
	dash := impact + offset
	if dash > m.AnimationLength {
		return m
	}
	original := m.Frames
	if original(action.ActionDash) == dash && m.CanQueueAfter <= dash {
		return m
	}
	m.Frames = func(next action.Action) int {
		if next == action.ActionDash {
			return dash
		}
		return original(next)
	}
	m.CanQueueAfter = min(m.CanQueueAfter, dash)
	return m
}
