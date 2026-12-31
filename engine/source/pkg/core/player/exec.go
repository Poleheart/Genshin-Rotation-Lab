package player

import (
	"errors"
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"maps"
	"slices"
	"strconv"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
)

// ErrActionNotReady is returned if the requested action is not ready; this could be
// due to any of the following:
//   - Insufficient energy (burst only)
//   - Ability on cooldown
//   - Player currently in animation
var (
	// exec-specfic errors
	ErrActionNotReady        = errors.New("action is not ready yet; cannot be executed")
	ErrPlayerNotReady        = errors.New("player still in animation; cannot execute action")
	ErrInvalidAirborneAction = errors.New("player must use low_plunge or high_plunge while airborne")
	ErrActionNoOp            = errors.New("action is a noop")
	ErrActionRejected        = errors.New("action was rejected by its blueprint")
	// shared character-specific errors
	ErrInvalidChargeAction = errors.New("need to use attack right before charge")
)

// An unlocked party portrait can represent a special skill. Query without
// consuming it in both the preview and the commit phase. A forced transfer
// submitted through RequestSwap bypasses this manual input translation.
func (h *Handler) swapSkill(k keys.Char) (map[string]int, bool) {
	target, found := h.charPos[k]
	if !found || target == h.active || h.Swapping() || h.Fallen(h.active) || h.Fallen(target) || h.EntryStatus(target).Count > 0 {
		return nil, false
	}
	if actor, ok := h.ActiveChar().Character.(interface {
		SwapSkill(int) (map[string]int, bool)
	}); ok {
		return actor.SwapSkill(target)
	}
	return nil, false
}

// ReadyCheck returns nil action is ready, else returns error representing why action is not ready
func (h *Handler) ReadyCheck(t action.Action, k keys.Char, param map[string]int) error {
	h.LastReadyReason = ""
	if t != action.ActionSwap && h.Fallen(h.active) || t == action.ActionSwap && h.Fallen(h.charPos[k]) {
		return ErrActionRejected
	}
	if t == action.ActionSwap {
		if skill, ok := h.swapSkill(k); ok {
			return h.ReadyCheck(action.ActionSkill, h.ActiveChar().Base.Key, skill)
		}
		if wait, explicit := param["wait"]; explicit && wait == 0 {
			if why := h.explainSwap(h.charPos[k], false); why != SwapOK {
				return ErrActionRejected
			}
		}
		if h.active != h.charPos[k] && h.EntryStatus(h.charPos[k]).Count > 0 {
			h.LastReadyReason = "entry"
			return ErrActionNotReady
		}
	}
	if t != action.ActionSwap && h.ControlRemaining(h.active) > 0 {
		h.LastReadyReason = "control"
		return ErrPlayerNotReady
	}
	// check animation state
	if h.IsAnimationLocked(t) {
		h.LastReadyReason = "animation"
		return ErrPlayerNotReady
	}
	char := h.chars[h.active]
	// check for energy, cd, etc..
	// TODO: make sure there is a default check for charge attack/dash stams in char implementation
	// this should deal with Ayaka/Mona's drain vs straight up consumption
	if ok, reason := char.ActionReady(t, param); !ok {
		// An exclusive action is an attempt, never an implicit wait. A preview
		// cannot emit a rejection or acquire anything before a pending delay.
		if reason == action.GraphBlocked {
			return ErrActionRejected
		}
		h.LastReadyReason = "blocked"
		if reason > action.NoFailure && reason <= action.InsufficientDew {
			h.LastReadyReason = reason.String()
		}
		h.Events.Emit(event.OnActionFailed, h.active, t, param, reason)
		return ErrActionNotReady
	}

	stamCheck := func(t action.Action, param map[string]int) (float64, bool) {
		spec := h.AbilStaminaSpec(char.Index(), t, param)
		return spec.Requirement, h.Stam >= spec.Requirement
	}

	switch t {
	case action.ActionCharge: // require special calc for stam
		amt, ok := stamCheck(t, param)
		if !ok {
			h.Log.NewEvent("insufficient stam: charge attack", glog.LogWarnings, -1).
				Write("have", h.Stam).
				Write("cost", amt)
			h.LastReadyReason = action.InsufficientStamina.String()
			h.Events.Emit(event.OnActionFailed, h.active, t, param, action.InsufficientStamina)
			return ErrActionNotReady
		}
	case action.ActionDash: // require special calc for stam
		// dash handles it in the action itself
		amt, ok := stamCheck(t, param)
		if !ok {
			h.Log.NewEvent("insufficient stam: dash", glog.LogWarnings, -1).
				Write("have", h.Stam).
				Write("cost", amt)
			h.LastReadyReason = action.InsufficientStamina.String()
			h.Events.Emit(event.OnActionFailed, h.active, t, param, action.InsufficientStamina)
			return ErrActionNotReady
		}

		// dash is still on cooldown and is locked out, cannot dash again until CD expires
		if h.DashLockout && h.DashCDExpirationFrame > *h.F {
			h.Log.NewEvent("dash on cooldown", glog.LogWarnings, -1).
				Write("dash_cd_expiration", h.DashCDExpirationFrame-*h.F)
			h.LastReadyReason = action.DashCD.String()
			h.Events.Emit(event.OnActionFailed, h.active, t, param, action.DashCD)
			return ErrActionNotReady
		}
	case action.ActionSwap:
		if h.active == h.charPos[k] {
			// even though noop this action is still ready
			return nil
		}
		if h.SwapCD > 0 {
			h.LastReadyReason = action.SwapCD.String()
			h.Events.Emit(event.OnActionFailed, h.active, t, param, action.SwapCD)
			return ErrActionNotReady
		}
	}

	return nil
}

