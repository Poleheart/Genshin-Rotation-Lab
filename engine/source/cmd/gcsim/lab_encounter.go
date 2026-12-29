// RotationLab extension. AGPL-3.0-or-later.
package main

import (
	"encoding/json"
	"os"
	"slices"
	"sync"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A fixed-length DPS sample and a time-to-kill sample answer different
// questions. Keep a separate distribution without changing the RNG stream,
// the simulation duration or the game simulator's public result schema.
type encounterBatch struct {
	mu       sync.Mutex
	samples  int
	finished []int
}

type encounterResult struct {
	Samples int `json:"samples"`
	Defeats int `json:"defeats"`
	// Nil for zero victories. Units are frames at 60 Hz, not seconds.
	Median  *float64 `json:"median,omitempty"`
	Mean    *float64 `json:"mean,omitempty"`
	Fastest int      `json:"fastest,omitempty"`
	Slowest int      `json:"slowest,omitempty"`
}

func (b *encounterBatch) observe(targets []info.Target) {
	found, win, last := false, true, 0
	for _, t := range targets {
		v, ok := t.(interface{ EncounterFinish() (bool, int) })
		if !ok {
			continue
		}
		main, frame := v.EncounterFinish()
		if !main {
			continue
		}
		found = true
		if frame < 0 {
			win = false
			break
		}
		last = max(last, frame)
	}
	if !found {
		return
	}
	b.mu.Lock()
	b.samples++
	if win {
		b.finished = append(b.finished, last)
	}
	b.mu.Unlock()
}

func (b *encounterBatch) result() encounterResult {
	b.mu.Lock()
	defer b.mu.Unlock()
	n := len(b.finished)
	out := encounterResult{Samples: b.samples, Defeats: n}
	if n == 0 {
		return out
	}
	slices.Sort(b.finished)
	median := float64(b.finished[(n-1)/2]+b.finished[n/2]) / 2
	sum := 0.
	for _, f := range b.finished {
		sum += float64(f)
	}
	mean := sum / float64(n)
	out.Median, out.Mean = &median, &mean
	out.Fastest, out.Slowest = b.finished[0], b.finished[n-1]
	return out
}

func (b *encounterBatch) save(filename string) error {
	out := b.result()
	if out.Samples == 0 {
		return nil
	}
	data, err := json.Marshal(out)
	if err != nil {
		return err
	}
	return os.WriteFile(filename, data, 0600)
}
