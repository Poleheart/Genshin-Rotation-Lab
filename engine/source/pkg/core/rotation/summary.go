// RotationLab extension. AGPL-3.0-or-later.
package rotation

import "sync"

// Counts belongs to one simulation. Receipt transitions, not the number
// of frames spent waiting, determine whether an input actually ran.
type Counts struct {
	Requested   int `json:"requested"`
	Executed    int `json:"executed"`
	Noop        int `json:"noop"`
	Rejected    int `json:"rejected"`
	Expired     int `json:"expired"`
	Waiting     int `json:"waiting"`
	Unstarted   int `json:"unstarted"`
	Later       int `json:"later"`
	Interrupted int `json:"interrupted"`
	Hold        int `json:"hold"`
	Nearest     int `json:"nearest"`
	Skip        int `json:"skip"`
	Pause       int `json:"pause"`
}

func (c *Counts) Receipt(status string) {
	switch status {
	case "requested":
		c.Requested++
	case "executed":
		c.Executed++
	case "rejected":
		c.Rejected++
	case "expired":
		c.Expired++
	case "noop":
		c.Noop++
	}
}
func (c *Counts) Lose(policy string) {
	switch policy {
	case "hold":
		c.Hold++
	case "nearest":
		c.Nearest++
	case "skip":
		c.Skip++
	default:
		c.Pause++
	}
}
func (c *Counts) Finish(remaining []Command, end int) {
	c.Waiting = c.Requested - c.Executed - c.Rejected - c.Expired - c.Noop
	// Untimed steps following an explicitly future request lie beyond the
	// same boundary, until the next explicit start frame.
	future := false
	for _, a := range remaining {
		if a.At > 0 {
			future = a.At > end
		}
		if future {
			c.Later++
		} else {
			c.Unstarted++
		}
	}
}

type Totals struct {
	Counts
	Samples            int `json:"samples"`
	Complete           int `json:"complete"`
	LostSamples        int `json:"lostSamples"`
	InterruptedSamples int `json:"interruptedSamples"`
}

// Batch is attached to one parsed file only for the stats pass. Replay
// and interactive seek parse a separate file and never increment it.
type Batch struct {
	mu  sync.Mutex
	sum Totals
}

func (b *Batch) Add(c Counts) {
	if b == nil {
		return
	}
	b.mu.Lock()
	defer b.mu.Unlock()
	t := &b.sum
	t.Samples++
	if c.Waiting+c.Expired+c.Rejected+c.Unstarted == 0 {
		t.Complete++
	}
	if c.Hold+c.Nearest+c.Skip+c.Pause != 0 {
		t.LostSamples++
	}
	if c.Interrupted != 0 {
		t.InterruptedSamples++
	}
	t.Requested += c.Requested
	t.Executed += c.Executed
	t.Noop += c.Noop
	t.Rejected += c.Rejected
	t.Expired += c.Expired
	t.Waiting += c.Waiting
	t.Unstarted += c.Unstarted
	t.Later += c.Later
	t.Interrupted += c.Interrupted
	t.Hold += c.Hold
	t.Nearest += c.Nearest
	t.Skip += c.Skip
	t.Pause += c.Pause
}
func (b *Batch) Totals() Totals {
	b.mu.Lock()
	defer b.mu.Unlock()
	return b.sum
}
