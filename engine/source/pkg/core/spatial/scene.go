// RotationLab extension. AGPL-3.0-or-later.
// Package spatial records the actual geometry of one replay. It has no
// scheduler, random source, combat callbacks or authority to move a target.
package spatial

import (
	"math"
	"slices"
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Start and End are inclusive frame-end observations. Poses are steps, not
// keyframes to interpolate. A teleport never sweeps through the gap.
type Track struct {
	Slot       int     `json:"slot,omitempty"`
	Instance   int     `json:"instance,omitempty"`
	Generation int     `json:"generation,omitempty"`
	Height     float64 `json:"height,omitempty"`
	ID         string  `json:"id"`
	Kind       string  `json:"kind"`
	Name       string  `json:"name,omitempty"`
	Owner      int     `json:"owner"`
	Start      int     `json:"start"`
	End        int     `json:"end"`
	Steps      []Pose  `json:"steps"`
}

// Intent is a snapshot of the enemy decision, not another attack. The
// renderer reads the actual target and geometry, it does not retarget.
type Intent struct {
	Focus  string  `json:"focus,omitempty"`
	Reason string  `json:"reason,omitempty"`
	State  string  `json:"state"`
	Node   string  `json:"node,omitempty"`
	Move   string  `json:"move,omitempty"`
	Start  int     `json:"start,omitempty"`
	Lock   int     `json:"lock,omitempty"`
	Strike int     `json:"strike,omitempty"`
	End    int     `json:"end,omitempty"`
	Part   int     `json:"part,omitempty"`
	X      float64 `json:"x,omitempty"`
	Y      float64 `json:"y,omitempty"`
	Inner  float64 `json:"inner,omitempty"`
}

type Pose struct {
	Intent  *Intent  `json:"intent,omitempty"`
	Count   int      `json:"count,omitempty"` // stacks sharing one logical position
	Frame   int      `json:"f"`
	X       float64  `json:"x"`
	Y       float64  `json:"y"`
	DX      float64  `json:"dx,omitempty"`
	DY      float64  `json:"dy,omitempty"`
	Radius  float64  `json:"r,omitempty"`
	Primary bool     `json:"primary,omitempty"`
	Area    *Shape   `json:"area,omitempty"`
	Members []string `json:"members,omitempty"`
}

type Shape struct {
	Kind   string         `json:"kind"`
	X      float64        `json:"x,omitempty"`
	Y      float64        `json:"y,omitempty"`
	DX     float64        `json:"dx,omitempty"`
	DY     float64        `json:"dy,omitempty"`
	Radius float64        `json:"r,omitempty"`
	Angle  float64        `json:"angle,omitempty"`
	Inner  float64        `json:"inner,omitempty"`
	Width  float64        `json:"width,omitempty"`
	Length float64        `json:"length,omitempty"`
	Key    info.TargetKey `json:"key,omitempty"`
}

func Geometry(s info.Shape) Shape {
	switch a := s.(type) {
	case *info.SingleTarget:
		return Shape{Kind: "target", Key: a.Target}
	case *info.Circle:
		p := a.Pos()
		d, angle := a.Sector()
		shape := Shape{Kind: "circle", X: p.X, Y: p.Y, Radius: a.Radius()}
		if angle < 360 {
			shape.Kind, shape.DX, shape.DY, shape.Angle = "fan", d.X, d.Y, angle
		}
		return shape
	case *info.Rectangle:
		p := a.Pos()
		d, w, l := a.Axes()
		return Shape{Kind: "box", X: p.X, Y: p.Y, DX: d.X, DY: d.Y, Width: w, Length: l}
	}
	return Shape{Kind: "none"}
}

func (a Shape) valid() bool {
	return finite(a.X, a.Y, a.Radius, a.Angle, a.Width, a.Length, a.DX, a.DY, a.Inner) && a.Inner >= 0 && a.Inner <= a.Radius
}
func finite(values ...float64) bool {
	for _, v := range values {
		if math.IsNaN(v) || math.IsInf(v, 0) {
			return false
		}
	}
	return true
}
func (p Pose) same(q Pose) bool {
	return (p.Intent == q.Intent || p.Intent != nil && q.Intent != nil && *p.Intent == *q.Intent) && p.X == q.X && p.Y == q.Y && p.DX == q.DX && p.DY == q.DY && p.Radius == q.Radius &&
		p.Primary == q.Primary && p.Count == q.Count && (p.Area == q.Area || p.Area != nil && q.Area != nil && *p.Area == *q.Area) &&
		slices.Equal(p.Members, q.Members)
}

type Tape struct {
	// Observer is sampled at selection and contact, before damage can move or kill a target.
	Observer               func() *Observer `json:"-"`
	Version                int              `json:"version"`
	Seed                   string           `json:"seed"`
	End                    int              `json:"end"`
	Tracks                 []*Track         `json:"tracks"`
	Attacks                []*Attack        `json:"attacks"`
	Cut                    *int             `json:"cut,omitempty"`
	Invalid                int              `json:"invalid,omitempty"`
	f                      *int
	last                   map[string]*Track
	geo                    map[construct.Construct]string
	steps, checks, damages int
	open                   *Check
	serial                 int
	sites                  []site
}

func New(seed uint64, f *int) *Tape {
	return &Tape{Version: 1, Seed: strconv.FormatUint(seed, 10), f: f, last: make(map[string]*Track), geo: make(map[construct.Construct]string),
		Tracks: []*Track{}, Attacks: []*Attack{}}
}
func TargetID(k info.TargetKey) string { return "t" + strconv.Itoa(int(k)) }
func ObjectID(instance int) string     { return "o" + strconv.Itoa(instance) }

// Equal construct keys are legal, e.g. the three moondrifts born on one frame.
func (t *Tape) ConstructID(c construct.Construct) string {
	if id, ok := t.geo[c]; ok {
		return id
	}
	id := "c" + strconv.Itoa(len(t.geo)+1)
	t.geo[c] = id
	return id
}

func (t *Tape) Seen(id string) bool { a := t.last[id]; return a != nil && a.End == *t.f }
func (t *Tape) Boundary() bool {
	t.End = *t.f
	if !t.available() {
		return false
	}
	t.observeSites()
	return t.available()
}

// Bound memory on pathological object graphs. The UI hides the incomplete
// frame and everything after it. Combat and the ordinary report continue.
func (t *Tape) available() bool {
	if t.Cut != nil || *t.f < 0 {
		return false
	}
	if t.steps >= 250000 || len(t.Attacks) >= 50000 || t.checks >= 300000 {
		f := *t.f
		t.Cut = &f
		return false
	}
	return true
}

func (t *Tape) Add(id, kind, name string, owner int, p Pose) {
	if !t.available() {
		return
	}
	if !finite(p.X, p.Y, p.DX, p.DY, p.Radius) || p.Area != nil && !p.Area.valid() {
		t.Invalid++
		return
	}
	f := *t.f
	a := t.last[id]
	if a == nil || a.End+1 < f {
		a = &Track{ID: id, Kind: kind, Name: name, Owner: owner, Start: f}
		t.last[id] = a
		t.Tracks = append(t.Tracks, a)
	}
	a.End = f
	if n := len(a.Steps); n > 0 && a.Steps[n-1].same(p) {
		return
	}
	p.Frame = f
	p.Members = slices.Clone(p.Members)
	if p.Area != nil {
		shape := *p.Area
		p.Area = &shape
	}
	a.Steps = append(a.Steps, p)
	t.steps++
}

// Map order in a blueprint world must never decide drawing order.
func (t *Tape) Finish() {
	slices.SortFunc(t.Tracks, func(a, b *Track) int {
		if a.Start != b.Start {
			return a.Start - b.Start
		}
		if a.ID < b.ID {
			return -1
		}
		if a.ID > b.ID {
			return 1
		}
		return 0
	})
	t.last = nil
	t.geo = nil
	t.sites = nil
}

func (t *Tape) AddEnemy(v info.Target, p Pose) {
	id := TargetID(v.Key())
	if b, ok := v.(interface{ EnemyIntent() (*Intent, *Shape) }); ok {
		p.Intent, p.Area = b.EnemyIntent()
	}
	t.Add(id, "enemy", "", -1, p)
	if a := t.last[id]; a != nil && a.Slot == 0 {
		if x, ok := v.(interface {
			SceneIdentity() (int, int, string, float64)
		}); ok {
			a.Slot, a.Generation, a.Name, a.Height = x.SceneIdentity()
			if a.Slot > 0 {
				a.Instance = int(v.Key())
			}
		}
	}
}

func Body(v info.Target) Pose {
	pos, dir := v.Pos(), v.Direction()
	p := Pose{X: pos.X, Y: pos.Y, DX: dir.X, DY: dir.Y}
	if c, ok := v.Shape().(*info.Circle); ok {
		p.Radius = c.Radius()
	}
	return p
}
