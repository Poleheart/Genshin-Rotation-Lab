package blueprint

import (
	"fmt"
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
)

// A timer occupies its own slot. Host refers to a slot at creation only;
// subsequent ticks are linked to the actual instance, never its successor.
type CycleSpec struct {
	KeepOrder    *Expr    `json:"keepOrder,omitempty"`
	BeforePlayer *Expr    `json:"beforePlayer,omitempty"`
	Clock        *Objects `json:"clock,omitempty"`
	Parallel     *Expr    `json:"parallel,omitempty"`
	Host         string
	Count        Expr
	Cast         *Expr
	Series       []Expr
}
type cycleState struct {
	series       func(func(), int) func() bool
	beforePlayer bool
	target       *enemy.Enemy
	owner        *character.CharWrapper
	cancel       func() bool
	due          func() int
	intervals    []Expr
	limit        int
	castBound    bool
	nextNormal   *normalCommand
}

func (p *CycleSpec) check(key string) error {
	if p.Clock != nil {
		if err := p.Clock.check(0); err != nil {
			return err
		}
	}
	if v := p.KeepOrder; v != nil {
		if !objectFrameInput(*v, 0) || v.Const != nil && *v.Const > 1 {
			return fmt.Errorf("保留创建顺序应为开关")
		}
		if p.Clock != nil && v.Const != nil && *v.Const == 1 {
			return fmt.Errorf("保留创建顺序只适用于世界计时的周期")
		}
	}
	if v := p.BeforePlayer; v != nil {
		if !objectFrameInput(*v, 0) || v.Const != nil && *v.Const > 1 {
			return fmt.Errorf("角色行动前触发应为开关")
		}
		if p.Clock != nil && v.Const != nil && *v.Const == 1 {
			return fmt.Errorf("角色行动前触发只适用于世界计时的周期")
		}
	}
	if p.Parallel != nil {
		if !objectFrameInput(*p.Parallel, 0) || p.Parallel.Const != nil && *p.Parallel.Const > 1 {
			return fmt.Errorf("并行计时应为开关")
		}
	}
	if p.Host != "" && (!objectKey(p.Host) || p.Host == key) {
		return fmt.Errorf("周期不能依附自身，请使用另一个对象槽")
	}
	if !objectFrameInput(p.Count, 0) || len(p.Series) > 63 {
		return fmt.Errorf("次数上限应为 0 至 36000 的整数，间隔序列最多 64 项")
	}
	for _, v := range p.Series {
		if !objectFrameInput(v, 1) {
			return fmt.Errorf("间隔序列应为正整数")
		}
	}
	return nil
}

func (x *livingObject) kind() string {
	switch {
	case x == nil:
		return ""
	case x.releaseGate != nil:
		return "gate"
	case x.cycle != nil:
		return "cycle"
	case x.field != nil:
		return "field"
	case x.group != "":
		return "realm"
	default:
		return "summon"
	}
}
func (x *livingObject) deadline() int {
	due := x.until
	for parent := x.parent; parent != nil; parent = parent.parent {
		due = min(due, parent.until)
	}
	return due
}
func (x *livingObject) recurring() bool { return x.cycle != nil || len(x.pulse) > 0 }
func (x *livingObject) lastPulse() bool {
	return x.cycle != nil && x.cycle.limit > 0 && x.ticks >= x.cycle.limit
}

// The formula sees the incremented trigger count. A retime on the pulse
// arm can override this one deadline without changing the interval series.
func (x *livingObject) cyclePulse() {
	o := x.graph
	command := x.cycle.nextNormal
	x.cycle.nextNormal = nil // The pulse consumes the reservation, even if its branch never strikes.
	x.ticks++
	defer x.trace("pulse", 0, 0)()
	x.enter(x.restore, func() {
		if !x.lastPulse() {
			values := x.cycle.intervals
			d := o.eval(values[(x.ticks-1)%len(values)])
			if !validObjectFrame(d, 1) {
				bus(o.c).fail("节点 %s 第 %d 次触发的间隔应为 1 至 %d 的整数", x.node, x.ticks, maxActionFrames)
				return
			}
			x.every = int(d)
			x.next = o.c.F + x.every
		}
		if command != nil {
			defer o.deliverNormal(command)()
		}
		o.actions(x.pulse, o.src)
	})
	if o.c.GraphErr != nil {
		x.cancelClock()
		return
	}
	if x.alive() && x.lastPulse() {
		x.close("completed")
	}
}

