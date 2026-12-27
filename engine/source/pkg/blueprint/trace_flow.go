package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"maps"
	"slices"
	"strings"
)

type observation = labtrace.Entry

func number(n float64) *float64 { return labtrace.N(n) }
func traceInt(x int) *int       { return &x }
func traceBool(x bool) *float64 { return labtrace.B(x) }
func (o *abilityOverride) tape() *labtrace.Tape {
	if o == nil || o.c == nil {
		return nil
	}
	return o.c.Trace
}
func (o *abilityOverride) castID(src int) string {
	return fmt.Sprintf("%d/%s#%d", o.owner.Index(), o.ability, src)
}
func (o *abilityOverride) at(site origin, kind, key string) observation {
	t := o.tape()
	ctx := t.Current()
	who := o.owner.Index()
	line := observation{Address: site, Kind: kind, Key: key, Actor: who, Cast: o.castID(o.src)}
	if o.gearMount() != nil {
		line.Mount = o.port.id
	}
	if site.Asset == "" && o.spec != nil {
		line.Address = o.spec.Addr
	}
	if o.src == 0 {
		line.Cast = ""
	}
	if x := o.contextObject; x != nil {
		line.Cast = o.castID(x.cast)
		line.Local = labtrace.I(o.c.F - x.born)
		line.Mount = x.mountPath()
		line.Instance = x.instance
		line.Slot = x.slot.key
		return line
	}
	if ctx.Asset == line.Asset && ctx.Actor == who && ctx.Cast != "" && (ctx.Block != "" || ctx.Kind == "schedule" || ctx.Kind == "exec" || ctx.Kind == "rule") {
		line.Cast = ctx.Cast
		line.Local = ctx.Local
	} else if o.clock != nil && o.clock.src == o.src {
		line.Local = labtrace.I(o.clock.cursor)
	} else if o.tl != nil && o.tl.src == o.src && o.tl.inEvent {
		line.Local = labtrace.I(o.tl.cursor)
	} else if o.vars["casting"] != 0 {
		line.Local = labtrace.I(o.c.F - o.traceStart)
	}
	return line
}
func (o *abilityOverride) timelineEvent(e TimelineEventSpec, src int, local int) {
	if t := o.tape(); t != nil {
		line := o.at(e.Addr, "timeline", e.Name)
		line.Block = e.ID
		line.Track = e.Track
		line.Group = e.Group
		line.State = e.Phase
		line.Local = labtrace.I(local)
		line.Value = labtrace.N(e.Frame)
		line.Unit = "frame"
		line.Cast = o.castID(src)
		if e.World {
			line.Note = "起手时加入战斗帧队列，使用本次施放的输入"
		} else if e.Owner {
			line.Note = "绑定角色的任务，使用发起时捕获的输入"
		}
		defer t.Push(line)()
	}
	if e.Owner || e.World {
		o.actions(e.Actions, o.src)
	} else {
		o.actions(e.Actions, src)
	}
}
func (o *abilityOverride) fromRule(rule CharRule, src int) {
	if t := o.tape(); t != nil {
		line := o.at(rule.Addr, "rule", rule.Event)
		if line.Key == "" {
			line.Key = "start"
			if rule.Global {
				line.Key = "global"
			}
		}
		defer t.Push(line)()
	}
	o.actions(rule.Do, src)
}

