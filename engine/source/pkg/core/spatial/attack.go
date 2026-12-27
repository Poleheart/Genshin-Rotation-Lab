// RotationLab extension. AGPL-3.0-or-later.
package spatial

import "github.com/genshinsim/gcsim/pkg/core/info"

// Check holds the target position at the actual test. A hit can move or
// kill a target before the frame-end track is captured. Damage is a one-based
// ordinal in the sample damage log, independent of deferred callbacks.
type Check struct {
	Key     info.TargetKey `json:"key"`
	Kind    string         `json:"kind"`
	State   string         `json:"state"`
	X       float64        `json:"x"`
	Y       float64        `json:"y"`
	Radius  float64        `json:"r,omitempty"`
	Damage  int            `json:"hit,omitempty"`
	Contact *Contact       `json:"contact,omitempty"`
}

// Contact is the earliest overlapping sample inside a single frame.
// X/Y locate the target center then. The check itself keeps its frame-end pose.
type Contact struct {
	Part  float64 `json:"part"`
	Angle float64 `json:"angle"`
	X     float64 `json:"x"`
	Y     float64 `json:"y"`
}

type Attack struct {
	Frame     int            `json:"f"`
	Source    int            `json:"source"`
	Actor     int            `json:"actor"`
	Origin    info.TargetKey `json:"origin,omitempty"`
	Hostile   bool           `json:"hostile,omitempty"`
	Name      string         `json:"name"`
	Element   string         `json:"element"`
	Volume    Shape          `json:"shape"`
	Checks    []*Check       `json:"checks"`
	Aura      bool           `json:"aura,omitempty"`
	Locked    bool           `json:"locked,omitempty"`
	Selection *Selection     `json:"selection,omitempty"`
}

// A graph can lock a set at launch, limit it, then submit only those
// instances. Record the real selection, including the targets omitted from
// combat.ApplyAttack. Observers must not re-run filters or consume RNG.
type Sweep struct {
	Number int       `json:"number"`
	Kind   string    `json:"kind"`
	Start  int       `json:"start"`
	X      float64   `json:"x"`
	Y      float64   `json:"y"`
	From   float64   `json:"from"`
	To     float64   `json:"to"`
	Via    []float64 `json:"via,omitempty"`
	Swept  bool      `json:"swept"`
	PrevX  float64   `json:"prevX"`
	PrevY  float64   `json:"prevY"`
}

// ViewLock separates the sampled sight cone from the fallback attack volume.
// Points are in world coordinates at first sight, not at damage time.
type ViewLock struct {
	Start  int        `json:"start"`
	End    int        `json:"end"`
	Radius float64    `json:"radius"`
	Angle  float64    `json:"angle"`
	Swept  bool       `json:"swept"`
	Seen   []Sighting `json:"seen"`
}
type Sighting struct {
	Frame   int            `json:"f"`
	Key     info.TargetKey `json:"key"`
	Part    float64        `json:"part"`
	X       float64        `json:"x"`
	Y       float64        `json:"y"`
	OriginX float64        `json:"originX"`
	OriginY float64        `json:"originY"`
	Bearing float64        `json:"bearing"`
}
type Selection struct {
	View   *ViewLock `json:"view,omitempty"`
	Sweep  *Sweep    `json:"sweep,omitempty"`
	Frame  int       `json:"f"`
	Only   bool      `json:"only,omitempty"`
	Checks []*Check  `json:"checks"`
}

func (t *Tape) Select(only bool) *Selection {
	if t == nil || !t.available() {
		return nil
	}
	return &Selection{Frame: *t.f, Only: only}
}

func (t *Tape) check(v info.Target, state string) *Check {
	if !t.available() {
		return nil
	}
	p := Body(v)
	if !finite(p.X, p.Y, p.Radius) {
		t.Invalid++
		return nil
	}
	kind := "enemy"
	switch v.Type() {
	case info.TargettablePlayer:
		kind = "player"
	case info.TargettableGadget:
		kind = "gadget"
	}
	t.checks++
	return &Check{Key: v.Key(), Kind: kind, State: state, X: p.X, Y: p.Y, Radius: p.Radius}
}
func (s *Selection) RecordContact(t *Tape, v info.Target, reason string, x, y, angle, part float64) {
	if s == nil {
		return
	}
	if c := t.check(v, reason); c != nil {
		c.Contact = &Contact{X: x, Y: y, Angle: angle, Part: part}
		s.Checks = append(s.Checks, c)
	}
}
func (s *Selection) Record(t *Tape, v info.Target, reason string) {
	if s == nil {
		return
	}
	if c := t.check(v, reason); c != nil {
		s.Checks = append(s.Checks, c)
	}
}
func (s *Selection) Chosen(targets []info.Target) {
	if s == nil {
		return
	}
	for _, q := range s.Checks {
		if q.State != "candidate" {
			continue
		}
		q.State = "limit"
		for _, v := range targets {
			if q.Key == v.Key() {
				q.State = "picked"
				break
			}
		}
	}
}
func (t *Tape) Begin(a *info.AttackEvent, selection *Selection, aura bool) *Attack {
	if t == nil || !t.available() {
		return nil
	}
	s := Geometry(a.Pattern.Shape)
	if selection != nil && selection.Only || selection == nil && a.Pattern.SelectionOnly {
		s = Shape{Kind: "set"}
	}
	if !s.valid() {
		t.Invalid++
		s = Shape{Kind: "none"}
	}
	x := &Attack{Frame: *t.f, Source: a.SourceFrame, Actor: a.Info.ActorIndex, Name: a.Info.Abil, Element: a.Info.Element.String(),
		Origin: a.Info.DamageSrc, Hostile: a.Info.FromEnemy, Volume: s, Aura: aura, Selection: selection, Locked: a.Pattern.SelectionOnly}
	t.Attacks = append(t.Attacks, x)
	return x
}
func (a *Attack) Record(t *Tape, v info.Target, state string) *Check {
	if a == nil {
		return nil
	}
	c := t.check(v, state)
	if c != nil {
		a.Checks = append(a.Checks, c)
	}
	return c
}

// Enter / Leave form a stack because a contact can synchronously cause
// another attack. Log order can differ from attack order in that case.
func (t *Tape) Enter(c *Check) *Check {
	previous := t.open
	t.open = c
	return previous
}
func (t *Tape) Leave(previous *Check) { t.open = previous }
func (t *Tape) Damage() {
	t.damages++
	if t.open != nil && t.open.Damage == 0 {
		t.open.Damage = t.damages
	}
}