func (o *abilityOverride) startCycle(a CharAction, src int, old *livingObject, mode string) {
	p := a.Spawn
	plan := p.Cycle
	keepOrder := false
	if plan.KeepOrder != nil {
		v := o.eval(*plan.KeepOrder)
		if v != 0 && v != 1 || v == 1 && plan.Clock != nil {
			bus(o.c).fail("节点 %s 的保留创建顺序应为 0 或 1，开启时不能指定计时对象", a.Node)
			return
		}
		keepOrder = v == 1
	}
	beforePlayer := false
	if plan.BeforePlayer != nil {
		v := o.eval(*plan.BeforePlayer)
		if v != 0 && v != 1 || v == 1 && plan.Clock != nil {
			bus(o.c).fail("节点 %s 的角色行动前触发应为 0 或 1，开启时不能指定计时对象", a.Node)
			return
		}
		beforePlayer = v == 1
	}
	var clock *character.CharWrapper
	var target *enemy.Enemy
	if plan.Clock != nil {
		for _, item := range o.port.selectObjects(plan.Clock) {
			if item.h != nil {
				clock = item.h
				target = nil // Preserve the first-character choice in mixed selections.
				break
			}
			if target == nil {
				if t, ok := item.t.(*enemy.Enemy); ok && t.IsAlive() {
					target = t
				}
			}
		}
		if clock == nil && target == nil {
			if t := o.tape(); t != nil {
				t.Put(o.at(a.Addr, "skip", "计时集合内没有可用角色或敌人"))
			}
			return
		}
	}
	var host *livingObject
	if plan.Host != "" {
		host = o.lookupObject(plan.Host)
		if !host.alive() || o.world().slots[host.slot] != host {
			if t := o.tape(); t != nil {
				t.Put(o.at(a.Addr, "skip", "依附对象不存在"))
			}
			return
		}
		depth := 0
		for x := host; x != nil; x = x.parent {
			depth++
			if x == old || depth >= 32 {
				bus(o.c).fail("节点 %s 不能替换自身依附链中的对象或嵌套超过 32 层", a.Node)
				return
			}
		}
	}
	perCast := plan.Cast != nil && o.eval(*plan.Cast) != 0
	if perCast && (o.vars["casting"] == 0 || o.finishing) {
		if t := o.tape(); t != nil {
			t.Put(o.at(a.Addr, "skip", "当前没有进行中的动作"))
		}
		return
	}
	d, first, limit := o.eval(a.Amount), o.eval(p.First), o.eval(plan.Count)
	if !validObjectFrame(d, 0) || !validObjectFrame(first, 0) || !validObjectFrame(limit, 0) {
		bus(o.c).fail("节点 %s 的持续帧、首次延迟、次数上限应为 0 至 %d 的整数", a.Node, maxActionFrames)
		return
	}
	if d == 0 && host == nil && limit == 0 && !perCast {
		bus(o.c).fail("节点 %s 独立周期须设置持续帧或次数上限，或依附对象和动作", a.Node)
		return
	}
	duration := int(d)
	if duration == 0 {
		duration = math.MaxInt32 - o.c.F
	}
	if old != nil {
		if old.cycle == nil {
			bus(o.c).fail("节点 %s 的周期槽已被其他类型对象占用", a.Node)
			return
		}
		if mode == "refresh" && old.parent == host && (old.cycle.series != nil) == keepOrder && old.cycle.beforePlayer == beforePlayer && old.cycle.castBound == perCast && old.cycle.owner == clock && old.cycle.target == target {
			old.renew(duration)
			return
		}
		old.close("replaced")
		if o.settleSlot(o.objectSlot(a.Key)) != nil || o.c.GraphErr != nil || host != nil && !host.alive() {
			return
		}
	}
	x := o.createInstance(a.Key, p.Name, "", a.Node, a.Addr, src, duration, mode == "parallel")
	if x == nil {
		return
	}
	if target != nil {
		o.watchEnemyClocks()
	}
	x.cycle = &cycleState{beforePlayer: beforePlayer, owner: clock, target: target, intervals: append([]Expr{p.Interval}, plan.Series...), limit: int(limit), castBound: perCast}
	if keepOrder {
		q := o.c.Tasks
		if beforePlayer {
			q = o.c.SummonTasks()
		}
		x.cycle.series = q.ReserveSeries()
	}
	if host != nil {
		x.parent = host
		host.children = append(host.children, x)
	}
	if perCast {
		o.castCycles = append(o.castCycles, x)
	}
	x.next = o.c.F + int(first)
	x.pulse = a.Then
	x.end = a.Else
	defer x.trace("cycle", 0, x.visibleLife())()
	// Actions can start after the frame task heap has already run. Do not
	// turn a zero delay into one frame or run before the continuation.
	if first == 0 && o.actionDepth > 0 {
		o.immediateCycles = append(o.immediateCycles, x)
	} else {
		x.arm()
	}
}
func (x *livingObject) visibleLife() int {
	if d := x.deadline(); d != math.MaxInt32 {
		return max(0, d-x.graph.c.F)
	}
	return 0
}
func (x *livingObject) cancelClock() {
	x.cancelPulse()
	if x.cancel != nil {
		x.cancel()
		x.cancel = nil
	}
}
func (o *abilityOverride) detachCycle(x *livingObject) {
	if i := slices.Index(o.castCycles, x); i >= 0 {
		o.castCycles = slices.Delete(o.castCycles, i, i+1)
	}
}
func (o *abilityOverride) closeCycles() {
	for _, x := range slices.Clone(o.castCycles) {
		x.close("actionEnd")
	}
}

