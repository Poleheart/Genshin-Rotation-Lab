// Package labtrace records the actual instruction stream of one desktop
// sample. No listeners, timers, modifiers or random draws are installed.
package labtrace

import (
	"fmt"
	"math"
	"strconv"
	"strings"
)

const Format = "rotation-trace/1"
const MaxFrame = 36000

type Query struct {
	Start  int    `json:"start"`
	End    *int   `json:"end,omitempty"`
	Actor  *int   `json:"actor,omitempty"`
	Port   string `json:"port,omitempty"`
	Limit  int    `json:"limit"`
	Sample int    `json:"sample"`
	Values *bool  `json:"values,omitempty"`
}

func (q *Query) Check() error {
	if q.Start < 0 || q.Start > MaxFrame || q.End != nil && (*q.End < q.Start || *q.End > MaxFrame) {
		return fmt.Errorf("追踪范围应在 F0 至 F%d 内，结束帧不得早于开始帧", MaxFrame)
	}
	if q.Actor != nil && (*q.Actor < 0 || *q.Actor > 3) {
		return fmt.Errorf("追踪对象超出队伍")
	}
	if q.Limit == 0 {
		q.Limit = 50000
	}
	if q.Limit < 1 || q.Limit > 200000 || len(q.Port) > 160 {
		return fmt.Errorf("追踪上限为 1 到 200000 条，端口名称不超过 160 字节")
	}
	if q.Sample == 0 {
		q.Sample = 1
	}
	if q.Sample < 1 || q.Sample > 1000 {
		return fmt.Errorf("追踪样本应在 1 至 1000 内")
	}
	return nil
}

// Address identifies a location in the already-compiled, immutable IR. The
// desktop verifies the exact source and its source map before navigation.
type Address struct {
	Asset string `json:"asset,omitempty"`
	Path  string `json:"path,omitempty"`
}

// Healing is the exact native transaction. None of its fields is obtained
// by re-running stat callbacks when the trace is opened.
type Healing struct {
	Base       float64 `json:"base"`
	Given      float64 `json:"given"`
	Received   float64 `json:"received"`
	Raw        float64 `json:"raw"`
	BeforeDebt float64 `json:"beforeDebt"`
	AfterDebt  float64 `json:"afterDebt"`
	Accepted   float64 `json:"accepted"`
	Actual     float64 `json:"actual"`
	Overflow   float64 `json:"overflow"`
}

// QuotaUse identifies the request holding the last use at sampling time.
// A pending use can later be released. History stays as it was observed.
type QuotaUse struct {
	Hit     int  `json:"hit"`
	Target  int  `json:"target"`
	Frame   int  `json:"frame"`
	Pending bool `json:"pending"`
}
type Entry struct {
	BlockedBy   *QuotaUse `json:"blockedBy,omitempty"`
	Sample      string    `json:"sample,omitempty"`
	SourceFrame *int      `json:"sourceFrame,omitempty"`
	Scope       string    `json:"scope,omitempty"`
	Priority    int       `json:"priority,omitempty"`
	Healing     *Healing  `json:"healing,omitempty"`
	BindingID   int       `json:"bindingId,omitempty"`
	Holder      string    `json:"holder,omitempty"`
	Generation  int       `json:"generation,omitempty"`
	Definition  string    `json:"definition,omitempty"`
	SampleFrame *int      `json:"sampleFrame,omitempty"`
	Strike      int       `json:"strike,omitempty"`
	Contact     int       `json:"contact,omitempty"`
	ParentHit   int       `json:"parentHit,omitempty"`

	Recipient *int     `json:"recipient,omitempty"`
	Grants    []int    `json:"grants,omitempty"`
	Owner     *int     `json:"owner,omitempty"`
	Provider  string   `json:"provider,omitempty"`
	Quota     string   `json:"quota,omitempty"`
	Probe     string   `json:"probe,omitempty"`
	Inputs    []string `json:"inputs,omitempty"`

	Seq    int    `json:"seq"`
	Frame  int    `json:"frame"`
	Event  int    `json:"event"`
	Parent int    `json:"parent,omitempty"`
	Cause  int    `json:"cause,omitempty"`
	Kind   string `json:"kind"`
	Key    string `json:"key,omitempty"`
	Actor  int    `json:"actor"`
	Address
	Node     string   `json:"node,omitempty"`
	Port     string   `json:"port,omitempty"`
	Group    string   `json:"group,omitempty"`
	Mount    string   `json:"mount,omitempty"`
	Instance int      `json:"instance,omitempty"`
	Slot     string   `json:"slot,omitempty"`
	Target   *int     `json:"target,omitempty"`
	Hit      int      `json:"hit,omitempty"`
	Cast     string   `json:"cast,omitempty"`
	Local    *int     `json:"local,omitempty"`
	Block    string   `json:"block,omitempty"`
	Track    string   `json:"track,omitempty"`
	Before   *float64 `json:"before,omitempty"`
	After    *float64 `json:"after,omitempty"`
	Value    *float64 `json:"value,omitempty"`
	Baseline *float64 `json:"baseline,omitempty"`
	Native   *float64 `json:"native,omitempty"`
	Unit     string   `json:"unit,omitempty"`
	Note     string   `json:"note,omitempty"`
	State    string   `json:"state,omitempty"`
	Ticket   int      `json:"ticket,omitempty"`
	Log      int      `json:"log,omitempty"`
	Signal   int      `json:"signal,omitempty"`
}

