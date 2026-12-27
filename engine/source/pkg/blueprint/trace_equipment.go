package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"maps"
	"slices"
	"strings"
)

func (in *instance) tape() *labtrace.Tape {
	if in == nil || in.c == nil {
		return nil
	}
	return in.c.Trace
}
func (in *instance) at(site origin, kind, key string, x *buffInstance) observation {
	line := observation{Kind: kind, Key: key, Address: site, Actor: in.owner.Index(), Mount: in.spec.ID}
	if site.Asset == "" {
		line.Address = in.spec.Addr
	}
	if in.port != nil {
		line.Mount = in.port.id
		if in.port.owner != nil {
			line.Owner = labtrace.I(in.port.owner.Index())
		}
	}
	if x != nil {
		line.Instance = int(x.serial)
		line.Local = labtrace.I(in.clock(x.def) - x.origin)
		line.Cause = x.traceID
		if site.Asset == "" {
			line.Address = x.def.Addr
		}
	}
	return line
}
func (in *instance) triggered(r Rule, atk *info.AttackEvent) {
	if t := in.tape(); t != nil {
		defer t.Push(in.at(r.Addr, "rule", r.Event, nil))()
	}
	in.actions(r.Do, atk)
}
func (in *instance) entered(a Action) func() {
	line := in.at(a.Addr, "exec", a.Type, nil)
	if a.Operation != nil {
		line.Key = a.Operation.Op
		line.Node = a.Operation.Node
	}
	if a.Delay != 0 {
		line.Value = labtrace.N(a.Delay)
		line.Unit = "frames"
	}
	return in.tape().Push(line)
}
func (in *instance) evaluate(e Expr, x *buffInstance) float64 {
	v := in.evalValue(e, x)
	if t := in.tape(); t != nil && t.Values() && e.Addr.Asset != "" {
		line := in.at(e.Addr, "value", exprKey(e), x)
		line.Value = labtrace.N(v)
		t.Put(line)
	}
	return v
}
func (in *instance) traceEffect(x *buffInstance, i int, kind string, old *float64, v float64, by string) {
	t := in.tape()
	if t == nil || t.Reading {
		return
	}
	slot := x.def.Effects[i]
	line := in.at(slot.Source.Addr, kind, x.def.Key, x)
	line.Slot = slot.ID
	if x.inline != nil {
		binding := x.inline.slots[i]
		line.BindingID, line.Holder, line.Generation = binding.id, binding.group.addr.owner, int(x.serial)
		if sig := slot.Source.Signature; sig != nil {
			line.Definition, line.Scope = sig.Node, sig.Path
			line.Sample, line.SampleFrame = binding.slotSample(), labtrace.I(binding.sampled)
			line.Unit = string(sig.Unit)
		}
	}
	line.Before = old
	line.Value = labtrace.N(v)
	if old != nil || kind == "capture" {
		line.After = labtrace.N(v)
	}
	line.Key = slot.Source.Stat
	for _, export := range in.spec.Exports {
		if !export.Disabled && export.Key == x.def.Key && export.Slot == line.Slot {
			line.Unit = export.Unit
			break
		}
	}
	if line.Key == "" {
		line.Key = x.def.Key
	}
	if o := slot.Source.Provide; o != nil {
		line.Port = o.Port
		line.Key = o.Port
		line.Provider = in.spec.Name
		line.Unit = string(o.Unit)
	}
	if kind == "effect" {
		line.Note = fmt.Sprintf("创建 F%d · 已持续 %d 帧 · 生效值", x.born, in.clock(x.def)-x.origin)
	}
	if by != "" {
		line.Note = "写入方 " + by
	}
	t.Put(line)
}
func (in *instance) traceGrant(x *buffInstance) {
	t := in.tape()
	line := in.at(x.def.Addr, "grant", x.def.Key, x)
	line.Value = labtrace.N(x.def.Duration)
	line.Unit = "frames"
	policy := map[string]string{"replace": "覆盖", "refresh": "刷新", "independent": "独立计时", "append": "独立追加"}[x.def.Policy]
	if policy == "" {
		policy = x.def.Policy
	}
	line.Note = fmt.Sprintf("上限 %d · %s", x.def.Limit, policy)
	if x.def.RefreshOnAdd {
		line.Note += " · 加层时刷新全部到期帧"
	}
	if x.until < 0 {
		line.Note += " · 常驻"
		line.Value = nil
	}
	x.traceID = t.Put(line)
	for i, v := range x.initial {
		in.traceEffect(x, i, "capture", nil, v, "")
	}
	if x.until < 0 {
		return
	}
	// Observe expiration on the real clock, without injecting a task into
	// either the character queue or the global combat heap.
	t.Watch(func() bool {
		if x.dead || x.traceEnded {
			return true
		}
		if x.alive(in) {
			return false
		}
		in.traceDrop(x, "expire")
		return true
	})
}
func (in *instance) traceDrop(x *buffInstance, op string) {
	if x.traceEnded {
		return
	}
	x.traceEnded = true
	// Expiration is observed before lazy cleanup. Record the end of each
	// live binding here without changing combat state or duplicating it later.
	end := func(s *bindingSet) {
		if s == nil || s.ended {
			return
		}
		for _, v := range s.slots {
			if !v.revoked {
				v.trace(op, 0)
			}
		}
	}
	end(x.inline)
	for _, s := range x.dependents {
		end(s)
	}
	line := in.at(x.def.Addr, op, x.def.Key, x)
	line.Note = fmt.Sprintf("创建 F%d · 已持续 %d 帧", x.born, in.clock(x.def)-x.origin)
	in.tape().Put(line)
}
func (in *instance) traceRefresh(x *buffInstance, before int) {
	if t := in.tape(); t != nil {
		line := in.at(x.def.Addr, "refresh", x.def.Key, x)
		line.Before = labtrace.N(before)
		line.After = labtrace.N(x.until)
		line.Unit = "frame"
		line.Note = "变更到期时刻，按此实例的计时方式计算"
		t.Put(line)
	}
}
func (in *instance) traceStack(id, reason string, old int) {
	if t := in.tape(); t != nil {
		line := in.at(t.Current().Address, "stack", id, nil)
		line.Before = labtrace.N(old)
		line.After = labtrace.N(in.stackCount(id))
		line.Note = reason
		t.Put(line)
	}
}
func (p *endpoint) watchSet(s *Objects, q object, reason string) {
	t := p.bus.c.Trace
	if t == nil || t.Reading {
		return
	}
	line := observation{Kind: "filter", Address: s.Addr, Key: s.Group, Actor: p.owner.Index(), Mount: p.id, Note: reason}
	if q.h != nil {
		line.Owner = labtrace.I(q.h.Index())
	}
	if q.t != nil {
		line.Target = labtrace.I(int(q.t.Key()))
	}
	if reason == "" {
		line.State = "kept"
	} else {
		line.State = "rejected"
	}
	t.Put(line)
}
func (p *endpoint) shareTrace(b *Binding, field string, value float64, ok bool, x *buffInstance) {
	t := p.bus.c.Trace
	if t == nil || t.Reading {
		return
	}
	line := observation{Kind: "access", Actor: p.owner.Index(), Key: b.Name, Mount: p.id, Slot: b.Slot, Provider: b.Host, Unit: b.Unit, Port: field, Value: labtrace.N(value)}
	if x != nil {
		line.Instance = int(x.serial)
		line.Cause = x.traceID
		if i := x.def.slot(b.Slot); i >= 0 && x.inline != nil {
			v := x.inline.slots[i]
			line.BindingID, line.Holder, line.Generation = v.id, v.group.addr.owner, int(x.serial)
			if sig := v.slot.Source.Signature; sig != nil {
				line.Definition = sig.Node
			}
		}
	}
	// The export unit describes its payload, not its attribute handle,
	// instance count or elapsed duration.
	switch field {
	case "attribute":
		line.Unit = "attribute"
		if x != nil && value > 0 {
			line.State = x.def.Effects[x.def.slot(b.Slot)].Source.Stat
		}
	case "effectKind", "count", "id", "receiver", "serial", "unit", "step", "side", "priority", "available", "spent", "remaining", "lastHit", "lastTarget":
		line.Unit = "integer"
	case "exists", "canRead":
		line.Unit = "boolean"
	case "age", "duration", "left", "sampleFrame", "lastFrame", "born":
		line.Unit = "frames"
	}
	if !ok {
		line.State = "missing"
		line.Note = "未找到匹配的公开实例、槽位或权限"
	}
	t.Put(line)
}
func objectTitle(q object) string {
	if q.h != nil {
		return fmt.Sprintf("队员 %d", q.h.Index()+1)
	}
	if q.t != nil {
		return fmt.Sprintf("目标 %d", q.t.Key())
	}
	if q.u != nil {
		return fmt.Sprintf("岩造物 %d · %s", q.u.serial, q.u.unit.Type())
	}
	return "无"
}
func (b *signalBus) tracePublish(m *message, scope string) {
	t := b.c.Trace
	e := observation{Actor: -1, Kind: "publish", Key: m.name, Node: m.node, Signal: m.id, State: scope}
	if m.pub != nil {
		e.Actor = m.pub.owner.Index()
		e.Mount = m.pub.id
		e.Address = t.Current().Address
		if m.node == m.pub.id {
			e.Node = ""
		}
	} else if m.source.h != nil {
		e.Actor = m.source.h.Index()
	}
	if m.target.t != nil {
		e.Target = labtrace.I(int(m.target.t.Key()))
	}
	if m.owner.h != nil {
		e.Owner = labtrace.I(m.owner.h.Index())
	}
	if m.parent != 0 && b.current != nil {
		e.Cause = b.current.traceID
	}
	if m.pub != nil && m.site.Asset != "" {
		e.Address = m.site
	}
	e.Note = fmt.Sprintf("%s → %s", objectTitle(m.source), objectTitle(m.target))
	if strings.TrimSpace(m.key) != "" {
		e.Note += " · " + m.key
	}
	if len(b.byEvent[m.name]) == 0 {
		e.Note += " · 没有监听此事件的节点"
	}
	end := t.Push(e)
	m.traceID = t.ID()
	for _, key := range slices.Sorted(maps.Keys(m.args)) {
		f := e
		f.Kind = "field"
		f.Note = ""
		f.Port = key
		f.Value = labtrace.N(m.args[key])
		f.Cause = 0
		t.Put(f)
	}
	end()
}
func (s *subscription) receipt(m *message, reason string) observation {
	line := observation{Kind: "receive", Key: m.name, Address: s.l.Addr, Actor: s.p.owner.Index(), Node: s.l.Node, Mount: s.p.id, Signal: m.id, Parent: m.traceID}
	if m.target.t != nil {
		line.Target = labtrace.I(int(m.target.t.Key()))
	}
	if reason != "" {
		line.Kind = "skip"
		line.Note = reason
	}
	return line
}

