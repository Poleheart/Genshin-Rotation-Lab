// RotationLab extension. AGPL-3.0-or-later.
package combat

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Orbit is a movement setting. The contact volume belongs to the strike. The
// target lock is separate from elemental application and the duration is
// half-open, including the first sample and excluding start + Duration.
type Orbit struct {
	Radius   float64 `json:"radius"`
	Phase    float64 `json:"phase"`
	Period   int     `json:"period"`
	Duration int     `json:"duration"`
	Lock     int     `json:"lock"`
	Reverse  bool    `json:"reverse,omitempty"`
}

func (m Orbit) Valid() bool {
	return m.Duration >= 1 && m.Duration <= 3600 && m.Period >= 1 && m.Period <= 3600 &&
		m.Lock >= 1 && m.Lock <= 3600 && m.Radius >= 0 && m.Radius <= 120 && math.Abs(m.Phase) <= 360
}

type orbitContact struct {
	target info.Target
	until  int
}

// StartOrbit follows the live player, including swaps. Capture the direction
// once. Retargeting an unrelated attack must not reset the orbital phase.
// Empty frames do not launch attacks, emit combat events or consume RNG.
func (h *Handler) StartOrbit(owner int, name string, m Orbit, radius float64, emit func(info.AttackPattern), complete func()) {
	if !m.Valid() || !(radius > 0 && radius <= 120) || h.player == nil || emit == nil {
		if complete != nil {
			complete()
		}
		return
	}
	dir := h.player.Direction()
	if dir == (info.Point{}) {
		dir = info.DefaultDirection()
	}
	step := 360 / float64(m.Period)
	if m.Reverse {
		step = -step
	}
	record := h.Scene.Orbit(owner, name)
	locks := make(map[info.TargetKey]orbitContact)
	// Only the offset repeats. The live player and all target checks still
	// run at every tick. Fill lazily for an orbit cut short by the time limit.
	var offsets []info.Point
	if m.Duration > m.Period {
		offsets = make([]info.Point, m.Period)
	}
	var probe *info.Circle
	elapsed := 0
	var tick func()
	tick = func() {
		var offset info.Point
		if elapsed < m.Period {
			offset = info.DegreesToDirection(m.Phase + step*float64(elapsed)).Scale(m.Radius)
			if offsets != nil {
				offsets[elapsed] = offset
			}
		} else {
			offset = offsets[elapsed%m.Period]
		}
		pos := info.CalcOffsetPoint(h.player.Pos(), offset, dir)
		if probe == nil {
			probe = new(info.Circle)
		}
		probe.Reset(pos, radius, info.DefaultDirection(), 360)
		ap := info.AttackPattern{Shape: probe}
		ap.SkipTargets[info.TargettablePlayer] = true
		if record != nil {
			record(ap.Shape)
		}
		consider := func(t info.Target) {
			if t == nil || !t.IsAlive() {
				return
			}
			key := t.Key()
			if lock := locks[key]; lock.until > elapsed && lock.target == t {
				return
			}
			if ok, _ := t.AttackWillLand(ap); !ok {
				return
			}
			if ap.Selected == nil {
				ap.Selected = map[info.TargetKey]info.Target{}
			}
			ap.Selected[key] = t
			locks[key] = orbitContact{target: t, until: elapsed + m.Lock}
		}
		for _, enemy := range h.enemies {
			consider(enemy)
		}
		// A Dendro Core can be hit even when the orbit misses all enemies.
		for _, gadget := range h.gadgets {
			consider(gadget)
		}
		if len(ap.Selected) > 0 {
			// A deferred strike may keep the pattern. Only reuse misses.
			probe = nil
			emit(ap)
		}
		elapsed++
		if elapsed < m.Duration {
			h.Tasks.Add(tick, 1)
		} else if complete != nil {
			complete()
		}
	}
	tick()
}