// Exec will forcefully execute an action t regardless if t is ready or not. The assumption is
// that whatever caller of Exec would have first checked ReadyCheck where ever relevant
// before calling Exec.
//
// The separation allows for forcefully execution of certain actions such as swap bypassing
// swapCD if any
func (h *Handler) Exec(t action.Action, k keys.Char, param map[string]int) error {
	if t != action.ActionSwap && h.Fallen(h.active) || t == action.ActionSwap && h.Fallen(h.charPos[k]) {
		return ErrActionRejected
	}
	if t == action.ActionSwap {
		if skill, ok := h.swapSkill(k); ok {
			return h.Exec(action.ActionSkill, h.ActiveChar().Base.Key, skill)
		}
	}
	char := h.chars[h.active]

	// special airborne handler; if airborne the next action MUST be attack otherwise error
	if h.airborne != Grounded && t != action.ActionLowPlunge && t != action.ActionHighPlunge {
		return ErrInvalidAirborneAction
	}

	// Keep the jump source distinct until a plunge is committed. The existing
	// native and blueprint move tables use Xianyun's high-jump trajectory for
	// all external assists, including updrafts. This grants no Xianyun status.
	if h.airborne == AirborneStellarSwirl && (t == action.ActionLowPlunge || t == action.ActionHighPlunge) {
		h.airborne = AirborneXianyun
	}

	var err error
	switch t {
	case action.ActionCharge: // require special calc for stam
		spec := h.AbilStaminaSpec(char.Index(), t, param)
		if spec.Timing == action.StaminaConsumeOnExec && spec.Consume > 0 {
			h.UseStam(spec.Consume, t)
		}
		err = h.useAbility(t, param, char.ChargeAttack) // TODO: make sure characters are consuming stam in charge attack function
	case action.ActionDash:
		err = h.useAbility(t, param, char.Dash) // TODO: make sure characters are consuming stam in dashes
	case action.ActionJump:
		err = h.useAbility(t, param, char.Jump)
	case action.ActionWalk:
		if param[info.ParamReturnOrigin] != 0 {
			err = h.execReturnWalk(param, char.Walk)
		} else {
			err = h.useAbility(t, param, char.Walk)
		}
	case action.ActionAim:
		err = h.useAbility(t, param, char.Aimed)
	case action.ActionSkill:
		err = h.useAbility(t, param, char.Skill)
	case action.ActionBurst:
		if gate, ok := char.Character.(interface{ LabCommitBurst() bool }); ok && !gate.LabCommitBurst() {
			return ErrActionRejected
		}
		permit := h.permission(h.active)
		if permit == nil {
			err = h.useAbility(t, param, char.Burst)
			break
		}
		maxHP := char.MaxHP()
		func() {
			char.WaiveBurstCost = true
			defer func() { char.WaiveBurstCost = false }()
			err = h.useAbility(t, param, char.Burst)
		}()
		if err == nil {
			if h.permits[permit.key] == permit {
				delete(h.permits, permit.key)
			}
			permit.commit(permit.key.actor, maxHP)
		}
	case action.ActionAttack:
		// A per-input hypothesis is committed only on an accepted attack,
		// before OnAttack and BeginNormal observe its real segment.
		if gap := param["restart_gap"]; gap != 0 {
			gate, ok := char.Character.(interface{ LabCanRestartNormal(int) bool })
			if !ok || !gate.LabCanRestartNormal(gap) {
				return ErrActionRejected
			}
			char.ResetNormalCounter()
			char.ObserveCombo(*h.F, "recording")
		}
		err = h.useAbility(t, param, char.Attack)
	case action.ActionHighPlunge:
		err = h.useAbility(t, param, char.HighPlungeAttack)
		h.airborne = Grounded
	case action.ActionLowPlunge:
		err = h.useAbility(t, param, char.LowPlungeAttack)
		h.airborne = Grounded
	case action.ActionSwap:
		err = h.beginSwap(k, param, nil)
	default:
		return fmt.Errorf("invalid action: %v", t)
	}
	if err != nil {
		return err
	}

	if t != action.ActionAttack {
		h.ResetAllNormalCounter()
		if char.LabNormals != nil {
			char.ObserveCombo(*h.F, t.String())
		}
	}

	// emit movement param
	if dist, ok := param[info.ParamMovement]; ok {
		h.Events.Emit(event.OnMovement, float64(dist))
	} else if dist, ok := param[info.ParamBaseMovement]; ok && dist > 0 {
		h.Events.Emit(event.OnMovement, float64(dist)*char.MovementScale())
	}

	h.Events.Emit(event.OnActionExec, h.active, t, param)
	h.FlushSwapRequests()

	return nil
}

