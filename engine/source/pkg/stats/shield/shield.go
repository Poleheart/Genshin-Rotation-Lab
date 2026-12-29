package shield

import (
	"maps"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/stats"
)

var elements = [...]attributes.Element{
	attributes.Anemo,
	attributes.Cryo,
	attributes.Electro,
	attributes.Geo,
	attributes.Hydro,
	attributes.Pyro,
	attributes.Dendro,
	attributes.Physical,
}

const normalized = "normalized"

func init() {
	stats.Register(stats.Config{
		Name: "shield",
		New:  NewStat,
	})
}

type buffer struct {
	shields map[string][]stats.ShieldInterval
}

// Re-read the handler after it has compacted its slice. A hit may remove a
// shield, update a stacking bonus, or issue a replacement from a listener.
// Only the last observation on a frame has a positive duration.
func NewStat(c *core.Core) (stats.Collector, error) {
	out := buffer{shields: make(map[string][]stats.ShieldInterval)}
	open := make(map[string]bool)
	track := func(_ ...any) {
		live := c.Player.Shields.List()
		if len(live) == 0 && len(open) == 0 {
			return
		}
		var bonus float64
		if len(live) > 0 {
			bonus = c.Player.Shields.ShieldBonus()
		}
		// Several recipients can have independent shields with the same label.
		// Keep one time series per label, taking the strongest for each element.
		now := make(map[string]stats.ShieldInterval, len(live))
		for _, sh := range live {
			name := sh.Desc()
			v := now[name]
			if v.HP == nil {
				v = stats.ShieldInterval{Start: c.F, End: sh.Expiry(), HP: make(map[string]float64, len(elements)+1)}
			}
			v.End = max(v.End, sh.Expiry())
			for _, e := range elements {
				key := e.String()
				v.HP[key] = max(v.HP[key], sh.ShieldStrength(e, bonus))
			}
			now[name] = v
		}
		for name := range open {
			if _, ok := now[name]; ok {
				continue
			}
			history := out.shields[name]
			history[len(history)-1].End = c.F
			delete(open, name)
		}
		for name, v := range now {
			var sum float64
			for _, e := range elements {
				sum += v.HP[e.String()]
			}
			v.HP[normalized] = sum / float64(len(elements))
			history := out.shields[name]
			if open[name] {
				prev := &history[len(history)-1]
				if prev.Start == c.F {
					*prev = v
					continue
				}
				if same(prev.HP, v.HP) {
					prev.End = v.End
					continue
				}
				prev.End = c.F
			}
			out.shields[name] = append(history, v)
			open[name] = true
		}
	}
	// OnShieldHit is post-absorption and also covers direct phase costs. A
	// zero-delay task can run a frame late for damage from an end-of-frame area.
	for _, ev := range []event.Event{event.OnShielded, event.OnShieldBreak, event.OnShieldHit, event.OnShieldAdjusted, event.OnCharacterSwap} {
		c.Events.Subscribe(ev, track, "stats-shield-log")
	}
	return &out, nil
}

func (b buffer) Flush(core *core.Core, result *stats.Result) {
	shields := make([]stats.ShieldStats, 0, len(b.shields))
	for _, name := range slices.Sorted(maps.Keys(b.shields)) {
		b.shields[name] = slices.DeleteFunc(b.shields[name], func(v stats.ShieldInterval) bool { return v.End <= v.Start })
		if len(b.shields[name]) == 0 {
			continue
		}
		shield := stats.ShieldStats{
			Name:      name,
			Intervals: b.shields[name],
		}
		shields = append(shields, shield)
	}

	result.ShieldResults = stats.ShieldResult{
		Shields:         shields,
		EffectiveShield: computeEffective(b.shields),
	}
}

func same(i, j map[string]float64) bool {
	for _, e := range elements {
		if i[e.String()] != j[e.String()] {
			return false
		}
	}
	return true
}
