// Package action describes the valid actions that any character may take
package action

import (
	"encoding/json"
	"errors"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/keys"
)

// TODO: add a sync.Pool here to save some memory allocs
type Info struct {
	Aim    *AimWindow            `json:"-"`
	Frames func(next Action) int `json:"-"`
	// Optional HUD prediction for channels whose Frames callback only knows
	// about the next tick. Never consulted by CanUse or the input queue.
	NormalChainFrame    func() int `json:"-"`
	AnimationLength     int
	CanQueueAfter       int
	Segmented           bool
	SupportOnce         bool // the attack can start coordinated attacks but its recovery cannot repeat them
	State               AnimationState
	FramePausedOnHitlag func() bool               `json:"-"`
	OnAdvance           func()                    `json:"-"` // one callback per active, unpaused frame
	Travel              func()                    `json:"-"` // current skill segment, discarded with this action
	EndOnLastAdvance    bool                      `json:"-"` // explicitly timed movement ends when its last step lands
	OnRemoved           func(next AnimationState) `json:"-"`
	OnPoiseBreak        func() bool               `json:"-"` // opt-in cleanup for an interrupted channel, before OnRemoved
	// following are exposed only so we can log it properly
	TimePassed           float64
	NormalizedTimePassed float64
	UseNormalizedTime    func(next Action) bool
	// hidden stuff
	queued []queuedAction
}

type StaminaConsumeTiming int

const (
	StaminaConsumeOnExec StaminaConsumeTiming = iota
	StaminaConsumeByAbility
)

type StaminaSpec struct {
	Requirement float64
	Consume     float64
	Timing      StaminaConsumeTiming
}

// Eval represents a sim action
type Eval struct {
	Char   keys.Char
	Action Action
	Param  map[string]int
}

// Evaluator provides method for getting next action
type Evaluator interface {
	NextAction() (*Eval, error) // NextAction should reuturn the next action, or nil if no actions left
	Continue()
	Exit() error
	Err() error
	Start()
}

type queuedAction struct {
	f     func()
	delay float64
}

func (a *Info) QueueAction(f func(), delay int) {
	a.queued = append(a.queued, queuedAction{f: f, delay: float64(delay)})
}

func (a *Info) CanQueueNext() bool {
	return a.TimePassed >= float64(a.CanQueueAfter)
}

func (a *Info) CanUse(next Action) bool {
	if a.UseNormalizedTime != nil && a.UseNormalizedTime(next) {
		return a.NormalizedTimePassed >= float64(a.Frames(next))
	}
	// can't use anything if we're frozen
	if a.FramePausedOnHitlag != nil && a.FramePausedOnHitlag() {
		return false
	}
	return a.TimePassed >= float64(a.Frames(next))
}

func (a *Info) AnimationState() AnimationState {
	return a.State
}

func (a *Info) Tick() bool {
	a.NormalizedTimePassed++ // this always increments
	// time only goes on if either not hitlag function, or not paused
	if a.FramePausedOnHitlag == nil || !a.FramePausedOnHitlag() {
		a.TimePassed++
		if a.Travel != nil && a.TimePassed <= float64(a.AnimationLength) {
			a.Travel()
		}
		if a.OnAdvance != nil && a.TimePassed <= float64(a.AnimationLength) {
			a.OnAdvance()
		}
	}

	// execute all action such that timePassed > delay, and then remove from
	// slice
	if a.queued != nil {
		n := 0
		for i := 0; i < len(a.queued); i++ {
			if a.queued[i].delay <= a.TimePassed {
				a.queued[i].f()
			} else {
				a.queued[n] = a.queued[i]
				n++
			}
		}
		a.queued = a.queued[:n]
	}

	// check if animation is over
	if a.TimePassed > float64(a.AnimationLength) || a.EndOnLastAdvance && a.TimePassed == float64(a.AnimationLength) {
		// handle remove
		if a.OnRemoved != nil {
			a.OnRemoved(Idle)
		}
		return true
	}

	return false
}

type Action int

const (
	InvalidAction Action = iota
	ActionSkill
	ActionBurst
	ActionAttack
	ActionCharge
	ActionHighPlunge
	ActionLowPlunge
	ActionAim
	ActionDash
	ActionJump
	// following action have to implementations
	ActionSwap
	ActionWalk
	ActionWait         // character should stand around and wait
	ActionDelay        // delay before executing next action
	ActionSpecialSkill // special elemental skill
	EndActionType
	// these are only used for frames purposes and that's why it's after end
	ActionSkillHoldFramesOnly
)

var astr = []string{
	"invalid",
	"skill",
	"burst",
	"attack",
	"charge",
	"high_plunge",
	"low_plunge",
	"aim",
	"dash",
	"jump",
	"swap",
	"walk",
	"wait",
	"delay",
	"special_skill",
}

// DisplayName is for player-facing diagnostics. String is the stable
// action token consumed by scripts, saved graphs and JSON.
func (a Action) DisplayName() string {
	names := [...]string{
		InvalidAction: "无效动作", ActionSkill: "元素战技", ActionBurst: "元素爆发", ActionAttack: "普通攻击",
		ActionCharge: "重击", ActionHighPlunge: "高空下落攻击", ActionLowPlunge: "低空下落攻击",
		ActionAim: "瞄准射击", ActionDash: "冲刺", ActionJump: "跳跃", ActionSwap: "切换角色", ActionWalk: "行走",
		ActionWait: "等待", ActionDelay: "延迟", ActionSpecialSkill: "特殊战技",
	}
	if a < 0 || int(a) >= len(names) {
		return names[InvalidAction]
	}
	return names[a]
}

func (a Action) String() string {
	return astr[a]
}

func (a Action) MarshalJSON() ([]byte, error) {
	return json.Marshal(astr[a])
}

func (a *Action) UnmarshalJSON(b []byte) error {
	var s string
	if err := json.Unmarshal(b, &s); err != nil {
		return err
	}
	s = strings.ToLower(s)
	for i, v := range astr {
		if v == s {
			*a = Action(i)
			return nil
		}
	}
	return errors.New("unrecognized action")
}

func StringToAction(s string) Action {
	for i, v := range astr {
		if v == s {
			return Action(i)
		}
	}
	return InvalidAction
}

type AnimationState int

const (
	Idle AnimationState = iota
	NormalAttackState
	ChargeAttackState
	PlungeAttackState
	SkillState
	BurstState
	AimState
	DashState
	JumpState
	WalkState
	SwapState
)

var statestr = []string{
	"idle",
	"normal",
	"charge",
	"plunge",
	"skill",
	"burst",
	"aim",
	"dash",
	"jump",
	"walk",
	"swap",
}

func (a AnimationState) String() string {
	return statestr[a]
}
