// package animation provides a simple way of tracking the current
// animation state at any given frame, as well as if the current frame
// is in animation lock or not
package animation

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/task"
)

type AnimationHandler struct { //nolint:revive // cannot just name this Handler because then there is a conflict with Handler in player package
	f      *int
	events *event.Handler
	log    glog.Logger
	tasks  task.Tasker

	char    int
	started int
	lastAct action.Action
	aniEvt  *action.Info
	// Only set for a successfully executed normal in a detailed interactive sample.
	LabSwing *info.NormalAttempt

	state       action.AnimationState
	stateExpiry int

	debug bool
	event glog.Event
}

func New(f *int, debug bool, log glog.Logger, events *event.Handler, tasks task.Tasker) *AnimationHandler {
	h := &AnimationHandler{
		f:      f,
		log:    log,
		events: events,
		tasks:  tasks,
		debug:  debug,
	}
	return h
}

// IsAnimationLocked returns true if the next action can be executed on the
// current frame; false otherwise
func (h *AnimationHandler) IsAnimationLocked(next action.Action) bool {
	if h.aniEvt == nil {
		return false
	}
	// actions are always executed after ticks and right before we advance to
	// the next frame i.e. at the end of a frame
	//
	// if an action should take 20 frames of animation then this action would be ready if
	// f >= s + 20
	//
	// i.e the action lasted 20 frames counting the current frame
	// fmt.Printf("animation check; current frame %v, animation duration %v\n", *h.f, h.info.Frames(next))
	return !h.aniEvt.CanUse(next)
}

// CanQueue returns true if we can start looking for the next action to queue
// on the current frame, false otherwise
func (h *AnimationHandler) CanQueueNextAction() bool {
	if h.aniEvt == nil {
		return true
	}
	return h.aniEvt.CanQueueNext()
}

func (h *AnimationHandler) SetActionUsed(char int, act action.Action, evt *action.Info) {
	// remove previous if still active
	if h.aniEvt != nil {
		if h.aniEvt.OnRemoved != nil {
			h.aniEvt.OnRemoved(evt.State)
		}
		if h.LabSwing != nil {
			reason := act.String()
			if act == action.ActionHighPlunge || act == action.ActionLowPlunge {
				reason = "plunge"
			}
			h.LabSwing.Finish(*h.f, reason)
			h.LabSwing = nil
		}
		h.logEnded()
	}
	// setup next
	h.char = char
	h.started = *h.f
	h.aniEvt = evt
	h.events.Emit(event.OnStateChange, h.state, evt.State, evt.Segmented)
	h.state = evt.State
	h.stateExpiry = *h.f + evt.AnimationLength
	h.lastAct = act
	if h.debug {
		h.event = h.log.NewEvent(fmt.Sprintf("%v started", act.String()), glog.LogHitlagEvent, char).
			Write("AnimationLength", evt.AnimationLength).
			Write("CanQueueAfter", evt.CanQueueAfter).
			Write("Segmented", evt.Segmented).
			Write("State", evt.State.String())
		for i := range action.EndActionType {
			h.event.Write(i.String(), evt.Frames(i))
		}
	}
}

func (h *AnimationHandler) SetActionLength(animationLength, canQueueAfter int) {
	if h.aniEvt == nil {
		return
	}
	if canQueueAfter > animationLength {
		canQueueAfter = animationLength
	}
	minLength := int(h.aniEvt.TimePassed)
	if animationLength < minLength {
		animationLength = minLength
	}
	if canQueueAfter < minLength {
		canQueueAfter = minLength
	}
	h.aniEvt.AnimationLength = animationLength
	h.aniEvt.CanQueueAfter = canQueueAfter
	h.stateExpiry = h.started + animationLength
}

// BindTravel replaces a segment started earlier in this same action.
func (h *AnimationHandler) BindTravel(step func()) bool {
	if h.aniEvt == nil {
		return false
	}
	h.aniEvt.Travel = step
	return true
}

func (h *AnimationHandler) CurrentState() action.AnimationState {
	if h.aniEvt == nil {
		return action.Idle
	}
	return h.state
}

// SupportOnce is sampled on action entry and expires with that animation.
// It must not shorten the swap lockout or change the attack's damage tag.
func (h *AnimationHandler) SupportOnce() bool {
	return h.aniEvt != nil && h.aniEvt.SupportOnce
}

