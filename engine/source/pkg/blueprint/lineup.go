package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

// The selector is sampled once on execution, including the previous/next
// member lookup. The team manager rechecks admission at request and arrival.
type SwapSpec struct {
	Targets           *Objects
	Delay, Wait       int
	Force             bool
	Arrived, Canceled []CharAction
}

type EntryGateSpec struct {
	Targets *Objects
	Host    string
}

func (a *CharAction) checkSwap() error {
	x := a.Swap
	if x == nil || a.Node == "" || a.Delay != 0 || x.Delay < 0 || x.Delay > maxActionFrames || x.Wait < 0 || x.Wait > maxActionFrames {
		return fmt.Errorf("换人请求需要有效的触发帧与等待上限")
	}
	if err := x.Targets.check(0); err != nil {
		return err
	}
	return checkStrikeInputs(a.Inputs, map[string]strikeBound{"caller": {-2147483647, 2147483647, true}, "delay": {0, maxActionFrames, true}, "wait": {0, maxActionFrames, true}, "force": {0, 1, true}})
}

func swapArgs(n player.SwapNotice) map[string]float64 {
	return map[string]float64{"request": float64(n.ID), "reason": float64(n.Reason), "from": float64(n.From + 1), "to": float64(n.To + 1), "caller": float64(n.Source + 1)}
}

func (o *abilityOverride) requestSwap(a CharAction, src int) {
	p := o.port
	opt := a.Swap
	v := sampledInputs{p: p, node: a.Node, inputs: a.Inputs}
	q := player.SwapRequest{Source: o.owner.Index(), To: -1, At: o.c.F + v.integer("delay", opt.Delay, 0, maxActionFrames),
		Wait: v.integer("wait", opt.Wait, 0, maxActionFrames), Force: v.flag("force", opt.Force)}
	if v.bad {
		return
	}
	members := p.selectObjects(opt.Targets)
	validCaller := true
	if source, wired := a.Inputs["caller"]; wired {
		q.Source = -1
		if h := p.bus.object(o.eval(source)).h; h != nil {
			q.Source = h.Index()
		} else {
			validCaller = false
		}
	}
	if validCaller && len(members) == 1 && members[0].h != nil {
		q.To = members[0].h.Index()
	}
	restore, inputs := p.capture(), o.inputs
	parent := 0
	if t := o.tape(); t != nil {
		parent = t.Current().Seq
	}
	q.Result = func(n player.SwapNotice) {
		if p.closed || o.c.GraphErr != nil {
			return
		}
		defer restore()()
		old := o.inputs
		o.inputs = inputs
		defer func() { o.inputs = old }()
		p.msg = &message{name: "swap." + string(n.Phase), node: a.Node, owner: p.bus.actor(n.Source), source: p.bus.actor(n.From), target: p.bus.actor(n.To), args: swapArgs(n), frame: n.Frame, cast: src}
		arm, port := a.Then, "then"
		switch n.Phase {
		case player.SwapRejected:
			arm, port = a.Else, "else"
		case player.SwapCompleted:
			arm, port = opt.Arrived, "arrived"
		case player.SwapCanceled:
			arm, port = opt.Canceled, "canceled"
		}
		if t := o.tape(); t != nil {
			line := o.at(a.Addr, "swap", n.Reason.String())
			line.State = string(n.Phase)
			line.Node = a.Node
			line.Port = port
			line.Instance = n.ID
			line.Recipient = labtrace.I(n.To)
			line.Owner = labtrace.I(n.From)
			line.Cast = o.castID(src)
			line.Cause = parent
			defer t.Push(line)()
		}
		o.actions(arm, o.src)
	}
	if !o.c.Player.RequestSwap(q) {
		// A request made directly from a swap notification must not publish
		// a nested rejection event or recurse through the same listener.
		if !p.bus.charge(&message{name: "重复换人", node: a.Node}, a.Node) {
			return
		}
		q.Result(player.SwapNotice{Source: q.Source, From: o.c.Player.Active(), To: q.To, Frame: o.c.F, Phase: player.SwapRejected, Reason: player.SwapFeedback})
	}
}

func (o *abilityOverride) startGate(a CharAction, src int, old *livingObject) {
	plan := a.Spawn.Gate
	if old != nil && old.releaseGate == nil {
		bus(o.c).fail("节点 %s 不能用上场限制覆盖其他类型的对象", a.Node)
		return
	}
	var host *livingObject
	if plan.Host != "" {
		host = o.lookupObject(plan.Host)
		if !host.alive() || o.world().slots[host.slot] != host {
			return
		}
		for x, d := host, 0; x != nil; x, d = x.parent, d+1 {
			if x == old || d >= 32 {
				bus(o.c).fail("节点 %s 上场限制依附链冲突", a.Node)
				return
			}
		}
	}
	targets := []int{}
	for _, obj := range o.port.selectObjects(plan.Targets) {
		if obj.h != nil {
			targets = append(targets, obj.h.Index())
		}
	}
	if len(targets) == 0 {
		if t := o.tape(); t != nil {
			t.Put(o.at(a.Addr, "skip", "上场限制未选中队员"))
		}
		return
	}
	d := o.eval(a.Amount)
	if !validObjectFrame(d, 1) {
		bus(o.c).fail("节点 %s 的上场限制持续帧无效", a.Node)
		return
	}
	if old != nil {
		old.close("replaced")
		if o.settleSlot(o.objectSlot(a.Key)) != nil || o.c.GraphErr != nil || host != nil && !host.alive() {
			return
		}
	}
	x := o.createObject(a.Key, a.Spawn.Name, "", a.Node, a.Addr, src, int(d))
	if x == nil {
		return
	}
	if host != nil {
		x.parent = host
		host.children = append(host.children, x)
	}
	x.end = a.Else
	x.releaseGate = o.c.Player.RestrictEntry(o.owner.Index(), x.label, targets, x.deadline)
	// Keep a generation-specific handle in callbacks, including delayed branches.
	before := o.port.gate
	o.port.gate = x
	x.restore = o.port.capture()
	o.port.gate = before
	defer x.trace("entryGate", 0, int(d))()
	x.run(a.Spawn.Created)
	if x.alive() {
		x.arm()
	}
}
