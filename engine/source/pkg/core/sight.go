// RotationLab extension. View history belongs to the battle, not the UI.
// Save completed frames only. Frame zero is the setup frame and can be read.
package core

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
	"math"
	"slices"
)

const MaxLookback = 600

type View struct {
	Frame  int
	Origin info.Point
	Angle  float64
}
type subject struct {
	key    info.TargetKey
	target info.Target
	point  info.Point
}
type photograph struct {
	View
	valid  bool
	via    []float64
	bodies []subject
}
type viewTape [MaxLookback + 1]photograph

func (c *Core) WatchViews() {
	if c.views == nil {
		c.views = new(viewTape)
	}
}

func (c *Core) currentView() View {
	p := c.Combat.Player()
	a := heading(p.Direction())
	if s := c.Steering; s != nil {
		a = nearestAngle(s.angle, a)
		if s.aim.Kind != "" {
			a = s.angle
		}
	} else if last := c.previousView(1); last != nil {
		a = nearestAngle(last.Angle, a)
	}
	return View{Frame: c.F, Origin: p.Pos(), Angle: a}
}
func (c *Core) photograph(out *photograph) {
	out.View = c.currentView()
	out.valid = true
	out.via = out.via[:0]
	if s := c.Steering; s != nil {
		out.via = append(out.via, s.angles...)
	}
	clear(out.bodies)
	out.bodies = out.bodies[:0]
	for _, t := range c.Combat.Enemies() {
		if t != nil && t.IsAlive() {
			out.bodies = append(out.bodies, subject{t.Key(), t, t.Pos()})
		}
	}
}

// CommitView is called after all frame effects (including gesture bindings).
func (c *Core) CommitView() {
	if c.views != nil && c.F >= 0 {
		c.photograph(&c.views[c.F%len(c.views)])
	}
}
func (c *Core) previousView(ago int) *photograph {
	if c.views == nil || ago < 1 || ago > MaxLookback || ago > c.F {
		return nil
	}
	f := c.F - ago
	v := &c.views[f%len(c.views)]
	if v.valid && v.Frame == f {
		return v
	}
	return nil
}
func (c *Core) ViewAt(ago int) (View, bool) {
	if ago == 0 {
		return c.currentView(), true
	}
	if v := c.previousView(ago); v != nil {
		return v.View, true
	}
	return View{}, false
}

// Ages are relative to the actual query frame. A one-frame query never joins
// across the boundary before that frame. Radius tests use enemy centres.
type Scan struct {
	Frames, Ago, Limit int
	Angle, Radius      float64
	Sweep              bool
	Candidates         map[info.TargetKey]info.Target
}

func (s Scan) Valid() bool {
	return s.Frames >= 1 && s.Frames <= MaxLookback && s.Ago >= 0 && s.Ago+s.Frames-1 <= MaxLookback &&
		s.Limit >= 0 && s.Limit <= 64 && s.Angle > 0 && s.Angle <= 360 && s.Radius > 0 && s.Radius <= 120
}

