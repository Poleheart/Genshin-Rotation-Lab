package blueprint

import (
	"fmt"
	"math"
	"slices"
	"strings"
	"unicode"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// SpawnSpec is data. The tick and termination programs live on the action's
// Then and Else arms. Slots select an owner's current object. Pending work
// instead holds a pointer to the exact generation that scheduled it.
type SpawnSpec struct {
	Companion       *CompanionSpec `json:"companion,omitempty"`
	Gate            *EntryGateSpec `json:"gate,omitempty"`
	Cycle           *CycleSpec     `json:"cycle,omitempty"`
	Policy          *Expr          `json:"policy,omitempty"`
	Created         []CharAction   `json:"created,omitempty"`
	Shell           bool           `json:"shell,omitempty"`
	Field           *FieldSpec     `json:"field,omitempty"`
	Name, Mode      string
	First, Interval Expr
}

// Slots can be shared by a graph or scoped to the object currently visited.
// Reference IDs are disjoint for characters and enemies. Zero denotes no item.
const itemSlotPrefix = "@item/"

type objectSlot struct {
	fork  int // private cycle or summon instance, zero for the shared slot
	item  int
	mount *instance
	actor int
	key   string
}
type objectWorld struct {
	watchEnemyClocks       bool
	fields                 fieldWorld
	serial, depth, pending int
	slots                  map[objectSlot]*livingObject
	exclusive              map[string]*livingObject
}
type livingObject struct {
	labRequest                                      int
	labDismiss                                      *info.LabDecision
	panel                                           *info.Snapshot
	construct                                       *constructLink
	pet                                             *companionState
	releaseGate                                     func()
	poise                                           map[int]func()
	impact                                          *impactState
	pos                                             info.Point
	cycle                                           *cycleState
	field                                           *areaState
	parent                                          *livingObject
	children                                        []*livingObject
	graph                                           *abilityOverride
	where                                           origin
	slot                                            objectSlot
	label, group, node                              string
	instance, cast, born, until, next, every, ticks int
	originSeq                                       int
	reason                                          string
	pulse, end                                      []CharAction
	restore                                         func() func()
	cancel                                          func() bool
	// Callbacks may change the deadline, dismiss, or replace the instance.
	running bool
	jobs    map[*objectJob]struct{}
	waiting map[string]*resourceRequest
	inputs  map[string]int
}

func objectKey(s string) bool {
	if strings.HasPrefix(s, itemSlotPrefix) {
		s = strings.TrimPrefix(s, itemSlotPrefix)
		if s == eachSlot || strings.HasPrefix(s, itemSlotPrefix) {
			return false
		}
	}
	return s != "" && strings.TrimSpace(s) == s && len(s) <= 160 && strings.IndexFunc(s, unicode.IsControl) < 0
}
func validObjectFrame(n float64, low int) bool {
	return n >= float64(low) && n <= maxActionFrames && math.Trunc(n) == n
}

// A parameter may carry a fallback literal. Its effective value is checked
// when the action runs, after resolving the input for this cast.
func objectFrameInput(e Expr, min int) bool {
	if e.Query != "" || e.Op != "" || e.Source != nil {
		return true
	}
	if e.Const != nil {
		return validObjectFrame(*e.Const, min)
	}
	return e.Lookup != nil || e.Refine != nil || e.RefinePlus != nil || e.Pieces || e.Stack != "" || e.Local != "" || e.IfConsAtLeast != nil || e.IfActive != nil || e.IfOffField != nil || len(e.Add)+len(e.Mul)+len(e.Min)+len(e.Max)+len(e.Talent) > 0
}

func validateObjectAction(a CharAction) error {
	if !objectKey(a.Key) || a.Type == "spawn" && a.Key == eachSlot || a.Node == "" || a.Delay != 0 {
		return fmt.Errorf("请连接有效的对象槽，延时请使用独立节点")
	}
	if a.Type == "dismiss" && a.Op == "gate" {
		return checkStrikeInputs(a.Inputs, map[string]strikeBound{"instance": {0, 2147483647, true}})
	}
	minDuration := 1
	if a.Spawn != nil && a.Spawn.Cycle != nil {
		minDuration = 0
	}
	if a.Type != "dismiss" && !objectFrameInput(a.Amount, minDuration) {
		return fmt.Errorf("持续帧应为 1 至 %d 的整数", maxActionFrames)
	}
	if a.Type == "spawn" {
		x := a.Spawn
		if x == nil || !objectKey(x.Name) || !contains([]string{"replace", "ignore", "refresh"}, x.Mode) {
			return fmt.Errorf("召唤物名称或重施处理无效")
		}
		if x.Companion != nil {
			if !x.Shell || x.Gate != nil || x.Field != nil || x.Cycle != nil {
				return fmt.Errorf("召唤物生命与指令仅适用于独立召唤物")
			}
			if err := x.Companion.check(); err != nil {
				return err
			}
		}
		if x.Gate != nil {
			if !x.Shell || x.Cycle != nil || x.Field != nil || x.Mode != "replace" || x.Policy != nil || x.Gate.Host != "" && (!objectKey(x.Gate.Host) || x.Gate.Host == a.Key) {
				return fmt.Errorf("上场限制的宿主或对象类型无效")
			}
			if err := x.Gate.Targets.check(0); err != nil {
				return err
			}
		}
		if x.Cycle != nil {
			if x.Field != nil || x.Shell || len(x.Created) > 0 {
				return fmt.Errorf("周期与对象存续不能合并为同一实例")
			}
			if err := x.Cycle.check(a.Key); err != nil {
				return err
			}
		}
		if x.Shell && len(a.Then) > 0 {
			return fmt.Errorf("请将重复执行的任务接到独立周期上")
		}
		if x.Field != nil {
			if err := x.Field.check(); err != nil {
				return err
			}
		}
		if !x.Shell && (!objectFrameInput(x.First, 0) || !objectFrameInput(x.Interval, 1)) {
			return fmt.Errorf("首次触发帧不得为负，周期间隔必须为正整数")
		}
	}
	return nil
}

func (o *abilityOverride) world() *objectWorld { return &bus(o.c).world }
func (o *abilityOverride) objectSlot(key string) objectSlot {
	slot := objectSlot{actor: o.owner.Index(), key: key, mount: o.gearMount()}
	if strings.HasPrefix(key, itemSlotPrefix) && o.port != nil {
		slot.item = int(o.port.item.id())
	}
	return slot
}
func (x *livingObject) alive() bool {
	if x.borrowedPickup() {
		return x.reason == "" && x.pet.pickup.IsAlive() && x.pet.pickup.Duration != 0
	}
	return x != nil && x.reason == "" && (x.finishing() || x.graph.c.F < x.until && (x.parent == nil || x.parent.alive()))
}

// Parallel summons and cycles keep their own identity throughout callbacks,
// including a pulse on a child attached to a specific parent.
// An outside reader still sees the shared slot. It cannot stop an arbitrary
// copy. The existing @each iterator can address a specific live instance.
func (o *abilityOverride) callbackSlot(key string) objectSlot {
	slot := o.objectSlot(key)
	for x := o.contextObject; x != nil; x = x.parent {
		if x.slot.fork == 0 {
			continue
		}
		base := x.slot
		base.fork = 0
		if base == slot {
			return x.slot
		}
	}
	return slot
}
func (o *abilityOverride) lookupObject(key string) *livingObject {
	if key == eachSlot {
		return o.iteration
	}
	slot := o.callbackSlot(key)
	if x := o.contextObject; x != nil && x.slot == slot {
		return x
	}
	return o.world().slots[slot]
}
func (o *abilityOverride) objectValue(key, field string) float64 {
	// End handlers are allowed to inspect their own frozen clocks. A lookup
	// by any other graph never exposes a terminated or out-of-range object.
	x := o.lookupObject(key)
	if x == nil || x != o.contextObject && !x.alive() {
		return 0
	}
	f := o.c.F
	switch field {
	case "x":
		return x.pos.X
	case "y":
		return x.pos.Y
	case "distance":
		if o.c.Combat == nil || o.c.Combat.Player() == nil {
			return 0
		}
		return x.pos.Distance(o.c.Combat.Player().Pos())
	}
	if x.pet != nil {
		switch field {
		case "hp":
			return x.pet.current
		case "maxHP":
			return x.pet.maximum
		case "objectClass":
			return float64(x.pet.class)
		case "touchBloom", "touchBurning", "touchQuicken":
			if body := x.pet.body; body != nil && body.reaction == field {
				return 1
			}
			return 0
		case "touchElement", "touchSource", "touchUnits":
			b := x.pet.body
			if b == nil {
				return 0
			}
			if field == "touchElement" {
				return b.element
			}
			if field == "touchSource" {
				return b.source
			}
			return b.units
		case "payload":
			return x.pet.payload
		case "memory":
			return num(x.pet.memory)
		case "depleted":
			return num(x.pet.ending == "depleted" || x.reason == "depleted")
		case "expired", "dismissed", "replaced":
			return num(x.pet.ending == field || x.reason == field)
		}
	}
	switch field {
	case "members", "grants":
		if x.field != nil {
			return float64(x.field.count(field == "grants"))
		}
	case "next":
		if x.alive() && x.recurring() && !x.lastPulse() && x.nextPulse() < x.deadline() {
			return float64(max(x.nextPulse()-f, 0))
		}
	case "interval":
		return float64(x.every)
	case "limit":
		if x.cycle != nil {
			return float64(x.cycle.limit)
		}
	case "completed":
		return num(x.reason == "completed")
	case "actionEnd":
		return num(x.reason == "actionEnd")
	case "lost":
		return num(x.reason == "lost")
	case "kind":
		if x.releaseGate != nil {
			return 5
		}
		if x.cycle != nil {
			return 4
		}
		if x.field != nil {
			return 2
		}
		if x.group != "" {
			return 3
		}
		return 1
	case "alive":
		return num(x.alive())
	case "born":
		return float64(x.born)
	case "elapsed":
		return float64(min(f, x.until) - x.born)
	case "remaining":
		if x.alive() {
			return float64(x.visibleLife())
		}
	case "duration":
		if end := x.deadline(); end != math.MaxInt32 {
			return float64(end - x.born)
		}
	case "ticks":
		return float64(x.ticks)
	case "id":
		return float64(x.instance)
	case "owner":
		return float64(x.slot.actor + 1)
	case "expired":
		return num(x.reason == "expired")
	case "replaced":
		return num(x.reason == "replaced")
	case "dismissed":
		return num(x.reason == "dismissed")
	}
	return 0
}
func (x *livingObject) trace(state string, old, next int) func() {
	o := x.graph
	if o.c.Log != nil && o.c.Flags.LogDebug && state != "enter" && state != "pulse" {
		evt := o.c.Log.NewEvent(x.label, glog.LogCharacterEvent, x.slot.actor).
			Write("object_event", state).Write("object_instance", x.instance).
			Write("object_frames", next).Write("object_group", x.group)
		if state == "spawn" || state == "field" || state == "expired" || state == "dismissed" || state == "replaced" {
			link := &info.LabDecision{Node: x.node, Publisher: o.owner.Index() + 1, Slot: o.ability, Request: x.labRequest, Cast: x.cast}
			if state == "dismissed" && x.labDismiss != nil {
				link = x.labDismiss
			}
			evt.Write("lab_object", link).Write("object_born", x.born)
		}
	}
	t := o.tape()
	if t == nil {
		return func() {}
	}
	v := o.at(x.where, "object", x.label)
	v.State = state
	v.Slot = x.slot.key
	v.Instance = x.instance
	v.Node = x.node
	v.Mount = x.mountPath()
	v.Provider = x.group
	v.Cast = o.castID(x.cast)
	v.Local = labtrace.I(o.c.F - x.born)
	v.Cause = x.originSeq
	v.Before = number(float64(old))
	v.After = number(float64(next))
	v.Unit = "frames"
	if state == "pulse" || state == "completed" || state == "actionEnd" {
		v.Value = number(float64(x.ticks))
		v.Unit = "count"
		v.Before = nil
		v.After = nil
	}
	close := t.Push(v)
	if state == "entryGate" || state == "spawn" || state == "claim" || state == "field" || state == "cycle" {
		x.originSeq = t.Current().Seq
	}
	return close
}
func (x *livingObject) run(program []CharAction) {
	if len(program) > 0 {
		x.enter(x.restore, func() { x.graph.actions(program, x.graph.src) })
	}
}
func (x *livingObject) enter(restore func() func(), body func()) {
	o := x.graph
	w := o.world()
	if w.depth >= 32 {
		bus(o.c).fail("对象回调超过 32 层，检查对象槽 %s 与节点 %s", x.slot.key, x.node)
		return
	}
	if o.c.GraphErr != nil {
		return
	}
	w.depth++
	defer func() { w.depth-- }()
	prev, inputs := o.contextObject, o.inputs
	o.contextObject, o.inputs = x, x.inputs
	defer func() { o.contextObject, o.inputs = prev, inputs }()
	defer restore()()
	o.syncPower()
	body()
}

func (o *abilityOverride) createObject(key, label, group, node string, site origin, cast, duration int) *livingObject {
	return o.createInstance(key, label, group, node, site, cast, duration, false)
}
func (o *abilityOverride) createInstance(key, label, group, node string, site origin, cast, duration int, parallel bool) *livingObject {
	slot := o.objectSlot(key)
	if slot.item == 0 && strings.HasPrefix(key, itemSlotPrefix) {
		bus(o.c).fail("节点 %s 的对象槽 %s 按当前对象分槽，请从遍历对象或成员回调创建", node, strings.TrimPrefix(key, itemSlotPrefix))
		return nil
	}
	w := o.world()
	if w.slots == nil {
		w.slots = make(map[objectSlot]*livingObject)
	}
	if len(w.slots) >= 256 {
		bus(o.c).fail("同时存续的对象超过 256 个，节点 %s", node)
		return nil
	}
	w.serial++
	if parallel {
		slot.fork = w.serial
	}
	x := &livingObject{graph: o, impact: o.strikeState(), slot: slot, label: label, group: group, where: site, node: node,
		cast: cast, born: o.c.F, until: o.c.F + duration, instance: w.serial, inputs: o.inputs, restore: o.port.capture()}
	if o.c.Flags.LogDebug {
		if x.impact != nil {
			x.labRequest = x.impact.labRequest
		}
		if o.contextObject != nil {
			x.labRequest = o.contextObject.labRequest
		}
	}
	if o.c.Combat != nil && o.c.Combat.Player() != nil {
		x.pos = o.c.Combat.Player().Pos()
	}
	w.slots[x.slot] = x
	if group != "" {
		if w.exclusive == nil {
			w.exclusive = make(map[string]*livingObject)
		}
		w.exclusive[group] = x
	}
	return x
}

// Non-keyed waits inside object programs follow the exact object generation,
// independently of recasts and the currently active character. Deliberately
// actor-owned, keyed tasks retain the separate skill_flow.go lifetime.
type objectJob struct {
	cancel    func() bool
	abandoned func()
}

func (x *livingObject) after(delay int, body func()) *objectJob {
	if !x.alive() {
		return nil
	}
	o := x.graph
	world := o.world()
	if world.pending >= 4096 {
		bus(o.c).fail("召唤物或境界的延时任务超过 4096 个，检查节点 %s", x.node)
		return nil
	}
	if x.jobs == nil {
		x.jobs = make(map[*objectJob]struct{})
	}
	job := &objectJob{}
	x.jobs[job] = struct{}{}
	world.pending++
	restore := o.port.capture()
	job.cancel = o.c.Tasks.Schedule(func() {
		if _, pending := x.jobs[job]; !pending {
			return
		}
		delete(x.jobs, job)
		world.pending--
		if x.alive() && world.slots[x.slot] == x {
			x.enter(restore, body)
		} else if job.abandoned != nil {
			job.abandoned()
		}
	}, delay)
	return job
}

func (x *livingObject) cancelJob(job *objectJob) {
	if _, pending := x.jobs[job]; !pending {
		return
	}
	job.cancel()
	delete(x.jobs, job)
	if job.abandoned != nil {
		job.abandoned()
	}
	x.graph.world().pending--
}

// Only one pending clock callback per object, even across repeated refreshes.
// Cancellation unlinks the closure from the shared frame heap.
func (x *livingObject) arm() {
	if x.running || x.reason != "" {
		return
	}
	if x.cancel != nil {
		x.cancel()
		x.cancel = nil
	}
	due := x.until
	if x.field != nil {
		due = min(due, x.field.due())
	}
	if x.recurring() && !x.lastPulse() {
		if x.cycle != nil && (x.cycle.owner != nil || x.cycle.target != nil) {
			x.armPulse()
		} else {
			due = min(due, x.next)
		}
	}
	if x.cycle != nil && x.cycle.series != nil {
		x.cancel = x.cycle.series(x.wake, max(0, due-x.graph.c.F))
		return
	}
	queue := x.graph.c.Tasks
	if x.cycle != nil && x.cycle.beforePlayer {
		queue = x.graph.c.SummonTasks()
	}
	x.cancel = queue.Schedule(x.wake, max(0, due-x.graph.c.F))
}
func (x *livingObject) wake() {
	x.cancel = nil
	w := x.graph.world()
	if w.slots[x.slot] != x || x.reason != "" {
		return
	}
	if !x.alive() {
		x.close("expired")
		return
	}
	x.running = true
	if x.field != nil {
		x.field.update(true)
	}
	if x.alive() && x.cycle != nil && x.nextPulse() <= x.graph.c.F {
		x.cyclePulse()
	} else if x.alive() && len(x.pulse) > 0 && x.next <= x.graph.c.F {
		x.next += x.every
		x.ticks++
		done := x.trace("pulse", 0, 0)
		if x.field != nil {
			x.field.each(x.pulse)
		} else {
			x.run(x.pulse)
		}
		done()
	}
	x.running = false
	if x.graph.c.GraphErr == nil {
		x.arm()
	}
}
func (x *livingObject) renew(duration int) {
	f := x.graph.c.F
	before := x.visibleLife()
	x.until = f + duration
	defer x.trace("renew", before, x.visibleLife())()
	x.arm()
}
func (x *livingObject) close(reason string) {
	if x.borrowedPickup() {
		if x.alive() {
			x.reason = reason
			x.pet.pickup.Kill()
		}
		return
	}
	o := x.graph
	w := o.world()
	if x.reason != "" || x.finishing() || w.slots[x.slot] != x {
		return
	}
	x.beforeEnd(reason)
	x.reason = reason
	if x.pet != nil && x.pet.body != nil && x.pet.body.IsAlive() {
		x.pet.body.Kill()
	}
	if x.pet != nil && x.pet.pickup != nil && x.pet.pickup.IsAlive() {
		x.pet.pickup.Kill()
	}
	if link := x.construct; link != nil {
		x.construct = nil
		o.c.Constructs.Destroy(link.Key())
	}
	if x.cycle != nil && x.cycle.castBound {
		o.detachCycle(x)
	}
	if x.cancel != nil {
		x.cancel()
		x.cancel = nil
	}
	x.cancelPulse()
	if x.releaseGate != nil {
		x.releaseGate()
	}
	for _, revoke := range x.poise {
		revoke()
	}
	x.poise = nil
	x.cancelRequests()
	for job := range x.jobs {
		x.cancelJob(job)
	}
	x.jobs = nil
	delete(w.slots, x.slot)
	if x.group != "" && w.exclusive[x.group] == x {
		delete(w.exclusive, x.group)
	}
	defer x.trace(reason, x.visibleLife(), 0)()
	if x.parent != nil {
		if i := slices.Index(x.parent.children, x); i >= 0 {
			x.parent.children = slices.Delete(x.parent.children, i, i+1)
		}
		x.parent = nil
	}
	for _, child := range slices.Clone(x.children) {
		child.close("lost")
	}
	if x.field != nil {
		x.field.stop()
	}
	x.run(x.end)
	if x.pet != nil && o.c.Events.Observed(event.OnSummonEnded) {
		o.c.Events.Emit(event.OnSummonEnded, x.slot.actor, x.slot.key, x.instance, x.pet.memory, reason)
	}
}

// A prior task at the same frame can access a slot before the heap reaches
// its expiry. Reads stay pure. Writers settle the old generation first.
func (o *abilityOverride) currentObject(key string) *livingObject {
	w := o.world()
	if key == eachSlot {
		if x := o.iteration; x.alive() && (x.borrowedPickup() || w.slots[x.slot] == x) {
			return x
		}
		return nil
	}
	return o.settleSlot(o.callbackSlot(key))
}
func (o *abilityOverride) settleSlot(slot objectSlot) *livingObject {
	w := o.world()
	if x := w.slots[slot]; x != nil && !x.alive() {
		x.close("expired")
	}
	return w.slots[slot]
}

func (o *abilityOverride) objectAction(a CharAction, src int) {
	if m := o.gearMount(); m != nil && m.closing && a.Type == "spawn" {
		return
	}
	if a.Type != "spawn" {
		x := o.currentObject(a.Key)
		// A stale callback cannot dismiss the next occupant of the same slot.
		guard, guarded := a.Inputs["instance"]
		if x == nil || x.borrowedPickup() && a.Type != "dismiss" || a.Op == "gate" && (x.releaseGate == nil || guarded && float64(x.instance) != o.eval(guard)) ||
			a.Op == "cycle" && x.cycle == nil || a.Type == "retime" && (!x.recurring() || x.lastPulse()) ||
			o.contextObject != nil && o.contextObject.slot == x.slot && o.contextObject != x {
			if t := o.tape(); t != nil {
				t.Put(o.at(a.Addr, "skip", "对象已失效"))
			}
			o.actions(a.Else, src)
			return
		}
		if a.Type == "dismiss" {
			if o.c.Flags.LogDebug {
				x.labDismiss = &info.LabDecision{Node: a.Node, Publisher: o.owner.Index() + 1, Slot: o.ability}
				if s := o.strikeState(); s != nil {
					x.labDismiss.Request = s.labRequest
					x.labDismiss.Cast = s.cast
				}
			}
			x.close("dismissed")
		} else {
			n := o.eval(a.Amount)
			if !validObjectFrame(n, 1) {
				bus(o.c).fail("节点 %s 的剩余帧数应为 1 至 %d 的整数", a.Node, maxActionFrames)
				return
			}
			if a.Type == "retime" {
				o.traceInput(a, "duration", "距下次触发帧数", "frames", n)
				old := x.nextPulse() - o.c.F
				x.cancelPulse()
				x.next = o.c.F + int(n)
				if x.cycle != nil {
					// A new schedule replaces the command as well as the deadline.
					x.cycle.nextNormal = o.normalForCycle(x)
				}
				x.trace("retime", old, int(n))()
				x.arm()
			} else {
				x.renew(int(n))
			}
		}
		o.actions(a.Then, src)
		return
	}
	p := a.Spawn
	if p.Cycle != nil && p.Cycle.Parallel != nil {
		v := o.eval(*p.Cycle.Parallel)
		if v != 0 && v != 1 {
			bus(o.c).fail("节点 %s 的并行计时应为 0 或 1", a.Node)
			return
		}
		if v == 1 {
			o.startCycle(a, src, nil, "parallel")
			return
		}
	}
	parallel := false
	if pet := p.Companion; pet != nil && pet.Inputs.has("parallel") {
		params := sampledInputs{p: o.port, inputs: pet.Inputs, node: a.Node}
		parallel = params.flag("parallel", false)
		if params.bad {
			return
		}
	}
	var x *livingObject
	if !parallel {
		x = o.settleSlot(o.objectSlot(a.Key))
	}
	if p.Gate != nil {
		o.startGate(a, src, x)
		return
	}
	if x != nil && x.releaseGate != nil {
		bus(o.c).fail("节点 %s 的对象槽已由上场限制占用", a.Node)
		return
	}
	if p.Field != nil && len(p.Field.Inputs) > 0 {
		copy := *p
		copy.Field = o.fieldParameters(p.Field, a.Node)
		if copy.Field == nil {
			return
		}
		p = &copy
	}
	if p.Field != nil && (p.Field.Bind || p.Field.Anchor == "host") && (!o.contextObject.alive() || o.contextObject.slot == o.objectSlot(a.Key)) {
		bus(o.c).fail("节点 %s 需要在另一个存续对象的回调中创建绑定领域", a.Node)
		return
	}
	mode := p.Mode
	if p.Policy != nil {
		k := o.eval(*p.Policy)
		if !validObjectFrame(k, 0) || k > 2 {
			bus(o.c).fail("节点 %s 的重施方式应为 0 替换、1 刷新或 2 跳过", a.Node)
			return
		}
		mode = []string{"replace", "refresh", "ignore"}[int(k)]
	}
	if x != nil && (mode == "ignore" || x.group != "" || x.finishing()) {
		if t := o.tape(); t != nil {
			line := o.at(a.Addr, "skip", "对象槽已占用")
			line.Slot = a.Key
			line.Instance = x.instance
			t.Put(line)
		}
		return
	}
	if p.Cycle != nil {
		o.startCycle(a, src, x, mode)
		return
	}
	if x != nil && (x.cycle != nil || p.Shell && (x.field != nil) != (p.Field != nil)) {
		bus(o.c).fail("节点 %s 的对象槽类型冲突", a.Node)
		return
	}
	n := o.eval(a.Amount)
	if !validObjectFrame(n, 1) {
		bus(o.c).fail("节点 %s 的对象持续帧无效", a.Node)
		return
	}
	if x != nil && mode == "refresh" {
		x.renew(int(n))
		return
	}
	var pet *companionState
	var center info.Point
	if p.Companion != nil {
		if p.Companion.Center != nil {
			// Resolve before replacing a slot. An empty selection must neither
			// destroy the old summon nor silently move the new one to the player.
			found := false
			for _, q := range o.port.selectObjects(p.Companion.Center) {
				if center, found = o.port.position(q); found {
					break
				}
			}
			if !found {
				if t := o.tape(); t != nil {
					t.Put(o.at(a.Addr, "skip", "没有可用的召唤中心"))
				}
				return
			}
		}
		pet = o.newCompanion(a, p.Companion)
		if pet == nil {
			return
		}
	}
	var first, interval int
	if len(a.Then) > 0 {
		f, d := o.eval(p.First), o.eval(p.Interval)
		if !validObjectFrame(f, 0) || !validObjectFrame(d, 1) {
			bus(o.c).fail("节点 %s 的首次触发帧或周期间隔无效", a.Node)
			return
		}
		first, interval = int(f), int(d)
	}
	var f *areaState
	if p.Field != nil {
		f = o.prepareArea(p.Field)
		if f == nil {
			if t := o.tape(); t != nil {
				v := o.at(a.Addr, "skip", "领域锚点不存在")
				v.Node = a.Node
				t.Put(v)
			}
			return
		}
	}
	if x != nil {
		x.close("replaced")
		// The end program may have deliberately filled the slot.
		if o.settleSlot(o.objectSlot(a.Key)) != nil || o.c.GraphErr != nil {
			return
		}
	}
	x = o.createInstance(a.Key, p.Name, "", a.Node, a.Addr, src, int(n), parallel)
	if x == nil {
		return
	}
	x.pulse = a.Then
	x.end = a.Else
	x.next = o.c.F + first
	x.every = interval
	if f != nil {
		if f.spec.Bind || f.spec.Anchor == "host" {
			if !o.contextObject.alive() {
				x.close("lost")
				return
			}
			x.parent = o.contextObject
			x.parent.children = append(x.parent.children, x)
		}
		defer x.trace("field", 0, int(n))()
		f.attach(x)
		x.wake()
		if x.alive() {
			x.run(p.Created)
		}
		return
	}
	defer x.trace("spawn", 0, int(n))()
	x.pet = pet
	if pet != nil && p.Companion.Center != nil {
		x.pos = center
	}
	if pet != nil && pet.worldPosition {
		// The saved world point belongs to this cast, even at (0, 0).
		// It must not inherit the pose of a later active character.
		x.pos = pet.offset
	} else if pet != nil && pet.offset != (info.Point{}) {
		dir := info.DefaultDirection()
		if o.c.Combat != nil && o.c.Combat.Player() != nil {
			dir = o.c.Combat.Player().Direction()
			if dir == (info.Point{}) {
				dir = info.DefaultDirection()
			}
		}
		x.pos = info.CalcOffsetPoint(x.pos, pet.offset, dir)
	}
	x.publishPickup()
	x.publishElementalBody()
	x.notifyBirth()
	if !x.alive() {
		return
	}
	x.run(p.Created)
	if !x.alive() {
		return
	}
	if first == 0 && len(x.pulse) > 0 {
		x.wake()
	} else {
		x.arm()
	}
}
