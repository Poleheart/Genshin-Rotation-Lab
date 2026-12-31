// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// A response is an additional gate on the candidate, never a forced cast.
// Delay >= 1 means enemies ticking in either order see the same committed starts.
type BehaviorCommand struct {
	Leader int    `json:"leader"`
	Move   string `json:"move"`
	Delay  int    `json:"delay"`
	Window int    `json:"window"`
}

func validateCommands(profiles []BehaviorProfile) error {
	var enabled bool
	for i := range profiles {
		for j := range profiles[i].Moves {
			if profiles[i].Moves[j].Command != nil {
				enabled = true
				break
			}
		}
	}
	if !enabled {
		return nil
	}
	owners := map[string]int{}
	parent := map[string]string{}
	for i := range profiles {
		p := &profiles[i]
		for j := range p.Moves {
			m := &p.Moves[j]
			owners[m.Node] = p.Slot
			if q := m.Command; q != nil {
				if m.After != "" || m.fallback() {
					return fmt.Errorf("敌人招式 %s 的协同响应不能同时依赖本人的衔接或作为兜底", m.Node)
				}
				if p.Slot <= 0 || q.Leader <= 0 || q.Leader == p.Slot || !validPhaseName(q.Move) {
					return fmt.Errorf("敌人招式 %s 的协同响应需要不同的明确成员编号和指挥招式", m.Node)
				}
				if q.Delay < 1 || q.Delay > 10800 || q.Window < 1 || q.Window > 10800 || q.Delay+q.Window > 10800 {
					return fmt.Errorf("敌人招式 %s 的响应延迟和窗口须为正帧数，合计不超过 10,800 帧", m.Node)
				}
				parent[m.Node] = q.Move
			} else {
				parent[m.Node] = m.After
			}
		}
	}
	for i := range profiles {
		for j := range profiles[i].Moves {
			m := &profiles[i].Moves[j]
			if q := m.Command; q != nil {
				if owners[q.Move] != q.Leader {
					return fmt.Errorf("敌人招式 %s 的指挥招式不存在或不属于指定指挥成员", m.Node)
				}
				// Existing per-actor follow chains are already checked. A new
				// cycle must include a command edge, possibly through follows.
				for node, n := m.Node, 0; node != ""; node, n = parent[node], n+1 {
					if n >= len(parent) {
						return fmt.Errorf("敌人招式 %s 的协同与衔接依赖不能成环", m.Node)
					}
				}
			}
		}
	}
	return nil
}

// Keep the most recent mature order and all younger starts for each source.
// A rapid repeat therefore cannot starve a delayed responder. No history is
// allocated for actors without cross-member links.
type commandLog struct {
	delay  int
	starts []int
}

type commandBoard struct {
	stage, since int
	sent         map[string]*commandLog
	used         map[string]int // frame + 1; shared by alternatives on this actor
}

func (b *behaviorState) initCommands() {
	if b.party == nil || b.party.settings == nil || b.party.settings.Mode != "auto" || b.profile.Slot == 0 {
		return
	}
	for i := range b.party.settings.Profiles {
		p := &b.party.settings.Profiles[i]
		for j := range p.Moves {
			q := p.Moves[j].Command
			if q == nil || q.Leader != b.slot+1 && p.Slot != b.slot+1 {
				continue
			}
			if b.commands == nil {
				b.commands = &commandBoard{sent: map[string]*commandLog{}, used: map[string]int{}}
			}
			if q.Leader == b.slot+1 {
				log := b.commands.sent[q.Move]
				if log == nil {
					log = &commandLog{}
					b.commands.sent[q.Move] = log
				}
				log.delay = max(log.delay, q.Delay)
			}
		}
	}
}

func (c *commandBoard) reset(stage, since int) {
	c.stage, c.since = stage, since
	clear(c.used)
	for _, log := range c.sent {
		log.starts = log.starts[:0]
	}
}

func (b *behaviorState) alignCommands(e *Enemy) {
	if c := b.commands; c != nil && c.stage != e.behaviorStage() {
		c.reset(e.behaviorStage(), e.Core.F)
	}
}

func (b *behaviorState) publishCommand(m *BehaviorMove, f int) {
	log := b.commands.sent[m.Node]
	if log == nil {
		return
	}
	// Retain the latest eligible order even after a long pause. It
	// explains an expired or consumed window without reviving the move.
	if n := sort.SearchInts(log.starts, f-log.delay); n > 1 {
		log.starts = log.starts[n-1:]
	}
	log.starts = append(log.starts, f)
}

func (b *behaviorState) response(e *Enemy, q *BehaviorCommand) (int, rejected) {
	f, slot := e.Core.F, q.Leader-1
	if b.commands == nil || slot < 0 || slot >= e.Core.Combat.EnemyCount() {
		return -1, commanderGone
	}
	leader, ok := e.Core.Combat.Enemy(slot).(*Enemy)
	if !ok || leader.behavior == nil || leader.behavior.party != b.party || leader.behavior.commands == nil || leader.behavior.disabled(leader) != "" {
		return -1, commanderGone
	}
	book := leader.behavior.commands
	log := book.sent[q.Move]
	if log == nil || book.stage != leader.behaviorStage() {
		return -1, awaitingCommand
	}
	starts := log.starts
	since := max(b.born, b.commands.since)
	// A same-frame start must remain invisible even if the leader ticked first.
	n := sort.SearchInts(starts, f)
	if n == 0 || starts[n-1] < since {
		return -1, awaitingCommand
	}
	// One sibling may already have responded through a shorter delay.
	if b.commands.used[q.Move] > starts[n-1] {
		return starts[n-1], consumedCommand
	}
	i := sort.SearchInts(starts[:n], f-q.Delay+1) - 1
	if i >= 0 && starts[i] >= since {
		sent := starts[i]
		reason := rejected(0)
		if b.commands.used[q.Move] > sent {
			reason = consumedCommand
		} else if f >= sent+q.Delay+q.Window {
			reason = expiredCommand
		}
		if reason == 0 || i == n-1 {
			return sent, reason
		}
	}
	next := sort.SearchInts(starts[:n], max(since, f-q.Delay+1, b.commands.used[q.Move]))
	return starts[next], delayedCommand
}

func (b *behaviorState) commandTrace(e *Enemy, q *BehaviorCommand) *labtrace.EnemyCommand {
	sent, reason := b.response(e, q)
	state := "可响应"
	if reason != 0 {
		state = reason.text()
	}
	v := &labtrace.EnemyCommand{Leader: q.Leader, Delay: q.Delay, Window: q.Window, Sent: sent, State: state}
	for i := range b.party.settings.Profiles {
		p := &b.party.settings.Profiles[i]
		if p.Slot != q.Leader {
			continue
		}
		for j := range p.Moves {
			if m := &p.Moves[j]; m.Node == q.Move {
				v.Name = m.Name
				return v
			}
		}
	}
	return v
}