// Finish the outermost synchronous execution chain before its zero-delay
// pulses. Inner pulses append to this FIFO instead of recursively firing.
func (o *abilityOverride) endBatch() {
	if o.actionDepth == 1 && len(o.immediateCycles) > 0 {
		for i := 0; i < len(o.immediateCycles) && o.c.GraphErr == nil; i++ {
			x := o.immediateCycles[i]
			if i >= 1024 {
				bus(o.c).fail("同一执行链启动的零延迟周期过多，请检查 %s", x.node)
				break
			}
			if !x.alive() || x.next > o.c.F || o.world().slots[x.slot] != x {
				continue
			}
			x.cancelClock()
			x.wake()
		}
		clear(o.immediateCycles)
		o.immediateCycles = o.immediateCycles[:0]
	}
	o.actionDepth--
}

// Keep the lifetime in the world queue. Only the pulses move to the selected
// member's or enemy's queue. Refreshing the lifetime must not restart the next interval.
func (x *livingObject) nextPulse() int {
	if x.cycle != nil && x.cycle.due != nil {
		return x.cycle.due()
	}
	return x.next
}
func (x *livingObject) cancelPulse() {
	if c := x.cycle; c != nil && c.cancel != nil {
		c.cancel()
		c.cancel, c.due = nil, nil
	}
}
func (x *livingObject) armPulse() {
	c := x.cycle
	if c.cancel != nil {
		return
	}
	var schedule func(func(), int) (func() bool, func() int)
	if c.target != nil {
		schedule = c.target.TrackEnemyTask
	} else {
		schedule = c.owner.TrackCharTask
	}
	c.cancel, c.due = schedule(func() {
		c.cancel, c.due = nil, nil
		if x.cancel != nil {
			x.cancel()
			x.cancel = nil
		}
		x.next = x.graph.c.F
		x.wake()
	}, max(0, x.next-x.graph.c.F))
}

// An enemy no longer processes local jobs once removed. Unlink its timers
// immediately, in creation order, including cycles without a world lifetime.
func (o *abilityOverride) watchEnemyClocks() {
	w := o.world()
	if w.watchEnemyClocks {
		return
	}
	w.watchEnemyClocks = true
	o.c.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		if len(args) == 0 {
			return
		}
		target, ok := args[0].(*enemy.Enemy)
		if !ok || target == nil {
			return
		}
		var lost []*livingObject
		for _, x := range w.slots {
			if x.cycle != nil && x.cycle.target == target {
				lost = append(lost, x)
			}
		}
		slices.SortFunc(lost, func(a, b *livingObject) int { return a.instance - b.instance })
		for _, x := range lost {
			x.close("lost")
		}
	}, "bp.enemy.clock")
}
