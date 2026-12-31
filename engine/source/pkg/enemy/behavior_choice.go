// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// A decision is observed, never replayed to discover why it happened. In
// particular an outranked predicate may not have run at all.
type choiceSignature struct {
	skipped         uint32
	state           string
	actor, focusKey int
	since, leader   int
	status          string
	focus           string
	chosen          *BehaviorMove
	reasons         [24]rejected // validated by validateProfileSlots
}

type choiceProbe struct {
	last                   choiceSignature
	current                choiceSignature
	distance, homeDistance float64
	considered             bool
}

func (b *behaviorState) observeChoices(e *Enemy, dist, homeDist float64) {
	if !e.Core.EnemyDecisions.Recording() || b.party.settings.OmitDecisions {
		b.probe = nil
		return
	}
	if b.probe == nil {
		b.probe = &choiceProbe{}
	}
	p := b.probe
	p.current = choiceSignature{actor: e.Core.Player.Active(), focus: b.focus.name, focusKey: b.focus.key}
	if t := b.tracking; t != nil {
		p.current.since, p.current.leader, p.current.status = t.since, t.leader, t.status(e.Core.F)
	}
	p.distance, p.homeDistance = dist, homeDist
	p.considered = false
}

func (b *behaviorState) reject(j int, cause rejected) {
	b.blocked |= cause
	if b.probe != nil {
		b.probe.current.reasons[j] = cause
	}
}

func previousVerdict(o castOutcome) string {
	switch {
	case o.move == nil:
		return ""
	case o.cancel:
		return "被打断"
	case o.hit:
		return "命中"
	case o.evade:
		return "被规避"
	case o.miss:
		return "全部落空"
	default:
		return "正常收招"
	}
}

func (b *behaviorState) candidateReason(m *BehaviorMove, cause rejected, state string, selected *BehaviorMove) string {
	if m == selected {
		switch state {
		case "起手":
			return "已选中"
		case "转身":
			return "先转身再选招"
		case "回到场中":
			return "先归位再选招"
		default:
			return "用于决定走位"
		}
	}
	if cause == wrongPredecessor {
		if b.previous.move != nil && b.previous.move.Node == m.After {
			return "前招结果不符"
		}
		return "前招不符"
	}
	if cause != 0 {
		return cause.text()
	}
	// Includes earlier provisional winners and lower-ranked entries skipped
	// before the predicate step. Do not claim their predicates passed.
	if selected != nil {
		if b.strategy != nil && m.fallback() && !selected.fallback() {
			return "常规招式可用"
		}
		if m.Priority < selected.Priority {
			return "优先级较低"
		}
		if m.After == "" && selected.After != "" {
			return "同级接招优先"
		}
		if b.strategy != nil {
			return "同级权重未选中"
		}
	}
	return "同级按轮转顺序"
}

