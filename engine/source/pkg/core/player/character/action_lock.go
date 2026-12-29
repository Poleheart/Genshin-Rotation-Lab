package character

import (
	"fmt"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/keys"
)

type actionLock struct {
	key   string
	label string
	wait  bool
}

// Names are scoped by the caller, just like independent status modifiers.
// Ending one restriction must not lift a second, overlapping one.
func (c *CharWrapper) SetActionLock(k action.Action, key string, duration int, hitlag bool) {
	c.SetActionGate(k, key, duration, hitlag, false)
}

// A timed interval accepts queued input. Only an incompatible action
// rejects it. Reapplying the same source may change either mode.
func (c *CharWrapper) SetActionGate(k action.Action, key string, duration int, hitlag, wait bool) {
	c.SetNamedActionGate(k, key, key, duration, hitlag, wait)
}

// The unique storage key can include graph IDs. Keep diagnostics readable
// even when two equipped graphs declare a restriction with the same name.
func (c *CharWrapper) SetNamedActionGate(k action.Action, key, label string, duration int, hitlag, wait bool) {
	if duration <= 0 {
		c.DeleteStatus(key)
		return
	}
	if c.actionLocks == nil {
		c.actionLocks = make(map[action.Action][]actionLock)
	}
	if i := slices.IndexFunc(c.actionLocks[k], func(g actionLock) bool { return g.key == key }); i >= 0 {
		c.actionLocks[k][i].wait = wait
		c.actionLocks[k][i].label = label
	} else {
		c.actionLocks[k] = append(c.actionLocks[k], actionLock{key: key, label: label, wait: wait})
	}
	c.AddStatus(key, duration, hitlag)
}

// LabButtonLock reports both hard restrictions and queueable intervals
// without performing an input attempt or changing the live queue.
func (c *CharWrapper) LabButtonLock(k action.Action) string {
	for _, g := range c.actionLocks[k] {
		if g.wait && c.StatusDuration(g.key) > 0 {
			return "动作间隔中"
		}
		if !g.wait && c.StatusIsActive(g.key) {
			return "动作限制 · " + g.label
		}
	}
	return ""
}

func (c *CharWrapper) ActionReady(k action.Action, p map[string]int) (bool, action.Failure) {
	for _, lock := range c.actionLocks[k] {
		// Ready on the exact frame the interval reaches zero, as with a cooldown.
		if lock.wait && c.StatusDuration(lock.key) > 0 {
			return false, action.ActionInterval
		}
	}
	return c.Character.ActionReady(k, p)
}

func (c *CharWrapper) NextQueueItemIsValid(target keys.Char, next action.Action, p map[string]int) error {
	for _, g := range c.actionLocks[next] {
		key := g.key
		if !g.wait && c.StatusIsActive(key) {
			return fmt.Errorf("动作限制「%s」生效中，无法执行%s", g.label, next.DisplayName())
		}
	}
	return c.Character.NextQueueItemIsValid(target, next, p)
}