func firstAngularEntry(start, end, bearing, half float64) (float64, bool) {
	d := math.Remainder(bearing-start, 360)
	if math.Abs(d) <= half+1e-9 {
		return 0, true
	}
	if start == end {
		return 0, false
	}
	if end < start {
		d = -d
	}
	if d < 0 {
		d += 360
	}
	span := math.Abs(end - start)
	return min(1, (d-half)/span), d-half <= span+1e-9
}
func (s Scan) firstInView(b subject, v, prev *photograph) (float64, float64, bool) {
	delta := b.point.Sub(v.Origin)
	if delta.MagnitudeSquared() > s.Radius*s.Radius+1e-9 {
		return 0, 0, false
	}
	if delta.MagnitudeSquared() < 1e-16 {
		return 1, v.Angle, true
	}
	theta := heading(delta)
	half := s.Angle / 2
	if s.Sweep && prev != nil && prev.Frame+1 == v.Frame {
		// New instances may only be observed in the new frame.
		exists := false
		for _, p := range prev.bodies {
			if p.key == b.key && p.target == b.target {
				exists = true
				break
			}
		}
		if exists {
			start := prev.Angle
			for i := 0; i <= len(v.via); i++ {
				end := v.Angle
				if i < len(v.via) {
					end = v.via[i]
				}
				if a, ok := firstAngularEntry(start, end, theta, half); ok {
					return (float64(i) + a) / float64(len(v.via)+1), start + (end-start)*a, true
				}
				start = end
			}
		}
	}
	return 1, v.Angle, math.Abs(math.Remainder(theta-v.Angle, 360)) <= half+1e-9
}
func (c *Core) InView(s Scan) []info.Target { return c.inView(s, nil) }
func (c *Core) inView(s Scan, proof *spatial.ViewLock) []info.Target {
	result := []info.Target{}
	if !s.Valid() {
		return result
	}
	type match struct {
		subject
		rank, bearing float64
		v             View
	}
	seen := map[info.TargetKey]info.Target{}
	var prev *photograph
	var live photograph
	var order, at []match
	for ago := s.Ago + s.Frames - 1; ago >= s.Ago; ago-- {
		v := c.previousView(ago)
		if ago == 0 {
			c.photograph(&live)
			v = &live
		}
		if v == nil {
			prev = nil
			continue
		}
		at = at[:0]
		for _, b := range v.bodies {
			if seen[b.key] == b.target || s.Candidates != nil && s.Candidates[b.key] != b.target {
				continue
			}
			if when, angle, hit := s.firstInView(b, v, prev); hit {
				at = append(at, match{b, when, angle, v.View})
			}
		}
		slices.SortStableFunc(at, func(a, b match) int {
			if a.rank < b.rank {
				return -1
			}
			if a.rank > b.rank {
				return 1
			}
			return int(a.key) - int(b.key)
		})
		for _, m := range at {
			seen[m.key] = m.target
			order = append(order, m)
			if s.Limit > 0 && len(order) >= s.Limit {
				break
			}
		}
		if s.Limit > 0 && len(order) >= s.Limit {
			break
		}
		prev = v
	}
	now := map[info.TargetKey]info.Target{}
	for _, t := range c.Combat.Enemies() {
		if t != nil && t.IsAlive() {
			now[t.Key()] = t
		}
	}
	for _, m := range order {
		if now[m.key] == m.target {
			result = append(result, m.target)
			if proof != nil {
				proof.Seen = append(proof.Seen, spatial.Sighting{Key: m.key, Frame: m.v.Frame, Part: m.rank, X: m.point.X, Y: m.point.Y, OriginX: m.v.Origin.X, OriginY: m.v.Origin.Y, Bearing: m.bearing})
			}
		}
	}
	return result
}

func (c *Core) MarkScan(frames int) (Scan, bool) {
	if frames <= 0 || c.Sight == nil || c.Sight.Mark == "" {
		return Scan{}, false
	}
	return Scan{Frames: frames, Ago: 33, Angle: c.Sight.MarkAngle, Radius: c.Sight.MarkRadius, Limit: 8, Sweep: c.Sight.Mark == "swept"}, true
}
func (c *Core) VolleyScan() (Scan, bool) {
	if c.Sight == nil || !c.Sight.Volley {
		return Scan{}, false
	}
	return Scan{Frames: 1, Angle: c.Sight.VolleyAngle, Radius: c.Sight.VolleyRadius}, true
}
func (c *Core) ViewTargets(s Scan) ([]info.Target, *spatial.Selection) {
	scene := c.Combat.Scene
	view := scene.Select(true)
	var proof *spatial.ViewLock
	if view != nil {
		proof = &spatial.ViewLock{Start: max(0, c.F-s.Ago-s.Frames+1), End: c.F - s.Ago, Angle: s.Angle, Radius: s.Radius, Swept: s.Sweep, Seen: []spatial.Sighting{}}
		view.View = proof
	}
	locked := c.inView(s, proof)
	if view != nil {
		for _, v := range c.Combat.Enemies() {
			if v == nil || !v.IsAlive() {
				continue
			}
			reason := "filtered"
			if slices.Contains(locked, v) {
				reason = "candidate"
			}
			view.Record(scene, v, reason)
		}
		view.Chosen(locked)
	}
	if h := c.Steering; h != nil {
		h.Mark(rotation.Marker{Kind: "view", Text: "取景结束 · 有效目标数", Value: float64(len(locked))})
	}
	return locked, view
}

// A burst ray checks only its original damage ticks. No extra contacts are
// created when its direction changes. The emitter follows the player's pose.
func (c *Core) AimStream(a *info.AttackEvent) {
	if c.Sight == nil || c.Sight.Stream == "" || a.Info.ICDGroup != attacks.ICDGroupSigewinneBurst {
		return
	}
	box, ok := a.Pattern.Shape.(*info.Rectangle)
	if !ok {
		return
	}
	v := c.currentView()
	if c.Sight.Stream == "fixed" {
		if cast, ok := c.ViewAt(c.F - c.Player.CurrentStateStart()); ok {
			v.Angle = cast.Angle
		}
	}
	_, w, h := box.Axes()
	a.Pattern.Shape = info.NewRectangle(v.Origin, w, h, info.DegreesToDirection(v.Angle))
}