// Only transitions and committed casts get a row. A change in the remaining
// cooldown, heading or distance alone must not emit hundreds of wait rows.
func (b *behaviorState) recordChoice(e *Enemy, state string, selected *BehaviorMove) {
	p := b.probe
	if p == nil {
		return
	}
	p.current.state = state
	p.current.chosen = selected
	if state != "起手" && p.current == p.last {
		return
	}
	p.last = p.current
	profile, f := b.profile, e.Core.F
	round := func(d float64) float64 { return math.Round(d*10000) / 10000 }
	row := labtrace.EnemyDecision{Frame: f, Slot: b.slot + 1, Target: int(e.Key()), Born: b.born, Actor: p.current.actor, Enemy: profile.Name, State: state,
		Focus: b.focus.name, FocusKey: b.focus.key, Distance: round(p.distance), HomeDistance: round(p.homeDistance),
		HomeOffset: round(e.Pos().Distance(b.home)), Sight: profile.Sight, Leash: profile.Leash}
	if selected != nil {
		row.Node, row.Name = selected.Node, selected.Name
	}
	if t := b.tracking; t != nil {
		trace := &labtrace.EnemyTargeting{Status: p.current.status, Reason: t.reason, Since: t.since, Ready: t.ready, Leader: t.leader,
			Near: profile.Near, Far: profile.Far, MoveMargin: profile.MoveMargin, SightMargin: profile.SightMargin}
		switch state {
		case "起手":
			trace.Cast = &labtrace.EnemyAim{AimSlot: t.actor + 1, LockAt: f + selected.Lock, StrikeAt: f + selected.Windup}
		case "目标变化":
			trace.Cast = &labtrace.EnemyAim{AimSlot: b.current.aimSlot, LockAt: b.intent.Lock, StrikeAt: b.intent.Strike, Locked: b.current.locked}
		}
		row.Targeting = trace
	}
	switch state {
	case "起手":
		row.Why = "其余招式均未通过筛选"
		if len(profile.Moves) == 1 {
			row.Why = "满足起手条件"
		}
		if selected.After != "" {
			row.Why = "前招满足接招条件"
		}
	case "准备":
		row.Why = "等待登场准备结束"
		row.Ready = b.wait
	case "目标变化":
		row.Why = b.tracking.reason
	case "重新索敌", "保持距离":
		row.Why = b.intent.Reason
	case "警戒", "返回出生点":
		switch {
		case profile.Leash > 0 && e.Pos().Distance(b.home) > profile.Leash+walkTolerance:
			row.Why = "自身超出活动范围"
		case p.distance > profile.Sight+walkTolerance:
			row.Why = "目标超出警戒距离"
		default:
			row.Why = "目标超出追击范围"
		}
	case "转身":
		row.Why = "锁定前来不及对准"
	case "回到场中":
		row.Why = "招式需要回到出生点"
	case "观察":
		row.Why = "等待可用招式"
		if profile.Speed == 0 {
			row.Why = "原地行动，等待可用招式"
		}
	default:
		row.Why = "调整到常用距离"
		if selected != nil {
			row.Why = "进入招式的起手距离"
		}
	}
	if o := b.previous; o.move != nil {
		row.Previous, row.Result, row.Ended = o.move.Name, previousVerdict(o), o.end
	}
	if p.considered {
		if s := b.strategy; s != nil {
			row.Selection = &labtrace.EnemySelection{Ordinal: int(s.serial) + 1, Total: s.total, Draw: s.draw, Fallback: selected.fallback() && s.pool != 0}
			if state == "起手" {
				switch {
				case selected.fallback():
					row.Why = "常规招式均不可用，启用兜底"
				case s.draw > 0:
					row.Why = "同级按权重选择"
				case selected.After == "":
					row.Why = "常规招式通过筛选"
				}
			}
		}
		row.Moves = make([]labtrace.EnemyCandidate, 0, len(profile.Moves))
		for k := range profile.Moves {
			j := b.candidateIndex(k)
			m := &profile.Moves[j]
			a := labtrace.EnemyCandidate{Node: m.Node, Name: m.Name, Min: m.Min, Max: min(m.Max, profile.Sight), Home: m.Home, Priority: m.Priority, Stage: m.Stage, Gate: m.Gate, HPBelow: m.HPBelow,
				Why: b.candidateReason(m, p.current.reasons[j], state, selected), Skipped: p.current.skipped&(1<<j) != 0}
			if s := b.strategy; s != nil {
				a.Strategy = &labtrace.EnemyPolicy{Weight: m.weight(), Fallback: m.fallback(), InPool: s.pool&(1<<j) != 0, History: labtrace.EnemyHistory(b.history(m, f))}
				if m.Strategy != nil {
					a.Strategy.AvoidRepeat = m.Strategy.AvoidRepeat
					a.Strategy.Filtered = m.Strategy.Filter != nil
				}
			} else if state == "起手" && selected.After == "" && m != selected && p.current.reasons[j] == 0 {
				if m.Priority == selected.Priority {
					row.Why = "同级按轮转顺序"
				} else if row.Why != "同级按轮转顺序" {
					row.Why = "优先级领先"
				}
			}
			if b.cool[j] > f {
				a.Ready = b.cool[j]
			}
			if m.Command != nil {
				a.Command = b.commandTrace(e, m.Command)
			}
			if m.After != "" {
				for i := range profile.Moves {
					if x := &profile.Moves[i]; x.Node == m.After {
						a.After = x.Name
						break
					}
				}
				a.Outcome, a.Window = followLabel(m.FollowOn), m.FollowWindow
			}
			b.memory.test(m, f, &a)
			row.Moves = append(row.Moves, a)
		}
		if state == "起手" && selected.Command != nil && row.Why != "同级按权重选择" {
			row.Why = "响应指挥招式"
		}
	}
	e.Core.EnemyDecisions.Append(row)
}
