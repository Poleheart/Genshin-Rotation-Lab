package player

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// The party shares the on-field position. A chain of skill displacements
// remembers its first origin across swaps, independently for each simulation.
type skillMotion struct {
	world     *combat.Handler
	origin    info.Point
	hasOrigin bool
	turn      bool
	sequence  uint64
	pending   func()
	binding   bool
}

// A cast can start a segment before SetActionUsed installs its animation.
// Later cues (for example a rebound) replace it on that same animation.
func (h *Handler) BindSkillTravel(step func()) bool {
	if h.motion.binding {
		h.motion.pending = step
		return true
	}
	return h.BindTravel(step)
}

// AimSkill changes the heading for the rest of this cast only. A blocked
// dash can turn without moving, so it must still re-aim the next action.
func (h *Handler) AimSkill(world *combat.Handler, delta info.Point) {
	if delta.MagnitudeSquared() <= 1e-14 {
		return
	}
	p := world.Player()
	p.SetDirection(p.Pos().Add(delta))
	h.motion.world, h.motion.turn = world, true
}

// FaceSkillTarget reacquires a living target immediately after a warp.
func (h *Handler) FaceSkillTarget(world *combat.Handler) {
	h.motion.world = world
	h.motion.faceForCast(action.ActionSkill)
	h.motion.turn = true
}

func (h *Handler) RememberSkillMove(world *combat.Handler, from, to info.Point) {
	m := &h.motion
	m.world = world
	if !m.hasOrigin {
		m.origin = from
	}
	m.hasOrigin = to.Distance(m.origin) > 1e-7
	m.turn = true
	m.sequence++
}

// Only the next attack acquires a new direction. Existing projectiles,
// placed effects, the orbital phase and the selected primary are unchanged.
func (m *skillMotion) faceForCast(t action.Action) {
	switch t {
	case action.ActionAttack, action.ActionCharge, action.ActionSkill, action.ActionBurst, action.ActionAim, action.ActionLowPlunge, action.ActionHighPlunge:
	default:
		return
	}
	p := m.world.Player()
	var nearest info.Target
	var best float64
	for _, e := range m.world.Enemies() {
		if e == nil || !e.IsAlive() {
			continue
		}
		d := e.Pos().Sub(p.Pos()).MagnitudeSquared()
		if e.Key() == m.world.DefaultTarget {
			nearest = e
			break
		}
		if nearest == nil || d < best || d == best && e.Key() < nearest.Key() {
			nearest, best = e, d
		}
	}
	if nearest == nil {
		return
	}
	m.turn = false
	if nearest.Pos().Distance(p.Pos()) > 1e-7 {
		p.SetDirection(nearest.Pos())
	}
}

// CheckReturnWalk runs before an implicit swap and again at execution.
// An unnecessary return must not delay later actions or switch characters.
func (h *Handler) CheckReturnWalk(param map[string]int) (bool, error) {
	frames := param["f"]
	if param[info.ParamReturnOrigin] != 1 || frames < 1 || frames > 36000 || param["orbit"] != 0 {
		return false, fmt.Errorf("回位需指定 return_origin=1 和 1 至 36000 帧的 f，不能同时绕桩")
	}
	m := &h.motion
	if !m.hasOrigin || m.world.Player().Pos().Distance(m.origin) <= 1e-7 {
		m.hasOrigin = false
		if h.Debug {
			h.Log.NewEvent("return origin skipped", glog.LogActionEvent, h.active)
		}
		return false, nil
	}
	return true, nil
}

// A return is an ordinary, cancellable walk with an explicit frame budget.
// Take steps on the action clock so that hitlag and interrupts stop the path.
func (h *Handler) execReturnWalk(param map[string]int, walk func(map[string]int) (action.Info, error)) error {
	if ok, err := h.CheckReturnWalk(param); err != nil {
		return err
	} else if !ok {
		return ErrActionNoOp
	}
	m, frames := &h.motion, param["f"]
	return h.useAbility(action.ActionWalk, param, func(p map[string]int) (action.Info, error) {
		a, err := walk(p)
		if err != nil {
			return a, err
		}
		// Preserve character-specific walk lockouts and normal cancel checks.
		origin, seq := m.origin, m.sequence
		start := m.world.Player().Pos()
		oldFrames, advance := a.Frames, a.OnAdvance
		a.Frames = func(next action.Action) int { return max(frames, oldFrames(next)) }
		a.CanQueueAfter = max(a.CanQueueAfter, frames)
		a.AnimationLength = max(a.AnimationLength, frames)
		// A trailing return has no subsequent action to replace it on its
		// last frame. End it when the player lands, respecting longer locks.
		a.EndOnLastAdvance = a.AnimationLength == frames
		reportDistance := !info.HasMovementOverride(p)
		if h.Debug {
			h.Log.NewEvent("native action label", glog.LogCharacterEvent, h.active).
				Write("phase", fmt.Sprintf("回位 · %d 帧", frames)).Write("short", "回位").Write("input_frame", *h.F)
		}
		elapsed := 0
		a.OnAdvance = func() {
			if advance != nil {
				advance()
			}
			if !m.hasOrigin || m.sequence != seq || elapsed >= frames {
				return
			}
			elapsed++
			next := origin
			if elapsed < frames {
				next = start.Add(origin.Sub(start).Scale(float64(elapsed) / float64(frames)))
			}
			from := m.world.Player().Pos()
			m.hasOrigin = elapsed < frames
			m.turn = true
			if elapsed == 1 {
				m.world.Player().SetDirection(origin)
			}
			m.world.SetPlayerPos(next)
			if reportDistance && from != next {
				h.Events.Emit(event.OnMovement, from.Distance(next))
			}
		}
		return a, nil
	})
}
