package rules

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// Offer only evaluates a number when the caller freezes a new request. It
// does not survive into the numerical program or saved replay. At most one
// registration exists for a live effect slot, even when a clock is refreshed.
type Offer struct {
	order int
	// AtLaunch reads only the numeric payload. Filter and shared quota are
	// settled per receiver at contact, even if the live holder has ended.
	AtLaunch func(attack, cast int) (float64, bool)
	Sampled  func() int
	Addr     labtrace.Address
	Cause    int
	Data     Contribution
	Alive    func() bool
	Sample   func(*Record) (value float64, eligible, free bool)
	Quota    *Quota
}

func (s *Session) Register(x *Offer) {
	if s == nil {
		return
	}
	if len(s.offers) > 256 {
		active := s.offers[:0]
		for _, v := range s.offers {
			if v.Alive() {
				active = append(active, v)
			}
		}
		clear(s.offers[len(active):])
		s.offers = active
	}
	s.hasLaunch = s.hasLaunch || x.AtLaunch != nil
	s.registered++
	x.order = s.registered
	s.offers = append(s.offers, x)
}
func (s *Session) gather(r *Record) error {
	offers := s.forRequest(r)
	if len(offers) > 4096 {
		return fmt.Errorf("规则修正超过 4096 份，请检查刷新与移除")
	}
	// All provider slots for this request see the same pre-reservation
	// availability, even if the user changes their display order. Previous
	// requests (including targets in this frame) have already reserved.
	type candidate struct {
		offer *Offer
		free  bool
	}
	start := len(r.Contributions)
	var selected []candidate
	for _, x := range offers {
		c := x.Data
		if x.AtLaunch != nil || c.NativeSource != "" || c.Actor >= 0 && c.Actor != r.Actor || !x.Alive() {
			continue
		}
		c.Actor = r.Actor
		c.Target = r.Target
		amount, ok, free := x.Sample(r)
		if !ok {
			continue
		}
		if !c.Unit.accepts(amount) {
			return fmt.Errorf("修正 %s / %s · %s 返回非法 %s", c.Mount, c.Key, c.Slot, c.Unit)
		}
		c.Value = amount
		x.stamp(&c)
		if s.Tape != nil {
			r.offerEntry(x, c, "offer", "", 0)
		}
		selected = append(selected, candidate{offer: x, free: free})
		r.Contributions = append(r.Contributions, c)
	}
	for i, v := range selected {
		s.reserve(r, v.offer, &r.Contributions[start+i], v.free, start+i)
	}
	return nil
}
