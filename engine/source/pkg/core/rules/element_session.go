package rules

import (
	"fmt"
	"sync/atomic"
)

// Only the compiled setup is shared. Contacts, quotas, timers, precursors
// and debug records belong to a single sample.
var activeElements atomic.Pointer[ElementSetup]

func InstallElements(s *ElementSetup) { activeElements.Store(s) }
func OpenElements(debug bool) *ElementSession {
	if setup := activeElements.Load(); setup != nil {
		return setup.NewSession(debug)
	}
	return nil
}
func (s *ElementSetup) NewSession(debug bool) *ElementSession {
	return &ElementSession{ElementSetup: s, Debug: debug, Detail: debug && s.Trace}
}

type ElementSession struct {
	*ElementSetup
	Debug, Detail                bool
	Log                          func(ElementRecord)
	OnError                      func(error)
	err                          error
	hit, seq, budgetFrame, count int
}

// OriginalAdmission holds raw durability in engine units. Do not round-trip
// through U or truncate the decay time for fractional reaction remainders.
type OriginalAdmission struct {
	Raw, Amount, Decay float64
}

type ElementContact struct {
	Admission                                       OriginalAdmission
	Hit, Parent, Actor, Target, SourceFrame, Object int
	Ability, From, Custom, Reaction, Path           string
	Amount                                          float64
	Duration                                        int
	Only, Request, Blocked, Resolved, Attached      bool
}
type ElementRecord struct {
	Coefficient float64            `json:"coefficient,omitempty"`
	Rule        string             `json:"rule,omitempty"`
	Object      int                `json:"object,omitempty"`
	Seq         int                `json:"seq"`
	Kind        string             `json:"kind"`
	Frame       int                `json:"frame"`
	Hit         int                `json:"hit,omitempty"`
	Parent      int                `json:"parent,omitempty"`
	Actor       int                `json:"actor"`
	Target      int                `json:"target"`
	Ability     string             `json:"ability,omitempty"`
	SourceFrame int                `json:"sourceFrame"`
	Only        bool               `json:"only,omitempty"`
	From        string             `json:"from,omitempty"`
	Element     string             `json:"element,omitempty"`
	Reaction    string             `json:"reaction,omitempty"`
	Path        string             `json:"path,omitempty"`
	Aura        string             `json:"aura,omitempty"`
	Owner       int                `json:"owner,omitempty"`
	Reverse     bool               `json:"reverse,omitempty"`
	Incoming    float64            `json:"incoming,omitempty"`
	Before      float64            `json:"before,omitempty"`
	Spent       float64            `json:"spent,omitempty"`
	After       float64            `json:"after"`
	Due         int                `json:"due,omitempty"`
	Reason      string             `json:"reason,omitempty"`
	Value       float64            `json:"value"`
	Native      *float64           `json:"native,omitempty"`
	Applied     bool               `json:"applied,omitempty"`
	Inputs      map[string]float64 `json:"inputs,omitempty"`
	Preview     *FormulaPreview    `json:"preview,omitempty"`
}

func (s *ElementSession) NewContact(actor, target, source int, ability, from string, only bool) *ElementContact {
	s.hit++
	return &ElementContact{Hit: s.hit, Actor: actor, Target: target, SourceFrame: source, Ability: ability, From: from, Only: only}
}

func (c *ElementContact) ID() string {
	if c.Custom != "" {
		return c.Custom
	}
	return c.From
}
func (c *ElementContact) Row(frame int, kind string) ElementRecord {
	return ElementRecord{Kind: kind, Frame: frame, Hit: c.Hit, Parent: c.Parent, Object: c.Object, Actor: c.Actor, Target: c.Target, SourceFrame: c.SourceFrame,
		Ability: c.Ability, Only: c.Only, From: c.From, Element: c.ID(), Reaction: c.Reaction, Path: c.Path}
}
func (s *ElementSession) Emit(r ElementRecord) {
	if !s.Debug || s.Log == nil {
		return
	}
	s.seq++
	r.Seq = s.seq
	if !s.Detail {
		r.Preview = nil
		r.Inputs = nil
	}
	s.Log(r)
}
func (s *ElementSession) Fail(err error) {
	if s.err != nil {
		return
	}
	s.err = err
	if s.OnError != nil {
		s.OnError(err)
	}
}
func (s *ElementSession) Err() error { return s.err }
func (s *ElementSession) Claim(f int, who string) bool {
	if s.err != nil {
		return false
	}
	if s.budgetFrame != f {
		s.budgetFrame = f
		s.count = 0
	}
	s.count++
	if s.count > s.Source.Budget {
		s.Fail(fmt.Errorf("元素规则集 %s · F%d · %s 超出每帧 %d 个公式或请求的预算", s.Source.Name, f, who, s.Source.Budget))
		return false
	}
	return true
}

// Evaluate exactly once. No partial mutation is allowed on a failed formula.
func (s *ElementSession) Compute(p *Program, in map[string]float64, rec *ElementRecord) FormulaPreview {
	if !s.Claim(rec.Frame, p.Source.Name) {
		return FormulaPreview{}
	}
	v, err := p.Formula(in, s.Detail)
	if err != nil {
		s.Fail(fmt.Errorf("元素规则集 %s · F%d · %s · %w", s.Source.Name, rec.Frame, p.Source.Name, err))
		return FormulaPreview{}
	}
	if s.Detail {
		rec.Inputs = in
		rec.Preview = &v
	}
	rec.Value = v.Value
	return v
}

// Native formulas are given the actual sampled inputs and the result of the
// native arithmetic. Never resample the receiver, crit roll, or a bonus here.
func (s *ElementSession) NativeValue(rec ElementRecord, in map[string]float64, native float64) (float64, bool) {
	p := s.native[rec.Path]
	if p == nil {
		return native, false
	}
	v := s.Compute(p, in, &rec)
	rec.Native = &native
	rec.Applied = s.Mode == "local" && v.Allowed && s.err == nil
	if !v.Allowed {
		rec.Reason = "gate"
	}
	s.Emit(rec)
	if rec.Applied {
		return v.Value, true
	}
	return native, false
}
