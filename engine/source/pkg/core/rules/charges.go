package rules

import "github.com/genshinsim/gcsim/pkg/core/labtrace"

// A quota belongs to a single binding set on one recipient. Multiple effect
// slots may reference the same pointer. A fresh application gets a new
// pointer, even when it reuses the same key and display name.
type Quota struct {
	Key, Policy                    string
	Maximum                        int
	remaining, held                int
	lastHit, lastFrame, lastTarget int
	pending                        []labtrace.QuotaUse
}

func NewQuota(key, policy string, n int) *Quota {
	return &Quota{Key: key, Policy: policy, Maximum: n, remaining: n, lastFrame: -1, lastTarget: -1}
}
func (q *Quota) Available() int { return q.remaining - q.held }
func (q *Quota) Read(field string) float64 {
	if q == nil {
		return 0
	}
	switch field {
	case "remaining":
		return float64(q.remaining)
	case "available":
		return float64(q.Available())
	case "spent":
		return float64(q.Maximum - q.remaining)
	case "lastFrame":
		return float64(q.lastFrame)
	case "lastTarget":
		return float64(q.lastTarget)
	case "lastHit":
		return float64(q.lastHit)
	}
	return 0
}

// A reservation is scoped to a single request. It cannot be shared by two
// targets, even if the simulator delivers both hits on the same frame.
type receipt struct {
	source        *Offer
	traceID       int
	id            int
	q             *Quota
	before, after int
	rows          []int
	valid         func() bool
	held, done    bool
	status        string
	blockedBy     *labtrace.QuotaUse
}

func (s *Session) reserve(r *Record, x *Offer, c *Contribution, free bool, row int) *receipt {
	q := x.Quota
	if q == nil {
		return nil
	}
	c.Quota = q.Key
	c.Gate = q.Policy
	for _, t := range r.tickets {
		if t.q == q {
			t.attach(row, c)
			return t
		}
	}
	s.ticket++
	before := q.Available()
	t := &receipt{id: s.ticket, q: q, before: before, after: before, valid: x.Alive}
	r.tickets = append(r.tickets, t)
	switch {
	case before <= 0:
		t.done = true
		t.status = "empty"
		if n := len(q.pending); n > 0 {
			use := q.pending[n-1]
			t.blockedBy = &use
		} else if q.lastHit > 0 {
			t.blockedBy = &labtrace.QuotaUse{Hit: q.lastHit, Target: q.lastTarget, Frame: q.lastFrame}
		}
	case s.Mode != "local":
		t.done = true
		t.status = "preview"
	case free:
		t.done = true
		t.status = "exempt"
	default:
		q.held++
		q.pending = append(q.pending, labtrace.QuotaUse{Hit: r.Hit, Target: r.Target, Frame: r.Frame, Pending: true})
		t.held = true
		t.status = "reserved"
	}
	t.attach(row, c)
	if r.tape != nil {
		t.source = x
		t.traceID = r.offerEntry(x, *c, "reserve", t.status, q.Available())
	}
	return t
}
func (t *receipt) attach(row int, c *Contribution) {
	c.Ticket = t.id
	// Do not point a saved contribution at fields inside the live receipt:
	// that would retain the provider and the entire simulation through replay.
	before, after := t.before, t.after
	c.Before = &before
	c.After = &after
	c.Status = t.status
	if t.status == "empty" {
		c.Reason = "可用次数不足"
		c.BlockedBy = t.blockedBy
		c.Value = 0
	}
	t.rows = append(t.rows, row)
}
func (t *receipt) finish(r *Record, commit bool, status string) {
	if t.done {
		return
	}
	t.done = true
	if t.held {
		t.q.held--
		for i, p := range t.q.pending {
			if p.Hit == r.Hit {
				t.q.pending = append(t.q.pending[:i], t.q.pending[i+1:]...)
				break
			}
		}
		t.held = false
	}
	if !t.valid() {
		commit = false
		status = "expired"
	}
	if commit {
		t.q.remaining--
		t.q.lastFrame = r.Frame
		t.q.lastTarget = r.Target
		t.q.lastHit = r.Hit
		t.after = t.before - 1
	}
	t.status = status
	if r.tape != nil && t.source != nil {
		r.settledEntry(t)
	}
	for _, i := range t.rows {
		r.Contributions[i].Status = status
		*r.Contributions[i].After = t.after
	}
}
func (t *receipt) selected(p *Preview) bool {
	for _, i := range p.Used {
		for _, idx := range t.rows {
			if i == idx {
				return true
			}
		}
	}
	return false
}
func (r *Record) settleFormula() {
	for _, t := range r.tickets {
		if t.done {
			continue
		}
		if r.Preview == nil {
			t.finish(r, false, "aborted")
			continue
		}
		if t.q.Policy == "hit" {
			t.finish(r, true, "hit")
			continue
		}
		if !t.selected(r.Preview) {
			t.finish(r, false, "unselected")
			continue
		}
		if t.q.Policy == "selected" {
			t.finish(r, true, "selected")
		}
	}
}

// DetachTarget releases pending work if the target was already removed
// before damage delivery. Keys are allocated monotonically for each Core.
// Charges settled on hit/selection were already committed by design.
func (r *Record) DetachTarget() {
	for _, t := range r.tickets {
		t.finish(r, false, "targetGone")
	}
	r.tickets = nil
}

// The damage callback is deferred to frame end. Reserve immediately so the
// next target cannot spend a pending last use. A released use becomes
// available on the next request without rewriting earlier results.
func (r *Record) SettleDamage(actual float64) {
	for _, t := range r.tickets {
		if !t.done {
			if actual > 0 {
				t.finish(r, true, "dealt")
			} else {
				t.finish(r, false, "noDamage")
			}
		}
	}
	// Never retain a live Buff or a character graph through a saved trace.
	r.tickets = nil
}