func I(v int) *int { return &v }
func N[T ~int | ~float64](v T) *float64 {
	n := float64(v)
	if math.IsNaN(n) || math.IsInf(n, 0) {
		return nil
	}
	return &n
}
func B(v bool) *float64 {
	if v {
		return N(1)
	}
	return N(0)
}

type Tape struct {
	watches    []func() bool
	Reading    bool     `json:"-"`
	Format     string   `json:"format"`
	Query      Query    `json:"query"`
	Seed       string   `json:"seed"`
	Count      int      `json:"count"`
	Excluded   int      `json:"excluded"`
	Dropped    int      `json:"dropped"`
	FirstLost  *int     `json:"firstLost,omitempty"`
	LastLost   *int     `json:"lastLost,omitempty"`
	Entries    []Entry  `json:"entries"`
	Links      [][2]int `json:"links,omitempty"`
	HitLogs    [][2]int `json:"hitLogs,omitempty"`
	lastDamage int
	frame      *int
	current    Entry
	hit        int
}

func New(q Query, seed uint64, frame *int) (*Tape, error) {
	if err := q.Check(); err != nil {
		return nil, err
	}
	return &Tape{Format: Format, Seed: strconv.FormatUint(seed, 10), Query: q, frame: frame, Entries: make([]Entry, 0, min(1024, q.Limit))}, nil
}
func (t *Tape) Bind(f *int) { t.frame = f }
func (t *Tape) ID() int {
	if t == nil {
		return 0
	}
	return t.current.Event
}
func (t *Tape) Hit() int { t.hit++; return t.hit }
func (t *Tape) Current() Entry {
	if t == nil {
		return Entry{}
	}
	return t.current
}
func (t *Tape) InRange() bool {
	return t != nil && *t.frame >= t.Query.Start && (t.Query.End == nil || *t.frame <= *t.Query.End)
}
func (t *Tape) Values() bool {
	return t != nil && !t.Reading && (t.Query.Values == nil || *t.Query.Values)
}
func (t *Tape) append(e Entry, span bool) Entry {
	t.Count++
	e.Frame = *t.frame
	e.Seq = t.Count
	scope := t.current
	if span || scope.Event == 0 {
		e.Event = e.Seq
		if e.Parent == 0 {
			e.Parent = scope.Event
		}
	} else {
		e.Event = scope.Event
		if e.Parent == 0 {
			e.Parent = scope.Parent
		}
	}
	if e.Hit == 0 && scope.Hit > 0 {
		e.Hit = scope.Hit
		if e.Target == nil {
			e.Target = scope.Target
		}
	}
	if e.Signal == 0 {
		e.Signal = scope.Signal
	}
	if e.Cast == "" && scope.Actor == e.Actor {
		e.Cast = scope.Cast
		if e.Local == nil {
			e.Local = scope.Local
		}
	}
	if e.Asset == "" && e.Node == "" && e.Kind != "log" && e.Actor == scope.Actor {
		if e.Path == "" {
			e.Address = scope.Address
		} else {
			e.Asset = scope.Asset
		}
	}
	if e.Asset == scope.Asset && e.Actor == scope.Actor {
		if e.Block == "" {
			e.Block = scope.Block
			e.Track = scope.Track
		}
		if e.Mount == "" {
			e.Mount = scope.Mount
		}
		if e.Instance == 0 && e.Mount == scope.Mount {
			e.Instance = scope.Instance
		}
	}
	if !t.InRange() || t.Query.Actor != nil && e.Actor != *t.Query.Actor || t.Query.Port != "" && !(e.Port == t.Query.Port || e.Slot == t.Query.Port || e.Group == t.Query.Port || e.Key == t.Query.Port || e.Node == t.Query.Port || e.Path == t.Query.Port || strings.HasSuffix(e.Path, "."+t.Query.Port)) {
		t.Excluded++
	} else if len(t.Entries) >= t.Query.Limit {
		if t.Dropped == 0 {
			t.FirstLost = I(e.Frame)
			t.LastLost = I(e.Frame)
		}
		*t.LastLost = e.Frame
		t.Dropped++
	} else {
		t.Entries = append(t.Entries, e)
	}
	return e
}

