package shield

import (
	"maps"
	"slices"
	"sort"

	"github.com/genshinsim/gcsim/pkg/stats"
)

type endpoint struct {
	pos      int
	end      bool
	interval *stats.ShieldInterval
}
type byPosition []endpoint

func (p byPosition) Len() int      { return len(p) }
func (p byPosition) Swap(i, j int) { p[i], p[j] = p[j], p[i] }
func (p byPosition) Less(i, j int) bool {
	// on the same frame, ends come before starts
	return p[i].pos < p[j].pos || (p[i].pos == p[j].pos && p[i].end && !p[j].end)
}

// Sweep positive half-open intervals. Grouping transitions at the same
// frame avoids phantom shields and overlapping normalized intervals when
// different elements pick different shields.
func computeEffective(shields map[string][]stats.ShieldInterval) map[string][]stats.ShieldSingleInterval {
	var endpoints []endpoint
	for _, name := range slices.Sorted(maps.Keys(shields)) {
		for i := range shields[name] {
			v := &shields[name][i]
			if v.End <= v.Start {
				continue
			}
			endpoints = append(endpoints, endpoint{v.Start, false, v}, endpoint{v.End, true, v})
		}
	}
	sort.Stable(byPosition(endpoints))
	out := make(map[string][]stats.ShieldSingleInterval, len(elements)+1)
	for _, e := range elements {
		out[e.String()] = []stats.ShieldSingleInterval{}
	}
	out[normalized] = []stats.ShieldSingleInterval{}
	var active []*stats.ShieldInterval
	var prev [len(elements)]*stats.ShieldInterval
	add := func(key string, start, end int, hp float64, changed bool) {
		series := out[key]
		if !changed && len(series) > 0 && series[len(series)-1].End == start {
			series[len(series)-1].End = end
		} else {
			out[key] = append(series, stats.ShieldSingleInterval{Start: start, End: end, HP: hp})
		}
	}
	for i := 0; i < len(endpoints); {
		start := endpoints[i].pos
		for i < len(endpoints) && endpoints[i].pos == start {
			p := endpoints[i]
			if p.end {
				if j := slices.Index(active, p.interval); j >= 0 {
					active = slices.Delete(active, j, j+1)
				}
			} else {
				active = append(active, p.interval)
			}
			i++
		}
		if i == len(endpoints) || len(active) == 0 {
			continue
		}
		end := endpoints[i].pos
		var sum float64
		changed := false
		for j, e := range elements {
			key := e.String()
			best := active[0]
			for _, v := range active[1:] {
				if v.HP[key] > best.HP[key] {
					best = v
				}
			}
			add(key, start, end, best.HP[key], prev[j] != best)
			changed = changed || prev[j] != best
			prev[j] = best
			sum += best.HP[key]
		}
		add(normalized, start, end, sum/float64(len(elements)), changed)
	}
	return out
}
