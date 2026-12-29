package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/enemy"
	"maps"
)

// Resource changes can originate from the native skill as well as from the graph.
// Evaluate the graph against the new power before the host switches mode.
func (o *abilityOverride) checkTransition(value int, enter bool) bool {
	o.vars["decode"] = value
	if enter {
		return o.eval(*o.spec.Enter) != 0
	}
	return o.eval(*o.spec.Leave) != 0
}

type ownerTask struct {
	restore func() func()
	key     string
	early   bool
	body    []CharAction
}

func (o *abilityOverride) delay(a CharAction, src int) {
	if t := o.tape(); t != nil {
		defer o.entered(a, "schedule")()
	}
	if len(a.Then) == 0 {
		return
	}
	if a.Targets != nil {
		if o.port == nil {
			return
		}
		// Freeze the aim point only. Per-target effects still resolve against
		// the live occupants on arrival, including nested delayed callbacks.
		prev := o.port.msg
		pinned := message{frame: o.c.F}
		if prev != nil {
			pinned = *prev
		}
		ok := false
		for _, target := range o.port.selectObjects(a.Targets) {
			if pinned.pos, ok = o.port.position(target); ok {
				break
			}
		}
		if !ok {
			return
		}
		o.port.msg = &pinned
		defer func() { o.port.msg = prev }()
	}
	if x := o.contextObject; x != nil && a.Op == "cast" {
		x.after(a.Delay, func() { o.actions(a.Then, o.src) })
		return
	}
	restore := o.port.capture()
	if a.Op == "independent" || a.Op == "independentCharacter" || a.Op == "independentEnemy" || a.Op == "contact" {
		due := o.independentJob(a, restore)
		if a.Op == "independentEnemy" {
			// Capture the identity only. A delayed task must not be able to alter
			// the completed strike or the next enemy that takes this target slot.
			if o.hook == nil {
				return
			}
			victim, ok := o.hook.target.(*enemy.Enemy)
			if !ok {
				return
			}
			victim.QueueEnemyTask(func() {
				for _, t := range o.c.Combat.Enemies() {
					if t == victim && t.IsAlive() {
						prev := o.hook
						defer func() { o.hook = prev }()
						o.hook = &actorEvent{target: victim}
						due()
						return
					}
				}
			}, a.Delay)
		} else if a.Op == "contact" {
			o.c.ContactTasks().Add(due, a.Delay)
		} else if a.Op == "independentCharacter" {
			o.owner.QueueCharTask(due, a.Delay)
		} else {
			o.c.Tasks.Add(due, a.Delay)
		}
		return
	}
	if a.Op == "recast" || a.Op == "character" {
		if a.Delay == 0 && !bus(o.c).charge(&message{name: "同帧延时", node: a.Node}, a.Node) {
			return
		}
		generation := o.generation
		due := func() {
			if generation != o.generation || o.c.GraphErr != nil {
				return
			}
			defer restore()()
			o.syncPower()
			o.actions(a.Then, o.src)
		}
		if a.Op == "character" {
			o.owner.QueueCharTask(due, a.Delay)
		} else {
			o.c.Tasks.Add(due, a.Delay)
		}
		return
	}
	if a.Op == "cast" {
		o.c.Tasks.Add(func() {
			if o.src == src {
				defer restore()()
				o.syncPower()
				o.actions(a.Then, src)
			}
		}, a.Delay)
		return
	}
	task := &ownerTask{restore: restore, key: a.Var, early: a.Op == "skill", body: a.Then}
	o.replaceTask(task)
	due := func() { o.completeTask(task) }
	if a.Op == "ownerCharacter" {
		o.owner.QueueCharTask(due, a.Delay)
	} else {
		o.c.Tasks.Add(due, a.Delay)
	}
}

// Identity, not the deadline, disambiguates two replacements on the same frame.
func (o *abilityOverride) replaceTask(task *ownerTask) {
	for i, t := range o.owned {
		if t.key == task.key {
			o.owned = append(o.owned[:i], o.owned[i+1:]...)
			break
		}
	}
	o.owned = append(o.owned, task)
}

func (o *abilityOverride) completeTask(task *ownerTask) {
	for i, t := range o.owned {
		if t != task {
			continue
		}
		o.owned = append(o.owned[:i], o.owned[i+1:]...)
		o.syncPower()
		if t.restore != nil {
			defer t.restore()()
		}
		o.actions(t.body, o.src)
		return
	}
}

// Take a snapshot so callbacks may safely schedule or replace other tasks.
func (o *abilityOverride) onSkill() {
	for _, t := range append([]*ownerTask(nil), o.owned...) {
		if t.early {
			o.completeTask(t)
		}
	}
}

// State spans are evaluated before point events, including when seeking into
// or out of a span. The last matching track wins. Pausing freezes the overlay;
// the underlying resource state remains owned by the character.
func (tl *timelineState) resolveMode(events []TimelineEventSpec) {
	tl.mode = nil
	clear(tl.windows)
	for i := range events {
		e := &events[i]
		if tl.cursor < e.Frame || tl.cursor-e.Frame >= e.Duration {
			continue
		}
		if e.Window != "" {
			if tl.windows == nil {
				tl.windows = make(map[string]bool)
			}
			tl.windows[e.Window] = true
			continue
		}
		if len(e.Actions) != 1 {
			continue
		}
		a := &e.Actions[0]
		if a.Type == "state" && a.Op == "span" {
			tl.mode = &a.State
		}
	}
}

func (o *abilityOverride) mode(base int) int {
	if tl := o.tl; tl != nil && !tl.stopped && tl.src == o.src && tl.mode != nil {
		return *tl.mode
	}
	return base
}

func (o *abilityOverride) readVar(key string) int {
	if cell := o.shared[key]; cell != nil {
		return int(cell.read())
	}
	v := o.vars[key]
	if key == "fagio" {
		return o.mode(v)
	}
	return v
}

func (o *abilityOverride) timelineWindow(key string) bool {
	tl := o.tl
	return tl != nil && tl.src == o.src && !tl.stopped && tl.windows[key]
}

func (o *abilityOverride) independentJob(a CharAction, restore func() func()) func() {
	// Different casts can be in flight concurrently. Only arguments and
	// cast identity follow this job. Actor resources remain live.
	params, state := maps.Clone(o.inputs), o.strikeState()
	command := o.normalForDelay(a)
	return func() {
		if o.c.GraphErr != nil || o.effects != nil && o.effects.detached {
			return
		}
		defer restore()()
		previous, impact := o.inputs, o.impact
		defer func() { o.inputs, o.impact = previous, impact }()
		o.inputs, o.impact = params, state
		o.syncPower()
		if command != nil {
			defer o.deliverNormal(command)()
		}
		o.actions(a.Then, o.src)
	}
}