// Aiming belongs to this action instance. Replacing or interrupting the
// action releases its angular constraint without a separate expiry task.
func (h *AnimationHandler) Aiming() (*action.AimWindow, int) {
	if h.aniEvt != nil && h.aniEvt.Aim != nil {
		age := *h.f - h.started
		if age >= 0 && age <= h.aniEvt.Aim.Release {
			return h.aniEvt.Aim, age
		}
	}
	return nil, 0
}

func (h *AnimationHandler) CurrentStateStart() int {
	return h.started
}

func (h *AnimationHandler) Tick() {
	if a := h.aniEvt; a != nil && a.Tick() && h.aniEvt == a {
		if h.LabSwing != nil {
			h.LabSwing.Finish(*h.f, "complete")
			h.LabSwing = nil
		}
		h.logEnded()
		h.events.Emit(event.OnStateChange, h.state, action.Idle, false)
		h.state = action.Idle
		h.started = *h.f
		h.aniEvt = nil
	}
}

// BreakCharge terminates just the current opt-in action. Keep the instance
// guard: a cleanup graph may itself hand off control to a new action.
func (h *AnimationHandler) BreakCharge(actor int) bool {
	a := h.aniEvt
	if a == nil || h.char != actor || h.state != action.ChargeAttackState || a.OnPoiseBreak == nil || a.CanUse(action.ActionSkill) {
		return false
	}
	cancel := a.OnPoiseBreak
	a.OnPoiseBreak = nil
	if !cancel() {
		return false
	}
	if h.aniEvt != a {
		return true
	}
	return h.removeCurrentAction(a)
}

// StopOnDefeat drops only animation-bound future callbacks. Projectiles,
// delayed attacks and independent fields use their own separate lifetime.
func (h *AnimationHandler) StopOnDefeat(actor int) bool {
	a := h.aniEvt
	if a == nil || h.char != actor || h.state == action.SwapState {
		return false
	}
	return h.removeCurrentAction(a)
}

func (h *AnimationHandler) removeCurrentAction(a *action.Info) bool {
	if f := a.OnRemoved; f != nil {
		a.OnRemoved = nil
		f(action.Idle)
	}
	if h.aniEvt != a {
		return true
	}
	if h.LabSwing != nil {
		h.LabSwing.Finish(*h.f, "fallen")
		h.LabSwing = nil
	}
	h.logEnded()
	old := h.state
	h.aniEvt = nil
	h.state = action.Idle
	h.started = *h.f
	h.stateExpiry = *h.f
	h.events.Emit(event.OnStateChange, old, action.Idle, false)
	return true
}

func (h *AnimationHandler) logEnded() {
	if !h.debug {
		return
	}
	h.event.SetEnded(*h.f)
	h.log.NewEvent(
		fmt.Sprintf("%v from %v ended, time passed: %v (actual: %v)", h.lastAct, h.started, h.aniEvt.TimePassed, h.aniEvt.NormalizedTimePassed),
		glog.LogHitlagEvent,
		h.char,
	)
}

// RecoveryFrames is a read-only estimate. Future hitlag and cancels can change
// the actual ready time. Never call this to decide whether a cast is allowed.
func (h *AnimationHandler) RecoveryFrames(next action.Action) int {
	a := h.aniEvt
	if a == nil {
		return 0
	}
	elapsed := a.TimePassed
	if a.UseNormalizedTime != nil && a.UseNormalizedTime(next) {
		elapsed = a.NormalizedTimePassed
	}
	return max(0, a.CanQueueAfter-int(a.TimePassed), a.Frames(next)-int(elapsed))
}

// NormalRecoveryFrames predicts the next normal for the HUD. An active
// channel can be extended tick by tick. Predict its uninterrupted finish and
// refresh when a real early release arrives. Tick removes the animation at
// the length boundary (EndOnLastAdvance) or on the following advance.
func (h *AnimationHandler) NormalRecoveryFrames() int {
	a := h.aniEvt
	if a == nil {
		return 0
	}
	untilIdle := a.AnimationLength - int(a.TimePassed)
	if !a.EndOnLastAdvance {
		untilIdle++
	}
	if a.NormalChainFrame != nil {
		delay := max(a.CanQueueAfter, a.NormalChainFrame()) - int(a.TimePassed)
		return max(0, min(untilIdle, delay))
	}
	return max(0, min(untilIdle, h.RecoveryFrames(action.ActionAttack)))
}

func (h *AnimationHandler) HasSkillTravel() bool {
	return h.aniEvt != nil && h.aniEvt.Travel != nil
}
