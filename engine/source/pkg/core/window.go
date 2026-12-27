// User-authored sweeps share contact, ordering and spatial recording with
// the native channels. They do not require interactive controls to run.
package core

import (
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
)

type WindowSpec struct {
	Duration int  `json:"duration"`
	Step     int  `json:"step"`
	Lock     int  `json:"lock"`
	Cap      int  `json:"cap"`
	Sweep    bool `json:"swept"`
	Cast     bool `json:"cast"`
}

func (m WindowSpec) Valid() bool {
	return m.Duration >= 1 && m.Duration <= 3600 && m.Step >= 1 && m.Step <= 3600 && m.Lock >= 1 && m.Lock <= 36000 && m.Cap >= 0 && m.Cap <= 3600
}

type windowBody struct {
	WindowSpec
	offset info.Point
	turn   float64
	alive  func() bool
	hits   map[info.TargetKey]windowRecord
}
type windowRecord struct {
	target       info.Target
	count, until int
}

func (c *Core) StartWindow(a *info.AttackEvent, spec WindowSpec, offset info.Point, turn float64, alive func() bool, done func()) {
	box, ok := a.Pattern.Shape.(*info.Rectangle)
	if !ok || !spec.Valid() || alive != nil && !alive() {
		done()
		return
	}
	s := c.Steering
	if s == nil {
		if c.freeWindows == nil {
			c.freeWindows = &Steering{c: c}
		}
		s = c.freeWindows
	}
	_, width, length := box.Axes()
	s.serial++
	body := &windowBody{WindowSpec: spec, offset: offset, turn: turn, alive: alive, hits: make(map[info.TargetKey]windowRecord)}
	w := &castWindow{custom: body, kind: "manual", owner: a.Info.ActorIndex, serial: s.serial, start: c.F, expires: c.F + spec.Duration,
		shot: *a, close: done, w: width, length: length, blocked: map[info.TargetKey]string{}, prior: map[info.TargetKey]info.Point{}}
	w.from, w.angle = s.windowPose(w)
	c.Events.Emit(event.OnApplyAttack, &w.shot)
	s.Mark(rotation.Marker{Kind: "shot", Text: "扫动设置", Value: float64(w.serial), X: w.from.X, Y: w.from.Y, Angle: w.angle})
	s.contacts(w, true)
	if spec.Duration > 1 {
		s.windows = append(s.windows, w)
	} else {
		w.finish()
	}
}

func (s *Steering) windowPose(w *castWindow) (info.Point, float64) {
	p := s.c.Combat.Player()
	angle := s.angle
	if s.aim.Kind == "" {
		if w.custom != nil && s.c.Steering == nil {
			angle = w.angle - w.custom.turn
		}
		angle = nearestAngle(angle, heading(p.Direction()))
	}
	if a := w.custom; a != nil {
		return info.CalcOffsetPoint(p.Pos(), a.offset, info.DegreesToDirection(angle)), angle + a.turn
	}
	return p.Pos(), angle
}

func (w *castWindow) skipSample(s *Steering) bool {
	if w.custom == nil || (s.c.F-w.start)%w.custom.Step == 0 {
		return false
	}
	// A gap is not a swept contact window. Keep the previous frame's pose so
	// the next evaluation never joins across unticked frames.
	w.from, w.angle = s.windowPose(w)
	clear(w.prior)
	for _, t := range s.c.Combat.Enemies() {
		if t != nil && t.IsAlive() {
			w.prior[t.Key()] = t.Pos()
		}
	}
	for _, t := range s.c.Combat.Gadgets() {
		if t != nil && t.IsAlive() {
			w.prior[t.Key()] = t.Pos()
		}
	}
	return true
}
