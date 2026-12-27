package rules

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

type origin struct {
	address labtrace.Address
	cause   int
}

// Only the actual traversal reports a value. A skipped arm of a select,
// and/or or a muted input never causes an extra evaluation for inspection.
func (s *Session) observer(r *Record) func(Code, string, float64) {
	return func(n Code, origin string, v float64) {
		if !s.Tape.Values() && n.Probe == "" && n.Op != "port" {
			return
		}
		e := labtrace.Entry{Actor: r.Actor, Kind: "formula", Key: n.Op, Address: labtrace.Address{Asset: "rule", Path: n.ID}, Group: n.Group, Node: origin, Port: n.Ref, Probe: n.Probe, Value: labtrace.N(v), Unit: string(n.Unit)}
		if n.Probe != "" {
			if old, ok := r.Native[n.Probe]; ok {
				e.Native = labtrace.N(old)
			}
		}
		if n.Op == "input" {
			e.Kind = "input"
			e.Native = labtrace.N(v)
		}
		if n.Op == "port" {
			e.Kind = "port"
			// An unconnected optional port has a defined identity, not a
			// measured native probe. Store the two references separately.
			for _, p := range s.Program.Source.Ports {
				if p.ID != n.Ref || p.Required {
					continue
				}
				base := p.Default
				if p.Output() == Factor && p.Unit == Percent {
					base = 1
				}
				e.Baseline = labtrace.N(base)
				break
			}
		}
		for _, idx := range n.Args {
			e.Inputs = append(e.Inputs, s.Code[idx].ID)
		}
		s.Tape.Put(e)
	}
}
func (s *Session) traceResult(r *Record) {
	p := r.Preview
	for _, i := range p.Used {
		if i < 0 || i >= len(r.Contributions) {
			continue
		}
		c := r.Contributions[i]
		entry := r.sourceLine(c, "selected")
		if src, ok := r.origins[i]; ok {
			entry.Address = src.address
			entry.Cause = src.cause
		} else if c.Mount == "native" {
			entry.Asset = "native/" + c.Source
		}
		entry.Note = "本次公式实际采用的修正"
		r.tape.Put(entry)
	}
	if first := p.First; first != nil {
		s.Tape.Put(labtrace.Entry{Kind: "difference", Actor: r.Actor, Key: "首个公式差异", Node: first.ID, Probe: first.Field, Address: labtrace.Address{Asset: "rule"}, Native: labtrace.N(first.Native), Value: labtrace.N(first.Value)})
	}
	src := s.Code[s.result]
	origin := src.Origin
	if origin == "" {
		origin = src.ID
	}
	s.Tape.Put(labtrace.Entry{Kind: "result", Actor: r.Actor, Key: "直伤公式", Address: labtrace.Address{Asset: "rule", Path: src.ID}, Node: origin, Group: src.Group, Native: labtrace.N(r.Native["final"]), Value: labtrace.N(p.Value), Unit: "damage", State: s.Mode})
}
func (r *Record) sourceLine(c Contribution, kind string) labtrace.Entry {
	e := labtrace.Entry{
		BindingID: c.BindingID, Holder: c.Holder, Definition: c.Definition, Generation: c.Generation,
		BlockedBy: c.BlockedBy, Priority: c.Priority, Sample: c.Sample, SampleFrame: c.SampleFrame, Scope: c.Path,
		Strike: r.AttackID, Contact: r.ContactID, SourceFrame: labtrace.I(r.SourceFrame),
		Kind: kind, Actor: r.Actor, Owner: labtrace.I(c.Owner), Provider: c.Source, Key: c.Key, Port: c.Port, Value: labtrace.N(c.Value), Unit: string(c.Unit), Ticket: c.Ticket, Slot: c.Slot, Quota: c.Quota, Mount: c.Mount, Instance: c.Serial, Hit: r.Hit, Target: labtrace.I(r.Target)}
	if c.Receiver > 0 {
		e.Recipient = labtrace.I(c.Receiver - 1)
	}
	return e
}
func (r *Record) nativeEntry(name string, owner int, v float64, before, after int) {
	r.tape.Put(labtrace.Entry{Kind: "settle", Actor: r.Actor, Owner: labtrace.I(owner), Provider: name, Address: labtrace.Address{Asset: "native/" + name}, Key: name, Port: "extra", Before: labtrace.N(before), After: labtrace.N(after), Value: labtrace.N(v), Unit: "amount", State: "native", Note: "原生命中时读取并计入附加值"})
}
func (r *Record) FilteredOffer(x *Offer, reason string) {
	if r.tape == nil {
		return
	}
	e := r.sourceLine(x.Data, "skip")
	e.Address = x.Addr
	e.Cause = x.Cause
	e.Note = reason
	e.Value = nil
	r.tape.Put(e)
}
func (r *Record) offerEntry(x *Offer, c Contribution, kind, state string, after int) int {
	e := r.sourceLine(c, kind)
	e.Address = x.Addr
	e.Cause = x.Cause
	e.State = state
	if c.Before != nil {
		e.Before = labtrace.N(*c.Before)
		e.After = labtrace.N(after)
		e.Note = c.Reason
		if e.Note == "" {
			gate := map[string]string{"hit": "命中", "damage": "造成伤害", "dealt": "实际造成伤害", "crit": "暴击", "selected": "被采用"}[c.Gate]
			if gate == "" {
				gate = c.Gate
			}
			e.Note = "本次命中前的可用次数，扣次条件为" + gate
		}
	} else {
		e.Note = fmt.Sprintf("发射 F%d · 伤害快照 F%d · 命中 F%d", r.SourceFrame, r.traceSnapshot, r.Frame)
		if c.SampleFrame != nil {
			e.Note += fmt.Sprintf(" · 修正取值 F%d", *c.SampleFrame)
		}
	}
	id := r.tape.Put(e)
	if kind == "offer" {
		if r.origins == nil {
			r.origins = make(map[int]origin)
		}
		r.origins[len(r.Contributions)] = origin{x.Addr, id}
	}
	return id
}
func (r *Record) settledEntry(t *receipt) {
	c := r.Contributions[t.rows[0]]
	e := r.sourceLine(c, "settle")
	e.Address = t.source.Addr
	e.Cause = t.traceID
	e.State = t.status
	e.Before = labtrace.N(t.before)
	e.After = labtrace.N(t.after)
	e.Note = "本次预留与结算共用一张凭据"
	r.tape.Put(e)
}

// Calculation can ask for an addition before the regular result header
// populates SnapshotFrame. Preserve the frame from the incoming hit.
func (r *Record) TraceSnapshot(frame int) { r.traceSnapshot = frame }
