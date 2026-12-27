package rules

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"strconv"
	"sync/atomic"
)

// Binding is frozen into the plan. Graph identity and source are copied
// together, so updating a library asset cannot change an old rotation.
type Binding struct {
	Mode    string   `json:"mode"`
	Package Package  `json:"package"`
	Steps   []string `json:"steps"`
	Trace   bool     `json:"trace"`
}
type Setup struct {
	claims map[string]string
	*Program
	Mode  string
	Trace bool
}

func Resolve(b *Binding) (*Setup, error) {
	if b == nil || b.Mode == "native" {
		return nil, nil
	}
	if b.Mode != "compare" && b.Mode != "local" {
		return nil, fmt.Errorf("无效或未开放的规则模式 %s", b.Mode)
	}
	if len(b.Steps) != 1 || b.Steps[0] != Direct {
		return nil, fmt.Errorf("规则绑定必须仅包含一个已验收的普通直伤步骤，收到 %v", b.Steps)
	}
	p, err := Verify(b.Package)
	if err != nil {
		return nil, err
	}
	return &Setup{Program: p, Mode: b.Mode, Trace: b.Trace}, nil
}

// The CLI loads the immutable registry once, before starting sample workers.
// Each Core gets a separate mutable Session with independent IDs and effects.
var active atomic.Pointer[Setup]

func Install(s *Setup) { active.Store(s) }
func Open(seed int64, debug bool) *Session {
	cfg := active.Load()
	if cfg == nil {
		return nil
	}
	return cfg.New(seed, debug)
}
func (cfg *Setup) New(seed int64, debug bool) *Session {
	return &Session{Setup: cfg, seed: strconv.FormatUint(uint64(seed), 10), Detail: debug && cfg.Trace}
}

type Session struct {
	Tape       *labtrace.Tape
	offers     []*Offer
	registered int
	hasLaunch  bool
	*Setup
	seed         string
	Detail, Save bool
	Records      []*Record
	seq, ticket  int
}

type Record struct {
	launch        Launch
	traceSnapshot int
	origins       map[int]origin
	tape          *labtrace.Tape
	tickets       []*receipt
	calculated    bool
	Frozen
	Hash    string   `json:"hash"`
	Mode    string   `json:"mode"`
	Preview *Preview `json:"preview,omitempty"`
	Error   string   `json:"error,omitempty"`
	Applied bool     `json:"applied"`
	Crit    bool     `json:"crit"`
	Formula float64  `json:"formula"`
	After   float64  `json:"after"`
	Dealt   float64  `json:"dealt"`
	HasHP   bool     `json:"hasHP"`
	HPDelta float64  `json:"hpDelta"`
}

func (s *Session) Begin(frame, actor, target int) *Record {
	s.seq++
	r := &Record{tape: s.Tape, Frozen: Frozen{Frame: frame, Hit: s.seq, Actor: actor, Target: target, Seed: s.seed}, Hash: s.Hash, Mode: s.Mode}
	if s.Save {
		s.Records = append(s.Records, r)
	}
	return r
}
func (r *Record) NativeFlat(name string, owner int, v float64, before, after int) {
	if r == nil {
		return
	}
	if r.tape != nil {
		r.nativeEntry(name, owner, v, before, after)
	}
	r.Contributions = append(r.Contributions, Contribution{
		Port: "extra", Unit: Amount, Value: v, Source: name, Mount: "native", Owner: owner, Actor: r.Actor, Target: r.Target,
		Included: true, Before: &before, After: &after, Gate: "hit",
	})
}
func (s *Session) Calculate(r *Record) error {
	if r.calculated {
		if r.Error != "" && s.Mode == "local" {
			return fmt.Errorf("%s", r.Error)
		}
		return nil
	}
	r.calculated = true
	if r.Kind != Direct {
		return nil
	}
	defer r.settleFormula()
	var v Preview
	err := s.gather(r)
	if err == nil {
		if s.Tape != nil {
			v, err = s.Program.evaluate(&r.Frozen, s.Detail, s.observer(r))
		} else {
			v, err = s.Evaluate(&r.Frozen, s.Detail)
		}
	}
	if err != nil {
		r.Error = fmt.Sprintf("F%d 命中 %d 目标 %d · %v", r.Frame, r.Hit, r.Target, err)
		if s.Mode == "local" {
			return fmt.Errorf("%s", r.Error)
		}
		// Shadow evaluation is not allowed to abort the native battle.
		return nil
	}
	r.Preview = &v
	if s.Tape != nil {
		s.traceResult(r)
	}
	r.Applied = s.Mode == "local"
	return nil
}
