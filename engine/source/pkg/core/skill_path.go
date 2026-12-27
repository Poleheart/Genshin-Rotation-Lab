package core

import (
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// SkillTravel describes a horizontal segment. Delta is sampled once at launch,
// in world metres after speed scaling. A zero duration preserves instantaneous
// moves. Delayed paths are owned by the action, never by the next character.
type SkillTravel struct {
	Delta                   info.Point
	Delay, Frames           int
	Radius, Angle           float64
	Stop, TraceOnly, Report bool
}

// Offset rotates an optional aim relative to the original travel direction.
func (s SkillTravel) Offset() info.Point {
	if s.Angle == 0 {
		return s.Delta
	}
	return s.Delta.Rotate(info.DegreesToDirection(s.Angle))
}

// SkillPath holds the actual bodies crossed, not their mutable slot numbers.
// The order is first contact frame, fraction within the frame, then target ID.
type SkillPath struct {
	Contacts []info.Target
}

type pathTouch struct {
	body     info.Target
	fraction float64
}

// entry computes the first intersection of the whole segment with a hurtbox.
// A thin target between successive positions must not be skipped.
func segmentEntry(from, delta, center info.Point, radius float64) (float64, bool) {
	relative := center.Sub(from)
	if relative.MagnitudeSquared() <= (radius+1e-12)*(radius+1e-12) {
		return 0, true
	}
	length := delta.Magnitude()
	if length == 0 {
		return 0, false
	}
	dir := delta.Scale(1 / length)
	along := relative.Dot(dir)
	side := relative.Dot(dir.Perp())
	if along < 0 || math.Abs(side) > radius+1e-12 {
		return 0, false
	}
	distance := along - math.Sqrt(max(0, radius*radius-side*side))
	if distance > length+1e-12 {
		return 0, false
	}
	return max(0, min(1, distance/length)), true
}

func (p *SkillPath) sweep(enemies []info.Target, from, to info.Point, radius float64, stop bool) (info.Point, bool) {
	delta := to.Sub(from)
	var hits []pathTouch
	for _, t := range enemies {
		if t == nil || !t.IsAlive() || slices.Contains(p.Contacts, t) {
			continue
		}
		body, ok := t.Shape().(*info.Circle)
		if !ok {
			continue
		}
		if f, touches := segmentEntry(from, delta, t.Pos(), body.Radius()+radius); touches {
			// At the starting boundary only approaching motion is blocked.
			// A lateral or outward aim must let the caster leave contact.
			// A non-stopping sweep still tags a body at the starting point.
			if stop && f == 0 && delta.MagnitudeSquared() > 0 && delta.Dot(t.Pos().Sub(from)) <= 1e-12*delta.Magnitude() {
				continue
			}
			hits = append(hits, pathTouch{t, f})
		}
	}
	slices.SortFunc(hits, func(a, b pathTouch) int {
		if a.fraction < b.fraction {
			return -1
		}
		if a.fraction > b.fraction {
			return 1
		}
		return int(a.body.Key() - b.body.Key())
	})
	for _, hit := range hits {
		if stop && hit.fraction > hits[0].fraction+1e-12 {
			break
		}
		p.Contacts = append(p.Contacts, hit.body)
	}
	if stop && len(hits) > 0 {
		return from.Add(delta.Scale(hits[0].fraction)), true
	}
	return to, false
}

// TravelBySkill binds the segment to the unpaused frames of the current action.
// A trace without positional movement still supports path-dependent attacks.
// Interruption, swapping, or an external relocation ends an unfinished path.
func (c *Core) TravelBySkill(actor int, s SkillTravel) *SkillPath {
	path := &SkillPath{}
	if c.Player.Active() != actor || c.Combat.Player() == nil {
		return path
	}
	write := !c.Flags.DisableSkillMovement && !s.TraceOnly
	start := c.Combat.Player().Pos()
	last := start
	delta := s.Offset()
	ticks := 0
	done := false
	step := func() {
		if done {
			return
		}
		if c.Player.Active() != actor || write && c.Combat.Player().Pos() != last {
			done = true
			return
		}
		ticks++
		if ticks <= s.Delay {
			return
		}
		progress := float64(ticks-s.Delay) / float64(max(1, s.Frames))
		if write && ticks == s.Delay+1 && s.Angle != 0 {
			c.Player.AimSkill(c.Combat, delta)
		}
		next := start.Add(delta.Scale(progress))
		var stopped bool
		next, stopped = path.sweep(c.Combat.Enemies(), last, next, s.Radius, s.Stop)
		done = progress >= 1 || stopped
		last = next
		if write {
			c.MovePlayerBySkill(next, s.Report)
		}
	}
	if s.Frames == 0 && s.Delay == 0 {
		step()
	} else if !c.Player.BindSkillTravel(step) {
		return nil
	}
	return path
}
