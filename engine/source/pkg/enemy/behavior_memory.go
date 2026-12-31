// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// Deliberately local to one BehaviorProfile instance. Only completed or
// interrupted casts are counted. Contacts of lingering zones never enter it.
type actionMemory struct {
	stage, since int
	target       struct {
		focus        behaviorFocus
		actor, since int
		valid        bool
	}
	last  map[*BehaviorMove]castTimes
	run   *BehaviorMove
	count int
	chain int // consecutive completed moves, independent of the optional streak gate
}

type castTimes struct{ start, end int }

func (m *BehaviorMove) usesMemory() bool {
	return m.StreakLimit != 0 || m.StreakFrames != 0 || m.FocusFrames != 0 || m.RestFrames != 0
}

func (m *BehaviorMove) validateMemory() error {
	if m.StreakLimit < 0 || m.StreakLimit > 60 || m.StreakFrames < 0 || m.StreakFrames > 10800 ||
		m.FocusFrames < 0 || m.FocusFrames > 10800 || m.RestFrames < 0 || m.RestFrames > 10800 {
		return fmt.Errorf("敌人招式 %s 的连续上限应在 0 至 60，记忆、目标保持和收招后间隔应在 0 至 10800 帧", m.Node)
	}
	if (m.StreakLimit > 0) != (m.StreakFrames > 0) {
		return fmt.Errorf("敌人招式 %s 的连续上限和连续记忆帧必须同时设置为正数，或同时为 0", m.Node)
	}
	return nil
}

func (b *behaviorState) initMemory() {
	if b.party == nil || b.party.settings == nil || b.party.settings.Mode != "auto" {
		return
	}
	for i := range b.profile.Moves {
		if b.profile.Moves[i].usesMemory() || b.profile.Moves[i].Strategy != nil {
			b.memory = &actionMemory{stage: 1, last: make(map[*BehaviorMove]castTimes)}
			return
		}
	}
}

// Phase changes are independent of a move's original cooldown and any
// explicitly authored follow-up. New target, rest and streak gates start
// from an empty observation history, even while the actor is disabled.
func (a *actionMemory) enterStage(e *Enemy, f int) bool {
	if a == nil || a.stage == e.behaviorStage() {
		return false
	}
	clear(a.last)
	*a = actionMemory{stage: e.behaviorStage(), since: f, last: a.last}
	return true
}

func (a *actionMemory) track(f, actor int, focus behaviorFocus, valid bool) {
	t := &a.target
	if !valid {
		t.valid = false
		return
	}
	// A switch under an existing decoy does not change that decoy.
	if focus.name != "" {
		actor = -1
	}
	if !t.valid || !focus.same(t.focus) || actor != t.actor {
		t.since = f
	}
	t.focus, t.actor, t.valid = focus, actor, true
}

func (b *behaviorState) trackMemory(e *Enemy) {
	a := b.memory
	if a == nil {
		return
	}
	target := b.focus.point(e.Core.Combat.Player().Pos())
	seen := b.canPursue(e, e.Pos().Distance(target), b.home.Distance(target))
	a.track(e.Core.F, e.Core.Player.Active(), b.focus, seen)
}

func (a *actionMemory) streak(m *BehaviorMove, f int) int {
	if a.run == m && f-a.last[m].end < m.StreakFrames {
		return a.count
	}
	return 0
}

func (a *actionMemory) finish(x *behaviorCast, f int) {
	if x.start < a.since {
		return
	} // old cast cancelled or completed on the first frame of this phase
	m := x.m
	// The gap applies between completion and the NEXT START. An unusually
	// long windup or recovery cannot expire a streak during a committed cast.
	a.count = a.streak(m, x.start) + 1
	if a.run == m {
		a.chain++
	} else {
		a.chain = 1
	}
	a.run = m
	a.last[m] = castTimes{start: x.start, end: f}
}

// A verdict and its snapshot share the exact same comparisons. Copy the
// figures only while collecting a diagnostic, never in the batch hot path.
func (a *actionMemory) test(m *BehaviorMove, f int, details *labtrace.EnemyCandidate) rejected {
	if a == nil || !m.usesMemory() {
		return 0
	}
	streak := a.streak(m, f)
	last, used := a.last[m]
	held := 0
	if a.target.valid {
		held = f - a.target.since
	}
	if details != nil {
		details.StreakLimit = m.StreakLimit
		details.StreakFrames = m.StreakFrames
		details.Streak = streak
		details.FocusFrames = m.FocusFrames
		details.Held = held
		details.RestFrames = m.RestFrames
		if used {
			details.Used = true
			details.LastStart = last.start
			details.LastEnd = last.end
		}
	}
	if m.FocusFrames > 0 && (!a.target.valid || held < m.FocusFrames) {
		return shortFocus
	}
	if m.RestFrames > 0 && used && f-last.end < m.RestFrames {
		return resting
	}
	if m.StreakLimit > 0 && streak >= m.StreakLimit {
		return streakFull
	}
	return 0
}