// Put never calls into gameplay code. Sequence numbers also advance when
// filtered so two views of a run can be joined without guessing by time.
func (t *Tape) Put(e Entry) int {
	if t == nil || t.Reading {
		return 0
	}
	return t.append(e, false).Seq
}
func (t *Tape) Push(e Entry) func() {
	if t == nil || t.Reading {
		return func() {}
	}
	prev := t.current
	t.current = t.append(e, true)
	return func() { t.current = prev }
}

// Carry causal context through the real queues without creating a second
// task or changing queue priorities. Preserve hit identity only on frame-end work.
func (t *Tape) Watch(done func() bool) { t.watches = append(t.watches, done) }
func (t *Tape) Tick() {
	active := t.watches[:0]
	for _, done := range t.watches {
		if !done() {
			active = append(active, done)
		}
	}
	clear(t.watches[len(active):])
	t.watches = active
}
func (t *Tape) Task(fn func(), delay int) func() {
	saved := t.current
	if saved.Event == 0 {
		return fn
	}
	return func() {
		previous := t.current
		t.current = saved
		if delay > 0 {
			t.current.Hit = 0
			t.current.Target = nil
			t.current.Signal = 0
			if saved.Local != nil {
				t.current.Local = I(*saved.Local + *t.frame - saved.Frame)
			}
		}
		defer func() { t.current = previous }()
		fn()
	}
}
func (t *Tape) Log(raw, actor int, channel, name string) {
	if t.Reading || name == "lab.frame" {
		return
	}
	if t.current.Event != 0 && t.InRange() && len(t.Links) < t.Query.Limit && (t.Query.Actor == nil || t.current.Actor == *t.Query.Actor) {
		t.Links = append(t.Links, [2]int{raw, t.current.Event})
	}
	if channel == "damage" {
		t.lastDamage = raw
	}
	switch channel {
	case "action", "damage", "heal", "hurt", "warning", "user", "shield", "enemy", "construct", "player":
	case "character", "element":
		if name != "nefer charge phase" && !strings.Contains(name, " dew ") && !strings.HasPrefix(name, "蓝图命中") {
			return
		}
	default:
		return
	}
	t.Put(Entry{Kind: "log", Actor: actor, Key: channel, Log: raw})
}

// Register the exact damage event immediately after the enemy logger creates it.
// The channel also contains core hits which must not consume an enemy index.
func (t *Tape) LinkDamage() {
	if t == nil || t.Reading {
		return
	}
	raw := t.lastDamage
	t.lastDamage = 0
	// A zero-delay callback scheduled after the task queue drained runs on the
	// next frame. Keep its index even when only the settlement or the receiver
	// is selected. The bridge discards this lookup after resolving retained rows.
	if t.current.Hit == 0 || raw == 0 || *t.frame < t.Query.Start-1 || (t.Query.End != nil && *t.frame > *t.Query.End) {
		return
	}
	if len(t.Entries) < t.Query.Limit || len(t.Entries) > 0 && t.Entries[len(t.Entries)-1].Hit == t.current.Hit {
		t.HitLogs = append(t.HitLogs, [2]int{raw, t.current.Hit})
	}
}
