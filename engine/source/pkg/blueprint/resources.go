package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"maps"
	"slices"
)

// A resource write is committed before observers are called. Publish changes
// iteratively: a listener can spend or restore a resource without recursive
// dispatch. A wait is identified by (cast, source node), never by its expiry.
type resourceEvent struct {
	owner    *abilityOverride
	key      string
	from, to float64
	normal   *normalCommand
}
type resourceBus struct {
	graphs     []*abilityOverride
	queue      []resourceEvent
	waiting    []*resourceRequest
	publishing bool
}
type resourceRequest struct {
	owner   *abilityOverride
	src     int
	a       CharAction
	waitID  int
	object  *livingObject
	job     *objectJob
	restore func() func()
}

func (o *abilityOverride) changed(k string, from, to float64) {
	b := o.bus
	if b == nil || from == to {
		return
	}
	if len(b.queue) >= 256 {
		if o.c != nil {
			bus(o.c).fail("资源变化超过 256 次，检查 %s 的变化监听和写入环路", k)
		}
		return
	}
	b.queue = append(b.queue, resourceEvent{owner: o, key: k, from: from, to: to, normal: o.normalForWrite()})
	if b.publishing {
		return
	}
	b.publishing = true
	defer func() { b.publishing = false; b.queue = nil }()
	for i := 0; i < len(b.queue); i++ {
		e := &b.queue[i]
		e.owner.port.emit("resource", e.key, object{h: e.owner.owner}, map[string]float64{"previous": float64(e.from), "current": float64(e.to), "amount": float64(e.to - e.from)})
		if e.owner.c != nil && e.owner.c.Log != nil {
			e.owner.c.Log.NewEvent("资源变化 · "+e.key, glog.LogDebugEvent, e.owner.owner.Index()).Write("before", e.from).Write("after", e.to).Write("ability", e.owner.ability)
		}
		for _, g := range b.graphs {
			if !e.visible(g) {
				continue
			}
			for _, r := range g.spec.Rules {
				if r.Event != "change" || r.Key != e.key {
					continue
				}
				prev, volley := g.change, g.normal.volley
				g.change, g.normal.volley = e, nil
				if g.conds(r.While) {
					g.fromRule(r, g.src)
				}
				g.change, g.normal.volley = prev, volley
			}
		}
		if e.to <= e.from {
			continue
		}
		// Snapshot for FIFO order even when success branches start new requests.
		for _, w := range append([]*resourceRequest(nil), b.waiting...) {
			if (w.a.Var == e.key || w.a.Second == e.key) && e.visible(w.owner) && w.valid() {
				if w.object != nil {
					w.object.enter(w.restore, func() { w.take() })
				} else {
					w.take()
				}
			}
		}
	}
}
func (e *resourceEvent) visible(g *abilityOverride) bool {
	return g == e.owner || g.shared[e.key] != nil && g.shared[e.key] == e.owner.shared[e.key]
}
func (w *resourceRequest) valid() bool {
	if x := w.object; x != nil {
		return x.alive() && x.waiting[w.a.Node] == w
	}
	return w.src == w.owner.src && w.owner.waiting[w.a.Node] == w && !w.owner.finishing
}
func (w *resourceRequest) remove() {
	o := w.owner
	pending := o.waiting
	if w.object != nil {
		pending = w.object.waiting
	}
	if pending[w.a.Node] != w {
		return
	}
	delete(pending, w.a.Node)
	if w.object != nil {
		w.object.cancelJob(w.job)
	}
	if b := o.bus; b != nil {
		for i, t := range b.waiting {
			if t == w {
				b.waiting = append(b.waiting[:i], b.waiting[i+1:]...)
				break
			}
		}
	}
}
func (w *resourceRequest) take() bool {
	o := w.owner
	if t := o.tape(); t != nil {
		defer o.entered(w.a, "exec")()
	}
	k := w.a.Var
	if o.number(k) < float64(w.a.Value) {
		k = w.a.Second
	}
	if k == "" || o.number(k) < float64(w.a.Value) {
		o.resourceLine(w, "insufficient", w.a.Var)
		return false
	}
	w.remove()
	if w.object == nil {
		if o.consumed == nil {
			o.consumed = map[string]bool{}
		}
		o.consumed[w.a.Node] = true
	}
	o.resourceLine(w, "consume", k)
	before := o.number(k)
	o.storeNumber(k, -float64(w.a.Value), true)
	prev := o.change
	o.change = &resourceEvent{owner: o, key: k, from: before, to: before - float64(w.a.Value)}
	src := w.src
	if w.object != nil {
		src = o.src
	}
	o.actions(w.a.Then, src)
	o.change = prev
	return true
}
func (o *abilityOverride) cancelWaiting() {
	if o.tape() != nil {
		for _, id := range slices.Sorted(maps.Keys(o.waiting)) {
			w := o.waiting[id]
			o.resourceLine(w, "cancel", w.a.Var)
		}
	}
	for _, w := range o.waiting {
		w.remove()
	}
}
func (o *abilityOverride) consume(a CharAction, src int) {
	if x := o.contextObject; x != nil {
		x.consume(a)
		return
	}
	if o.finishing || o.src != src || o.consumed[a.Node] || o.waiting[a.Node] != nil {
		return
	}
	w := &resourceRequest{owner: o, src: src, a: a}
	if w.take() {
		return
	}
	if a.Delay == 0 || o.bus == nil || o.vars["casting"] == 0 {
		o.actions(a.Else, src)
		return
	}
	if o.waiting == nil {
		o.waiting = map[string]*resourceRequest{}
	}
	o.resourceLine(w, "waiting", a.Var)
	o.waiting[a.Node] = w
	o.bus.waiting = append(o.bus.waiting, w)
	o.c.Tasks.Add(func() {
		if !w.valid() {
			return
		}
		if w.take() {
			return
		}
		o.resourceLine(w, "timeout", a.Var)
		w.remove()
		o.actions(a.Else, src)
	}, a.Delay)
}

// Object pulses are independent resource requests. They may outlive the
// creating action, but never outlive the object. A waiting node is unique per
// instance, so subsequent pulses do not accumulate duplicate reservations.
func (x *livingObject) consume(a CharAction) {
	o := x.graph
	if x.waiting[a.Node] != nil {
		return
	}
	w := &resourceRequest{owner: o, src: x.cast, a: a, object: x, restore: o.port.capture()}
	if w.take() {
		return
	}
	if a.Delay == 0 || o.bus == nil || !x.alive() {
		o.actions(a.Else, o.src)
		return
	}
	if x.waiting == nil {
		x.waiting = map[string]*resourceRequest{}
	}
	o.resourceLine(w, "waiting", a.Var)
	x.waiting[a.Node] = w
	o.bus.waiting = append(o.bus.waiting, w)
	w.job = x.after(a.Delay, func() {
		if !w.valid() || w.take() {
			return
		}
		o.resourceLine(w, "timeout", a.Var)
		w.remove()
		o.actions(a.Else, o.src)
	})
}
func (x *livingObject) cancelRequests() {
	if len(x.waiting) == 0 {
		return
	}
	o := x.graph
	prev := o.contextObject
	o.contextObject = x
	defer func() { o.contextObject = prev }()
	for _, id := range slices.Sorted(maps.Keys(x.waiting)) {
		w := x.waiting[id]
		o.resourceLine(w, "cancel", w.a.Var)
		w.remove()
	}
}
