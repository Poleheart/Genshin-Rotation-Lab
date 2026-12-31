// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"strings"
)

// An edge may only point at an earlier *cast* on the same incarnation.
// Definition order is not execution order. Resolve all ids before checking
// the chain so that reorder, duplicate labels and late definitions are safe.
func validateFollows(p *BehaviorProfile) error {
	byID := make(map[string]*BehaviorMove, len(p.Moves))
	for j := range p.Moves {
		m := &p.Moves[j]
		byID[m.Node] = m
	}
	for j := range p.Moves {
		m := &p.Moves[j]
		if m.After == "" {
			if m.FollowOn != "" || m.FollowWindow != 0 {
				return fmt.Errorf("敌人招式 %s 的衔接条件缺少前置招式", m.Node)
			}
			continue
		}
		if byID[m.After] == nil {
			return fmt.Errorf("敌人招式 %s 的前置招式 %s 不属于同一行动主体或不存在", m.Node, m.After)
		}
		if followLabel(m.FollowOn) == "" || m.FollowWindow < 0 || m.FollowWindow > 10800 {
			return fmt.Errorf("敌人招式 %s 的衔接结果或有效帧无效", m.Node)
		}
		for k, t := 0, m; t != nil && t.After != ""; k, t = k+1, byID[t.After] {
			if k >= len(p.Moves) {
				return fmt.Errorf("敌人招式 %s 的前置关系形成了环，至少需要一个独立起手", m.Node)
			}
		}
	}
	return nil
}

func followLabel(k string) string {
	switch k {
	case "", "any":
		return "正常收招"
	case "hit":
		return "命中"
	case "evade":
		return "被规避"
	case "miss":
		return "全部落空"
	case "cancel":
		return "被打断"
	case "lost":
		return "造成生命损失"
	case "absorbed":
		return "被护盾吸收"
	}
	return ""
}

// Only the direct parts of a single cast contribute to this record. Delayed
// field pulses, charged ticks and reactive counterattacks keep their own paths.
type castOutcome struct {
	move                                     *BehaviorMove
	end                                      int
	hit, evade, miss, lost, absorbed, cancel bool
}

func (b *behaviorState) remember(f int, x *behaviorCast, event string, r *info.HostileReceipt) {
	switch event {
	case "moveHit":
		x.result.hit = true
		if r != nil {
			x.result.lost = x.result.lost || r.Lost > 0
			x.result.absorbed = x.result.absorbed || r.Absorbed > 0
		}
	case "moveEvade":
		x.result.evade = true
	case "moveMiss":
		x.result.miss = true
	case "moveCancel", "moveEnd":
		x.result.move = x.m
		x.result.end = f
		x.result.cancel = event == "moveCancel"
		if b.memory != nil {
			b.memory.finish(x, f)
		}
		b.previous = x.result
	}
}

// Eligibility lasts until another move is cast or the explicit window expires.
// A hit on any part wins over a dodge elsewhere in that same cast. An
// interruption always wins, even when a previous part already connected.
func (o *castOutcome) permits(m *BehaviorMove, f int) bool {
	if m.After == "" {
		return true
	}
	if o.move == nil || o.move.Node != m.After || f < o.end || m.FollowWindow > 0 && f-o.end >= m.FollowWindow {
		return false
	}
	if o.cancel {
		return m.FollowOn == "cancel"
	}
	switch m.FollowOn {
	case "", "any":
		return true
	case "hit":
		return o.hit
	case "evade":
		return !o.hit && o.evade
	case "miss":
		return !o.hit && !o.evade && o.miss
	case "lost":
		return o.lost
	case "absorbed":
		return o.absorbed
	}
	return false
}

// Record a compact stable reason while waiting, instead of writing an event
// every frame. Per-frame cooldown values remain available in the gauges.
type rejected uint32

const (
	offSchedule rejected = 1 << iota
	wrongPredecessor
	expired
	onCooldown
	tooNear
	tooFar
	phaseRejected
	hpRejected
	predicateRejected
	needsHome
	awaitingVolley
	shortFocus
	resting
	streakFull
	repeatedChoice
	strategyRejected
	commanderGone
	awaitingCommand
	delayedCommand
	expiredCommand
	consumedCommand
)

func (v rejected) text() string {
	if v == 0 {
		return "无可用招式"
	}
	names := [...]string{"未到固定帧", "前招或结果不符", "已过衔接窗口", "冷却中", "距离过近", "距离过远", "形态或机制不符", "未到生命阈值", "选招条件不满足", "无法移动回出生点", "等待重拳出击鸭冲锋齐射", "目标保持不足", "收招后间隔中", "已达连续上限", "禁止连续选中", "策略条件不满足",
		"指挥者不可用", "等待指挥招式", "等待响应帧", "响应窗口已过", "本次已响应"}
	var s []string
	for i, label := range names {
		if v&(1<<i) != 0 {
			s = append(s, label)
		}
	}
	return strings.Join(s, " · ")
}

func (b *behaviorState) decision(m *BehaviorMove, auto bool, d float64) string {
	if !auto {
		return fmt.Sprintf("固定轴 · 登场后 %d 帧", b.last-b.born)
	}
	subject := "前台"
	if b.focus.name != "" {
		subject = b.focus.name
	}
	why := fmt.Sprintf("起手距%s %.2f 米 · 优先级 %d", subject, d, m.Priority)
	if m.fallback() {
		why += " · 常规招式均不可用，启用兜底"
	} else if s := b.strategy; s != nil && s.draw > 0 {
		why += fmt.Sprintf(" · 同级权重 %d，抽中 %d/%d", m.weight(), s.draw, s.total)
	}
	if m.After != "" && b.previous.move != nil {
		why = fmt.Sprintf("接「%s」%s · %s", b.previous.move.Name, followLabel(m.FollowOn), why)
	}
	if q := m.Command; q != nil {
		why = fmt.Sprintf("响应 %d 号在 F%d 的指挥 · %s", q.Leader, b.commands.used[q.Move]-1, why)
	}
	return why
}
