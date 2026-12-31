// RotationLab extension. Input timing is part of the simulation, not an
// animation generated from a previous trace. All casts use the ordinary queue.
package simulation

import (
	"fmt"
	"maps"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
)

type Receipt struct {
	ID     string `json:"id"`
	Who    int    `json:"who"`
	Key    string `json:"key"`
	At     int    `json:"at"`
	Frame  int    `json:"frame"`
	Status string `json:"status"`
	Reason string `json:"reason,omitempty"`
	Code   string `json:"code,omitempty"`
}

type inputQueue struct {
	actions    []rotation.Command
	used       map[string]bool
	current    rotation.Command
	pending    *action.Eval
	lastReason string
	receipts   []Receipt
}

func newInputQueue(p *rotation.Program) *inputQueue {
	q := &inputQueue{actions: slices.Clone(p.Actions), used: make(map[string]bool, len(p.Actions))}
	for _, cmd := range p.Actions {
		q.used[cmd.ID] = true
	}
	return q
}

// AppendInputs is atomic and can be called only by the frame-boundary driver.
func (s *Simulation) AppendInputs(commands []rotation.Command, gestures []rotation.Gesture, before string) error {
	if len(commands) == 0 && len(gestures) == 0 {
		return nil
	}
	q := s.inputs
	if q == nil {
		return fmt.Errorf("自定义脚本为只读回放")
	}
	if len(q.used)+len(commands) > rotation.MaxEvents {
		return fmt.Errorf("动作过多")
	}
	at := len(q.actions)
	if before != "" && len(commands) > 0 {
		at = slices.IndexFunc(q.actions, func(v rotation.Command) bool { return v.ID == before })
		if at < 0 {
			return fmt.Errorf("插入点已执行或正在排队，请从更早的帧开始重录")
		}
	}
	added := make(map[string]bool, len(commands))
	for _, cmd := range commands {
		if err := cmd.Check(len(s.C.Player.Chars()), s.C.F); err != nil {
			return err
		}
		if cmd.Key == "charge" && cmd.Params["spin"] == 1 && s.C.Steering.Sweeps() && s.C.Player.ByIndex(cmd.Who).EffectKey().String() == "neuvillette" {
			return fmt.Errorf("理想环扫与实验扫动互斥")
		}
		if q.used[cmd.ID] || added[cmd.ID] {
			return fmt.Errorf("动作 %q 已提交", cmd.ID)
		}
		added[cmd.ID] = true
	}
	for _, g := range gestures {
		if g.Bind != "" && !added[g.Bind] {
			return fmt.Errorf("新录入的轨道只能绑定同批动作")
		}
	}
	if err := s.C.Steering.Append(gestures); err != nil {
		return err
	}
	maps.Copy(q.used, added)
	q.actions = slices.Insert(q.actions, at, commands...)
	return nil
}

func (s *Simulation) TakeReceipts() []Receipt {
	if s.inputs == nil {
		return nil
	}
	rows := s.inputs.receipts
	s.inputs.receipts = nil
	return rows
}

func (s *Simulation) receipt(status, reason string) {
	q := s.inputs
	if q == nil {
		return
	}
	s.C.Steering.Counts.Receipt(status)
	c := q.current
	r := Receipt{ID: c.ID, Who: c.Who, Key: c.Key, At: c.At, Frame: s.C.F, Status: status, Reason: reason}
	if status == "rejected" && reason == player.ErrInvalidChargeAction.Error() {
		r.Code = "require-normal"
		r.Reason = "本次重击需要先进行普通攻击"
	}
	if s.FrameBoundary != nil {
		q.receipts = append(q.receipts, r)
	}
	if s.C.Flags.LogDebug {
		s.C.Log.NewEvent("lab.input", glog.LogDebugEvent, c.Who).Write("input", r)
	}
}

// InputCounts snapshots only the input side. The final frame is settled
// by nextFrame before stopCheck, so an action scheduled on it may still be
// in the queue while movement and persistent effects have already run.
func (s *Simulation) InputCounts() *rotation.Counts {
	if s.inputs == nil {
		return nil
	}
	c := s.C.Steering.Counts
	c.Finish(s.inputs.actions, s.C.F)
	return &c
}

