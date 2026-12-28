// RotationLab extension. The clock, snapshot and attack callbacks belong to
// the original emitter. Geometric sampling never advances time or rolls RNG.
package core

import (
	"fmt"
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

type waterFlow struct {
	cast, owner int
	until       map[info.TargetKey]int
}
type castWindow struct {
	custom                              *windowBody
	kind                                string
	start, expires, owner, cast, serial int
	w, length, offset                   float64
	shot                                info.AttackEvent
	close                               func()
	seen                                map[info.TargetKey]bool
	prior                               map[info.TargetKey]info.Point
	blocked                             map[info.TargetKey]string
	from                                info.Point
	angle                               float64
}

func (w *castWindow) finish() {
	if w.close != nil {
		done := w.close
		w.close = nil
		done()
	}
}

// Identify native and node attacks by their typed tags and hitbox, not
// translated names. Do not redirect custom target locks or C6 side shots.
func (s *Steering) TrySweep(a *info.AttackEvent, done func()) bool {
	p := s.profile
	if p == nil || a.Order != nil || a.Pattern.Selected != nil || a.Pattern.TargetLimit > 0 || a.Info.FromEnemy || a.Info.SourceIsSim {
		return false
	}
	box, ok := a.Pattern.Shape.(*info.Rectangle)
	if !ok {
		return false
	}
	c := s.c
	idx := a.Info.ActorIndex
	if idx < 0 || idx >= len(c.Player.Chars()) {
		return false
	}
	_, width, length := box.Axes()
	span, kind := 1, ""
	switch a.Info.ICDTag {
	case attacks.ICDTagSandroneExtraAttackLaser:
		kind = "beam"
		span = max(1, p.Beam)
	case attacks.ICDTagSandroneExtraAttackSweepingFire:
		if c.F > a.SourceFrame {
			kind = "overdrive"
			span = max(1, p.Overdrive)
		} else {
			kind = "fire"
			span = max(1, p.Fire)
		}
	case attacks.ICDTagExtraAttack:
		if c.Player.ByIndex(idx).EffectKey().String() != "neuvillette" || width != 3.5 || length != 15 {
			return false
		}
		kind = "water"
		span = 26 // replaced on the actual next wave; no pulse is manufactured
		if a.Info.FinalPulse && p.WaterFinish && !p.PerWave {
			span = 1
		}
	default:
		return false
	}
	s.serial++
	w := &castWindow{kind: kind, owner: idx, serial: s.serial, start: c.F, expires: c.F + span, cast: c.Player.CurrentStateStart(), shot: *a, close: done, w: width, length: length, seen: map[info.TargetKey]bool{}, blocked: map[info.TargetKey]string{}, prior: map[info.TargetKey]info.Point{}, from: c.Combat.Player().Pos(), angle: s.angle}
	if kind == "water" {
		for _, old := range s.windows {
			if old.kind == "water" && old.owner == idx {
				old.expires = c.F
			}
		}
		if flow := &s.water; flow.until == nil || flow.cast != w.cast || flow.owner != idx {
			*flow = waterFlow{owner: idx, cast: w.cast, until: map[info.TargetKey]int{}}
		} else if p.Mode == "swept" {
			w.from = s.prevPosition
			w.angle = s.prevAngle
		}
	} else {
		if p.Width > 0 {
			w.w = p.Width
		}
		if p.Length > 0 {
			w.length = p.Length
		}
		if p.OriginalOffset {
			w.offset = -7.5
		}
	}
	c.Events.Emit(event.OnApplyAttack, &w.shot)
	label := map[string]string{"beam": "冷凝射线", "fire": "扫射", "overdrive": "功率过载", "water": "衡平推裁"}[kind]
	if kind == "water" && w.shot.Info.FinalPulse && p.WaterFinish && !p.PerWave {
		label += " · 自然收招"
	}
	s.Mark(rotation.Marker{Kind: "shot", Text: label, Value: float64(w.serial), X: w.from.X, Y: w.from.Y, Angle: s.angle})
	s.contacts(w, true)
	if span > 1 {
		s.windows = append(s.windows, w)
	} else {
		w.finish()
	}
	return true
}

func (s *Steering) AdvanceWindows() {
	if len(s.windows) == 0 {
		return
	}
	c := s.c
	// Remove a finished flight before calling its graph. Completion is allowed
	// to queue a new flight without mutating this iteration.
	batch := s.windows
	s.windows = nil
	for _, w := range batch {
		if c.F > w.start {
			stop := c.F >= w.expires
			if a := w.custom; a != nil {
				stop = stop || a.alive != nil && !a.alive()
			} else {
				stop = stop || c.Player.Active() != w.owner || c.Player.CurrentState() != action.ChargeAttackState || c.Player.CurrentStateStart() != w.cast ||
					w.kind == "water" && c.Player.RecoveryFrames(action.ActionSkill) == 0
			}
			if stop {
				w.finish()
				continue
			}
			if !w.skipSample(s) {
				s.contacts(w, false)
			}
		}
		if c.F+1 >= w.expires {
			w.finish()
		} else {
			s.windows = append(s.windows, w)
		}
	}
}

type firstContact struct {
	t     info.Target
	rank  float64
	slot  int
	angle float64
}

func (w *castWindow) volume(origin info.Point, angle float64) *info.Rectangle {
	dir := info.DegreesToDirection(angle)
	return info.NewRectangle(origin.Add(dir.Scale(w.offset)), w.w, w.length, dir)
}

// Rectangles originate at the near edge. Use the same circle-vs-rectangle
// predicate as the normal attack for each sample, including the boundary.
func (w *castWindow) first(t info.Target, origin info.Point, angle float64, turns []float64, swept bool) (float64, float64, bool) {
	prev := t.Pos()
	if p, ok := w.prior[t.Key()]; ok {
		prev = p
	}
	w.prior[t.Key()] = t.Pos()
	ap := w.shot.Pattern
	ap.Shape = w.volume(origin, angle)
	if !swept {
		ok, _ := t.AttackWillLand(ap)
		return 1, angle, ok
	}
	circle, yes := t.Shape().(*info.Circle)
	if !yes {
		ok, _ := t.AttackWillLand(ap)
		return 1, angle, ok
	}
	// A shallow copy still aliases a Circle's cached AABB. Keep an
	// independent disk when interpolating a moving target.
	disk := circle
	if prev != t.Pos() {
		disk = info.NewCircle(prev, circle.Radius(), info.Point{}, 0)
	}
	start := w.angle
	delta := origin.Sub(w.from)
	motion := t.Pos().Sub(prev)
	parts := float64(len(turns) + 1)
	for j := 0; j <= len(turns); j++ {
		end := angle
		if j < len(turns) {
			end = turns[j]
		}
		// Half a degree or five centimetres, whichever requires more samples.
		// Retain direction and winding across 0°, including a complete revolution.
		pieces := max(1, int(math.Ceil(math.Abs(end-start)*2)), int(math.Ceil(delta.Sub(motion).Distance(info.Point{})*20/parts)))
		pieces = min(2048, pieces)
		for i := 1; i <= pieces; i++ {
			x := float64(i) / float64(pieces)
			frac := (float64(j) + x) / parts
			dir := start + (end-start)*x
			shape := w.volume(w.from.Add(delta.Scale(frac)), dir)
			if disk != circle {
				disk.SetPos(prev.Add(motion.Scale(frac)))
			}
			if shape.IntersectCircle(*disk) {
				return frac, dir, true
			}
		}
		start = end
	}
	return 1, angle, false
}

func (s *Steering) contacts(w *castWindow, initial bool) {
	c, p := s.c, s.profile
	pos, angle := s.windowPose(w)
	ap := w.shot.Pattern
	ap.Shape = w.volume(pos, angle)
	ap.AtImpact = nil
	set := make(map[info.TargetKey]info.Target)
	var ordered []firstContact
	sel := c.Combat.Scene.Select(false)
	swept := p != nil && p.Mode == "swept" && (!initial || w.kind == "water" && w.angle != angle)
	via := s.angles
	if a := w.custom; a != nil {
		swept = a.Sweep && !initial
		if swept && a.turn != 0 && len(via) > 0 {
			via = slices.Clone(via)
			for i := range via {
				via[i] += a.turn
			}
		}
	}
	if !swept {
		via = nil
	}
	if sel != nil {
		sel.Sweep = &spatial.Sweep{Until: w.expires, Number: w.serial, Kind: w.kind, Start: w.start, X: pos.X, Y: pos.Y, From: w.angle, To: angle, Via: slices.Clone(via), Swept: swept, PrevX: w.from.X, PrevY: w.from.Y}
	}
	inspect := func(t info.Target, slot int) {
		if t == nil || !t.IsAlive() || ap.SkipTargets[t.Type()] {
			return
		}
		k := t.Key()
		if slices.Contains(ap.IgnoredKeys, k) {
			return
		}
		before, known := w.prior[k]
		frac, at, hit := w.first(t, pos, angle, via, swept && (known || w.kind == "water" && initial))
		if !hit {
			if slot > 0 {
				sel.Record(c.Combat.Scene, t, "outside")
			}
			delete(w.blocked, k)
			return
		}
		center := t.Pos()
		if known && frac < 1 {
			center = before.Add(center.Sub(before).Scale(frac))
		}
		record := func(reason string) { sel.RecordContact(c.Combat.Scene, t, reason, center.X, center.Y, at, frac) }
		reason, label := "", ""
		retry := 0
		if !info.CanReach(t, &w.shot.Info, w.blocked[k] != "height") {
			record("height")
			w.blocked[k] = "height"
			return
		}
		if a := w.custom; a != nil {
			if h := a.hits[k]; h.target == t {
				if a.Cap > 0 && h.count >= a.Cap {
					reason = "duplicate"
					label = "本次扫动已达该目标的次数上限"
				} else if h.until > c.F {
					reason = "interval"
					label = fmt.Sprintf("同目标受击间隔 · F%d 可再命中", h.until)
					retry = h.until
				}
			}
		} else if w.kind == "water" && !p.PerWave {
			if until := s.water.until[k]; until > c.F {
				// The optional terminal pulse samples the actual final box.
				// A sweep through a target earlier in this frame is not enough.
				ok := false
				if initial && p.WaterFinish && w.shot.Info.FinalPulse && until != c.F+p.FlowInterval() {
					ok, _ = t.AttackWillLand(ap)
				}
				if ok {
					frac, at, center = 1, angle, t.Pos()
				} else {
					reason = "interval"
					label = fmt.Sprintf("同目标受击间隔 · F%d 可再命中", until)
					retry = until
				}
			}
		} else if w.seen[k] {
			reason = "duplicate"
			label = "本束已命中"
		}
		if reason != "" {
			if slot > 0 {
				record(reason)
				sel.ExplainLast(k, label, retry)
				if w.blocked[k] != reason {
					s.Mark(rotation.Marker{Kind: reason, Text: label, Slot: slot, Instance: int(k), Angle: at, Value: float64(w.serial)})
				}
			}
			w.blocked[k] = reason
			return
		}
		if slot > 0 {
			record("picked")
		}
		ordered = append(ordered, firstContact{t: t, rank: frac, slot: slot, angle: at})
	}
	for i, t := range c.Combat.Enemies() {
		inspect(t, i+1)
	}
	if !ap.SkipTargets[info.TargettableGadget] {
		for _, g := range c.Combat.Gadgets() {
			if g != nil {
				inspect(g, 0)
			}
		}
	}
	slices.SortStableFunc(ordered, func(a, b firstContact) int {
		if a.rank < b.rank {
			return -1
		}
		if a.rank > b.rank {
			return 1
		}
		return int(a.t.Key()) - int(b.t.Key())
	})
	shot := w.shot
	shot.Order = []info.Target{}
	for _, contact := range ordered {
		t := contact.t
		k := t.Key()
		set[k] = t
		if a := w.custom; a != nil {
			rec := a.hits[k]
			if rec.target != t {
				rec = windowRecord{target: t}
			}
			rec.count++
			rec.until = c.F + a.Lock
			a.hits[k] = rec
		} else {
			w.seen[k] = true
		}
		if w.kind == "water" && !p.PerWave {
			s.water.until[k] = c.F + p.FlowInterval()
		}
		if contact.slot != 0 {
			shot.Order = append(shot.Order, t)
			s.Mark(rotation.Marker{Kind: "contact", Text: "扫过目标", Value: float64(w.serial), Slot: contact.slot, Instance: int(k), Angle: contact.angle, X: t.Pos().X, Y: t.Pos().Y})
		}
	}
	if len(set) > 0 {
		ap.Selected = set
		ap.SelectionOnly = true
		shot.Pattern = ap
		c.Combat.ApplyContacts(&shot, sel)
	} else if sel != nil {
		shot.Pattern = ap
		c.Combat.Scene.Begin(&shot, sel, false)
	}
	w.from = pos
	w.angle = angle
}