var actionToEvent = map[action.Action]event.Event{
	action.ActionDash:       event.OnDash,
	action.ActionSkill:      event.OnSkill,
	action.ActionBurst:      event.OnBurst,
	action.ActionAttack:     event.OnAttack,
	action.ActionCharge:     event.OnChargeAttack,
	action.ActionLowPlunge:  event.OnPlunge,
	action.ActionHighPlunge: event.OnPlunge,
	action.ActionAim:        event.OnAimShoot,
}

func (h *Handler) useAbility(
	t action.Action,
	param map[string]int,
	f func(p map[string]int) (action.Info, error),
) error {
	if h.Trace != nil {
		defer h.Trace.Push(labtrace.Entry{Kind: "action", Actor: h.active, Key: t.String(), Cast: fmt.Sprintf("%d/%s@%d", h.active, t.String(), *h.F), Local: labtrace.I(0)})()
	}
	if h.motion.turn && (h.CastHeading == nil || !h.CastHeading()) {
		h.motion.faceForCast(t)
	}
	if h.Events.Observed(event.OnCastOrigin) {
		h.Events.Emit(event.OnCastOrigin, h.active, t)
	}
	state, ok := actionToEvent[t]
	input := param
	// A mode change still has an action, animation and a trace. It does
	// not release a new skill. Pass the sampled decision to the performer
	// without changing the rotation's map or the public action history.
	if t == action.ActionSkill {
		if toggle, yes := h.ActiveChar().Character.(interface{ LabSkillToggle(map[string]int) bool }); yes && toggle.LabSkillToggle(param) {
			ok = false
			input = make(map[string]int, len(param)+1)
			for k, value := range param {
				input[k] = value
			}
			input[":skillToggle"] = 1
		}
	}
	if ok {
		h.Events.Emit(state)
	}
	previous, binding := h.motion.pending, h.motion.binding
	h.motion.pending, h.motion.binding = nil, true
	// Only the performer's own dispatch may claim this normal. Observers
	// triggered by OnAttack above (e.g. coordinated attacks) have no claim.
	var swing *info.NormalAttempt
	actor := h.ActiveChar()
	if t == action.ActionAttack && actor.LabNormals != nil {
		swing = actor.BeginNormal(*h.F)
	}
	info, err := f(input)
	if swing != nil {
		actor.LabOrigin = nil
	}
	travel := h.motion.pending
	h.motion.pending, h.motion.binding = previous, binding
	if travel != nil {
		info.Travel = travel
	}
	if err != nil {
		return err
	}
	h.SetActionUsed(h.active, t, &info)
	if swing != nil {
		actor.CommitNormal(swing)
		h.LabSwing = swing
	}
	if info.FramePausedOnHitlag == nil {
		info.FramePausedOnHitlag = h.ActiveChar().FramePausedOnHitlag
	}

	h.LastAction.Type = t
	h.LastAction.Param = param
	h.LastAction.Char = h.active

	if h.Debug {
		var b strings.Builder
		b.WriteString("executed ")
		b.WriteString(t.String())
		for i, k := range slices.Sorted(maps.Keys(param)) {
			if i == 0 {
				b.WriteString("[")
			}
			b.WriteString(k)
			b.WriteString("=")
			b.WriteString(strconv.Itoa(param[k]))
			if i == len(param)-1 {
				b.WriteString("]")
			} else {
				b.WriteString(",")
			}
		}
		h.Log.NewEvent(b.String(), glog.LogActionEvent, h.active).
			Write("action", t.String()).
			Write("stam_post", h.Stam).
			Write("swap_cd_post", h.SwapCD)
	}

	return nil
}