func (v *liveModifier) trace(state string, value float64) {
	v.traceReason(state, value, "")
}
func (v *liveModifier) traceReason(state string, value float64, note string) {
	g := v.group
	h := g.host
	t := h.tape()
	if t == nil || t.Reading {
		return
	}
	m := v.slot.Source
	line := h.at(m.Addr, "modifier", g.addr.key, g.state)
	line.Note = note
	line.BindingID, line.State, line.Slot = v.id, state, v.slot.ID
	line.Holder, line.Generation = g.addr.owner, g.addr.generation
	line.Sample = v.slotSample()
	line.Priority = v.priority
	if g.run != nil {
		line.Strike = g.run.id
	}
	if g.hit != nil {
		line.Contact = g.hit.id
	}
	if q := g.addr.target; q.h != nil {
		line.Recipient = labtrace.I(q.h.Index())
	} else if q.t != nil {
		line.Target = labtrace.I(int(q.t.Key()))
	}
	line.Unit = string(v.portUnit())
	line.Provider = h.spec.Name
	line.Port = m.Stat
	if m.Signature != nil {
		line.Definition = m.Signature.Node
		line.Scope = m.Signature.Path
		line.Port = m.Signature.Step
		if m.Signature.Alias != "" {
			line.Port = m.Signature.Alias
		} else if m.Signature.Step == rules.StepPanel || m.Signature.Step == rules.StepAttack || m.Signature.Step == rules.StepContributor {
			line.Port += "." + m.Stat
		}
	}
	if m.Provide != nil {
		line.Port = m.Provide.Port
	}
	if state == "bind" || state == "write" || state == "sample" {
		line.Value = labtrace.N(value)
		line.SampleFrame = labtrace.I(v.sampled)
	}
	t.Put(line)
}
