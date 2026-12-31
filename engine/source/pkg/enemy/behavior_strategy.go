// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math/rand/v2"
	"slices"
	"strings"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// A policy only participates in autonomous choices. Actors without any
// policy keep the original cursor order and lazy condition evaluation.
type BehaviorStrategy struct {
	Weight      int         `json:"weight"`
	AvoidRepeat bool        `json:"avoidRepeat,omitempty"`
	Fallback    bool        `json:"fallback,omitempty"`
	Filter      *PhaseValue `json:"filter,omitempty"`
}

func (p *BehaviorProfile) validateStrategy(budget *int) error {
	enabled, fallbacks := false, 0
	for i := range p.Moves {
		m := &p.Moves[i]
		s := m.Strategy
		if s == nil {
			continue
		}
		enabled = true
		if s.Weight < 1 || s.Weight > 10000 {
			return fmt.Errorf("敌人招式 %s 的同级权重应为 1 到 10000 的整数", m.Node)
		}
		if s.Filter != nil && !s.Filter.checkScope(0, budget, true) {
			return fmt.Errorf("敌人招式 %s 的策略条件无效", m.Node)
		}
		if !s.Fallback {
			continue
		}
		fallbacks++
		// A fallback may need to approach, turn or cool down. It must
		// never depend on a move that couldn't itself be selected.
		if m.After != "" || m.When != nil || s.Filter != nil || s.AvoidRepeat || m.Stage != 0 ||
			(m.Gate != "" && m.Gate != "any") || m.HPBelow != 0 || m.Home || m.Min > p.Sight || m.usesMemory() || m.Ram {
			return fmt.Errorf("敌人招式 %s 的兜底须能独立起手，不可依赖条件、记忆、接招、归位、撞击或警戒范围外的目标", m.Node)
		}
	}
	if enabled && (fallbacks != 1 || len(p.Moves) < 2) {
		return fmt.Errorf("敌人行为 %s 启用候选策略时须有至少一个常规招式和恰好一个独立兜底", p.Node)
	}
	return nil
}

type candidateHistory labtrace.EnemyHistory

func (b *behaviorState) history(m *BehaviorMove, f int) candidateHistory {
	h := candidateHistory{LastAge: -1, Age: -1}
	a := b.memory
	if a == nil {
		return h
	}
	if a.target.valid {
		h.Held = f - a.target.since
	}
	if used, ok := a.last[m]; ok {
		h.Age = f - used.end
	}
	if a.run == m {
		h.Consecutive = a.chain
	}
	if a.run != nil && b.previous.move == a.run {
		h.Result = previousVerdict(b.previous)
		h.LastAge = f - b.previous.end
	}
	return h
}

// Only strategy.filter may read these operands. No lookup by a node name
// or by a slot supplied by the blueprint is permitted here.
func (h candidateHistory) read(op string) (float64, bool) {
	var yes bool
	switch op {
	case "choiceHeld":
		return float64(h.Held), true
	case "choiceLastAge":
		return float64(h.LastAge), true
	case "choiceAge":
		return float64(h.Age), true
	case "choiceStreak":
		return float64(h.Consecutive), true
	case "choiceUsed":
		yes = h.Age >= 0
	case "choiceSame":
		yes = h.Consecutive > 0
	case "choiceHit":
		yes = h.Result == "命中"
	case "choiceEvade":
		yes = h.Result == "被规避"
	case "choiceMiss":
		yes = h.Result == "全部落空"
	case "choiceCancel":
		yes = h.Result == "被打断"
	default:
		return 0, false
	}
	if yes {
		return 1, true
	}
	return 0, true
}

type selectionState struct {
	order              []int
	generation, serial uint32
	pool               uint32 // validated maximum of 24 moves
	total, draw        int
}

func (b *behaviorState) initStrategy(old *behaviorState) {
	if b.memory == nil {
		return
	}
	moves := b.profile.Moves
	for i := range moves {
		if moves[i].Strategy == nil {
			continue
		}
		s := &selectionState{order: make([]int, len(moves)), generation: 1}
		if old.strategy != nil {
			s.generation = old.strategy.generation + 1
		}
		for j := range moves {
			s.order[j] = j
		}
		slices.SortFunc(s.order, func(i, j int) int { return strings.Compare(moves[i].Node, moves[j].Node) })
		b.strategy = s
		return
	}
}

func (b *behaviorState) candidateIndex(k int) int {
	if b.strategy != nil {
		return b.strategy.order[k]
	}
	return (b.cursor + k) % len(b.profile.Moves)
}

func (m *BehaviorMove) fallback() bool { return m != nil && m.Strategy != nil && m.Strategy.Fallback }
func (m *BehaviorMove) weight() int {
	if m.Strategy != nil {
		return m.Strategy.Weight
	}
	return 1
}

func policyAbove(m, prior *BehaviorMove) bool {
	if prior != nil && m.fallback() != prior.fallback() {
		return !m.fallback()
	}
	return outranks(m, prior, true)
}

// Evaluate only the highest ready tier. The deterministic stream is keyed
// by enemy instance and actual start count. Waiting, facing, diagnostics,
// and other actors' choices cannot advance it or the combat RNG.
func (b *behaviorState) pick(e *Enemy, ready uint32) int {
	s, moves := b.strategy, b.profile.Moves
	s.pool, s.total, s.draw = 0, 0, 0
	best := -1
	for _, j := range s.order {
		if ready&(1<<j) == 0 {
			continue
		}
		m := &moves[j]
		if best < 0 || policyAbove(m, &moves[best]) {
			best, s.total, s.pool = j, 0, 0
		} else if policyAbove(&moves[best], m) {
			continue
		}
		s.total += m.weight()
		s.pool |= 1 << j
	}
	if best < 0 || s.pool&(s.pool-1) == 0 {
		return best
	}
	key := uint64(e.Core.Seed) ^ uint64(b.slot+1)<<48 ^ uint64(b.born)
	seq := uint64(s.generation)<<32 | uint64(s.serial+1)
	s.draw = int(rand.New(rand.NewPCG(key, seq)).Uint64N(uint64(s.total))) + 1
	ticket := s.draw
	for _, j := range s.order {
		if s.pool&(1<<j) != 0 {
			ticket -= moves[j].weight()
			if ticket <= 0 {
				return j
			}
		}
	}
	return best
}