// Record the value already sampled by the action. Evaluating its expression
// again would consume a second sample on random inputs.
func (o *abilityOverride) traceInput(a CharAction, port, title, unit string, v float64) {
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "input", title)
		line.Node, line.Port, line.Unit, line.Value = a.Node, port, unit, number(v)
		t.Put(line)
	}
}
func (o *abilityOverride) entered(a CharAction, kind string) func() {
	line := o.at(a.Addr, kind, a.Type)
	if a.Command != nil {
		line.Key = a.Command.Op
	}
	if a.Type == "grant" {
		line.Port = "in"
	}
	if a.Type == "shared" && a.Operation != nil {
		line.Key = a.Operation.Op
	}
	if a.Node != "" {
		line.Node = a.Node
	}
	if a.Delay > 0 {
		line.Value = labtrace.N(a.Delay)
		line.Unit = "frames"
	}
	return o.tape().Push(line)
}
func (o *abilityOverride) recordWrite(key string, old, next int, site origin, reason string) {
	o.recordNumber(key, float64(old), float64(next), site, reason)
}
func (o *abilityOverride) recordNumber(key string, old, next float64, site origin, reason string) {
	t := o.tape()
	if t == nil {
		return
	}
	if site.Asset == "" {
		site = t.Current().Address
	}
	line := o.at(site, "write", key)
	line.Before = labtrace.N(old)
	line.After = labtrace.N(next)
	line.Value = labtrace.N(next - old)
	line.Note = reason
	if reason == "施放重置" || reason == "施放开始" {
		line.Local = traceInt(0)
		line.Cast = o.castID(o.src)
	}
	if reason == "施放结束" && line.Local == nil {
		line.Local = traceInt(o.c.F - o.traceStart)
	}
	if cell := o.shared[key]; cell != nil && !cell.private {
		line.State = "shared"
	}
	if key == "decode" || strings.HasSuffix(key, "×10") {
		line.Unit = "tenth"
	}
	t.Put(line)
}
func (o *abilityOverride) localWrite(key string, next int, site origin, reason string) {
	old := o.vars[key]
	o.vars[key] = next
	if t := o.tape(); t != nil {
		o.recordWrite(key, old, next, site, reason)
	}
}
func exprKey(e Expr) string {
	switch {
	case e.Stack != "":
		return e.Stack
	case e.Query != "":
		if e.Key != "" {
			return e.Key
		}
		return e.Query
	case e.Op != "":
		return e.Op
	case e.Const != nil:
		return "常量"
	case e.Local != "":
		return e.Local
	case e.Source != nil:
		s := e.Source
		if s.Op == "field" || s.Op == "event" {
			if s.Stat != "" {
				return s.Stat
			}
			if s.Field != "" {
				return s.Field
			}
		}
		return s.Op
	case e.Lookup != nil:
		return e.Lookup.Field
	case e.IfConsAtLeast != nil:
		return "命之座"
	case e.IfActive != nil:
		return "在场判定"
	case len(e.Add) > 0:
		return "加法"
	case len(e.Mul) > 0:
		return "乘法"
	case len(e.Talent) > 0:
		return "天赋倍率"
	}
	return "数值"
}
func (o *abilityOverride) eval(e Expr) float64 {
	var v float64
	valid := true
	if strings.HasPrefix(e.Query, "attack.") {
		v, valid = o.strikeValue(e)
	} else {
		v = o.evalValue(e)
	}
	if t := o.tape(); t != nil && t.Values() && e.Addr.Asset != "" {
		line := o.at(e.Addr, "value", exprKey(e))
		if strings.HasPrefix(e.Query, "attack.") {
			line.Key = e.Query
			line.Port = strings.TrimPrefix(e.Query, "attack.")
			if !valid {
				line.State = "unavailable"
				line.Note = "当前阶段尚无该值"
				t.Put(line)
				return v
			}
		}
		if strings.HasPrefix(e.Query, "object.") {
			line.Key = e.Query
			line.Slot = e.Key
			line.Port = strings.TrimPrefix(e.Query, "object.")
			switch line.Port {
			case "alive", "expired", "dismissed", "replaced", "lost", "completed", "actionEnd":
				line.Unit = "boolean"
			case "born":
				line.Unit = "frame"
			case "duration", "remaining", "elapsed", "interval", "next":
				line.Unit = "frames"
			case "ticks", "limit":
				line.Unit = "count"
			}
			if x := o.world().slots[o.objectSlot(e.Key)]; x.alive() && o.contextObject == nil {
				line.Mount = x.mountPath()
				line.Instance = x.instance
				line.Cause = x.originSeq
			}
		}
		line.Value = labtrace.N(v)
		t.Put(line)
	}
	return v
}
func (o *abilityOverride) resourceLine(w *resourceRequest, phase, key string) {
	if t := o.tape(); t != nil {
		line := o.at(w.a.Addr, "resource", key)
		line.Cause = w.waitID
		line.State = phase
		line.Node = w.a.Node
		line.Cast = o.castID(w.src)
		line.Value = labtrace.N(w.a.Value)
		line.Note = fmt.Sprintf("主资源 %s，备用资源 %s，等待上限 %d 帧", w.a.Var, w.a.Second, w.a.Delay)
		id := t.Put(line)
		if phase == "waiting" {
			w.waitID = id
		}
	}
}

func (o *abilityOverride) castInputs(params map[string]int) {
	o.traceStart = o.c.F
	if !o.tape().Values() {
		return
	}
	for _, k := range slices.Sorted(maps.Keys(params)) {
		o.tape().Put(observation{Actor: o.owner.Index(), Address: o.spec.Addr, Kind: "input", Key: k, Port: k, Cast: o.castID(o.src), Local: traceInt(0), Value: labtrace.N(params[k]), Note: "本次施放参数"})
	}
}