func (s *Simulation) inputPhase() (stateFn, error) {
	q := s.inputs
	for {
		// An empty track is not the end of combat. Time keeps running.
		if len(q.actions) > 0 && q.actions[0].At <= s.C.F {
			break
		}
		if done, err := s.nextFrame(); done || err != nil {
			return nil, err
		}
	}
	c := q.actions[0]
	q.actions = q.actions[1:]
	if c.At == 0 {
		c.At = s.C.F
	}
	q.current = c
	q.lastReason = ""
	s.receipt("requested", "")
	if c.Buffer >= 0 && s.C.F > c.At+c.Buffer {
		s.receipt("expired", "前一动作尚未开放接招")
		return queuePhase, nil
	}
	q.pending = &action.Eval{Char: s.C.Player.Chars()[c.Who].Base.Key, Action: action.StringToAction(c.Key), Param: maps.Clone(c.Params)}
	if q.pending.Param == nil {
		q.pending.Param = map[string]int{}
	}
	s.receipt("queued", "")
	next := q.pending
	if next.Action == action.ActionWait {
		s.C.Steering.Bind(c.ID)
		s.receipt("executed", "")
		q.pending = nil
	}
	return s.queueAction(next)
}

func (s *Simulation) expiredInput() bool {
	q := s.inputs
	return q != nil && q.pending != nil && q.current.Buffer >= 0 && s.C.F > q.current.At+q.current.Buffer
}

func (s *Simulation) dropInput(status, reason string) (stateFn, error) {
	if reason == "" {
		reason = "等待动作结束或切换角色"
	}
	s.receipt(status, reason)
	s.labDecision(status, reason)
	// Includes an implicit swap, if the owner changed while waiting.
	s.queue = s.queue[:0]
	s.inputs.pending = nil
	return queuePhase, nil
}

func (s *Simulation) afterInput(v *action.Eval, err error) {
	q := s.inputs
	if q == nil {
		return
	}
	if v != q.pending {
		if err == nil {
			s.receipt("swap", "自动切换上场")
		}
		return
	}
	switch err {
	case nil:
		s.receipt("executed", "")
	case player.ErrActionRejected:
		s.receipt("rejected", "退场、禁止切换或动作条件不满足")
	case player.ErrActionNoOp:
		s.receipt("noop", "不需要重复执行")
	default:
		s.receipt("rejected", err.Error())
	}
	q.pending = nil
}

func (s *Simulation) blockedInput(why string) {
	q := s.inputs
	if q == nil || q.pending == nil || why == q.lastReason {
		return
	}
	q.lastReason = why
	s.receipt("waiting", why)
}

// Read only the animation and resource panels. Polling ReadyCheck emits failed
// action events and can change combat. Only the actual queue may do that.
func (s *Simulation) InputStatus(k action.Action, who int) string {
	p := s.C.Player
	if who < 0 || who >= len(p.Chars()) {
		return "队员已退场"
	}
	if p.Fallen(who) {
		return "队员已倒下，无法战斗"
	}
	if p.Swapping() {
		return "正在切换角色"
	}
	if p.ControlRemaining(p.Active()) > 0 && k != action.ActionSwap {
		return "角色受到控制"
	}
	if !p.CanQueueNextAction() {
		return "暂不可接招"
	}
	if who != p.Active() {
		k = action.ActionSwap
	}
	if p.IsAnimationLocked(k) {
		return "动作未结束"
	}
	if k == action.ActionSwap && p.Active() != who {
		if p.SwapCD > 0 {
			return "切换冷却中"
		}
		if p.EntryStatus(who).Count > 0 {
			return "禁止切换上场"
		}
	}
	return ""
}

func (s *Simulation) failureReason(k action.Action) string {
	p := s.C.Player
	c := p.ActiveChar()
	switch k {
	case action.ActionSkill:
		if p.LastReadyReason == action.InsufficientDew.String() {
			return "草露不足，无法长按战技"
		}
		if c.Cooldown(k) > 0 && c.Charges(k) < 1 {
			return "元素战技冷却中"
		}
	case action.ActionBurst:
		if c.Cooldown(k) > 0 {
			return "元素爆发冷却中"
		}
		if !s.C.Flags.IgnoreBurstEnergy && c.Energy < c.EnergyMax {
			return "元素能量不足"
		}
	case action.ActionSwap:
		return "切换冷却中或禁止上场"
	case action.ActionDash, action.ActionCharge:
		return "体力不足或动作尚未就绪"
	}
	return "尚未满足技能条件"
}
