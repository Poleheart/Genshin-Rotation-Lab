package rules

import "github.com/genshinsim/gcsim/pkg/core/labtrace"

// Launch belongs only to the attack in flight. A completed Record keeps
// values, source IDs and frame numbers, never providers or host callbacks.
type Launch struct{ frozen []*Offer }

func (l Launch) Any() bool           { return len(l.frozen) > 0 }
func (r *Record) UseLaunch(l Launch) { r.launch = l }

func (s *Session) Capture(frame, actor, attack, cast int) Launch {
	var l Launch
	if s == nil || !s.hasLaunch {
		return l
	}
	for _, x := range s.offers {
		if x.AtLaunch == nil || x.Data.NativeSource != "" || x.Data.Actor >= 0 && x.Data.Actor != actor || !x.Alive() {
			continue
		}
		amount, ok := x.AtLaunch(attack, cast)
		if !ok {
			continue
		}
		f := *x
		f.AtLaunch = nil
		f.Alive = func() bool { return true }
		f.Sampled = nil
		f.Data.SampleFrame = labtrace.I(frame)
		f.Sample = func(r *Record) (float64, bool, bool) {
			_, ok, free := x.Sample(r)
			return amount, ok, free
		}
		l.frozen = append(l.frozen, &f)
	}
	return l
}

// Merge with providers still active at contact in registration order. The
// original provider may already be compacted out of s.offers.
func (s *Session) forRequest(r *Record) []*Offer {
	frozen := r.launch.frozen
	r.launch = Launch{}
	if len(frozen) == 0 {
		return s.offers
	}
	out := make([]*Offer, 0, len(s.offers)+len(frozen))
	for _, o := range s.offers {
		if o.AtLaunch != nil {
			continue
		}
		for len(frozen) > 0 && frozen[0].order < o.order {
			out = append(out, frozen[0])
			frozen = frozen[1:]
		}
		out = append(out, o)
	}
	return append(out, frozen...)
}
func (x *Offer) stamp(c *Contribution) {
	if x.Sampled != nil {
		c.SampleFrame = labtrace.I(x.Sampled())
	}
}
