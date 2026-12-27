package rules

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

type Contribution struct {
	BlockedBy    *labtrace.QuotaUse `json:"blockedBy,omitempty"`
	BindingID    int                `json:"bindingId,omitempty"`
	Holder       string             `json:"holder,omitempty"`
	Generation   int                `json:"generation,omitempty"`
	Receiver     int                `json:"receiver,omitempty"`
	Definition   string             `json:"definition,omitempty"`
	Path         string             `json:"path,omitempty"`
	Sample       string             `json:"sample,omitempty"`
	SampleFrame  *int               `json:"sampleFrame,omitempty"`
	Status       string             `json:"status,omitempty"`
	NativeSource string             `json:"nativeSource,omitempty"`
	Port         string             `json:"port"`
	Unit         Unit               `json:"unit"`
	Value        float64            `json:"value"`
	Priority     int                `json:"priority,omitempty"`
	Source       string             `json:"source"`
	Mount        string             `json:"mount,omitempty"`
	Key          string             `json:"key,omitempty"`
	Serial       int                `json:"serial,omitempty"`
	Slot         string             `json:"slot,omitempty"`
	Owner        int                `json:"owner"`
	Actor        int                `json:"actor"`
	Target       int                `json:"target"`
	Included     bool               `json:"included,omitempty"` // Already present in the frozen native input.
	Gate         string             `json:"gate,omitempty"`
	Quota        string             `json:"quota,omitempty"`
	Before       *int               `json:"before,omitempty"`
	After        *int               `json:"after,omitempty"`
	Ticket       int                `json:"ticket,omitempty"`
	Reason       string             `json:"reason,omitempty"`
}
type Frozen struct {
	AttackID      int                `json:"attackId,omitempty"`
	ContactID     int                `json:"contactId,omitempty"`
	CastID        int                `json:"castId,omitempty"`
	DamageSource  int                `json:"damageSource,omitempty"`
	ExtraTags     []int              `json:"extraTags,omitempty"`
	OriginX       float64            `json:"originX,omitempty"`
	OriginY       float64            `json:"originY,omitempty"`
	Frame         int                `json:"frame"`
	Hit           int                `json:"hit"`
	Target        int                `json:"target"`
	Actor         int                `json:"actor"`
	Ability       string             `json:"ability"`
	SourceFrame   int                `json:"sourceFrame"`
	SnapshotFrame int                `json:"snapshotFrame"`
	Kind          string             `json:"kind"`
	Element       string             `json:"element"`
	Tag           string             `json:"tag"`
	TagID         int                `json:"tagId"`
	Scaling       string             `json:"scaling"`
	Seed          string             `json:"seed"`
	Inputs        map[string]float64 `json:"inputs"`
	Native        map[string]float64 `json:"native"`
	Contributions []Contribution     `json:"contributions"`
}

type Difference struct {
	ID     string  `json:"node"`
	Field  string  `json:"field"`
	Native float64 `json:"native"`
	Value  float64 `json:"value"`
}
type Preview struct {
	Value  float64            `json:"value"`
	Crit   bool               `json:"crit"`
	First  *Difference        `json:"first,omitempty"`
	Values map[string]float64 `json:"values,omitempty"`
	Used   []int              `json:"used,omitempty"`
}
type evaluator struct {
	observe func(Code, string, float64)
	p       *Program
	f       *Frozen
	out     Preview
	memo    []float64
	done    []bool
	ports   map[string]*aggregation
	err     error
}
type aggregation struct {
	count    int
	priority int
	value    float64
	indices  []int
	used     bool
}

// Evaluate has no path to the caller's RNG, clock, events, HP or effect
// instances. The same record may be inspected from multiple threads.
func (p *Program) Evaluate(f *Frozen, details bool) (Preview, error) {
	return p.evaluate(f, details, nil)
}
func (p *Program) evaluate(f *Frozen, details bool, observe func(Code, string, float64)) (Preview, error) {
	if f == nil || f.Kind != Direct {
		return Preview{}, fmt.Errorf("需要一份常规直伤快照")
	}
	if len(f.Contributions) > 2048 {
		return Preview{}, fmt.Errorf("命中 %d 的贡献项超出 2048", f.Hit)
	}
	e := evaluator{observe: observe, p: p, f: f, ports: map[string]*aggregation{}, memo: make([]float64, len(p.Code)), done: make([]bool, len(p.Code))}
	if details {
		e.out.Values = map[string]float64{}
	}
	if err := e.collect(); err != nil {
		return Preview{}, err
	}
	e.out.Value = e.get(p.result)
	e.out.Crit = e.get(p.crit) != 0
	if e.err != nil {
		return Preview{}, e.err
	}
	if e.out.First == nil {
		// Preserve a diagnostic even if the author disconnected the final
		// probe. A forecast always has an unambiguous result binding.
		e.compare(p.Code[p.result].ID, "final", e.out.Value)
	}
	return e.out, nil
}
func (e *evaluator) collect() error {
	for i, c := range e.f.Contributions {
		if !c.Unit.accepts(c.Value) {
			return fmt.Errorf("来源 %s · 端口 %s 的值无效", c.Source, c.Port)
		}
		if c.Included || c.Reason != "" {
			continue
		}
		port, ok := e.p.ports[c.Port]
		if !ok || !port.IsDirect() || port.Unit != c.Unit || !port.Public {
			return fmt.Errorf("来源 %s · 端口 %s 未公开、缺失或单位冲突（%s 和 %s）", c.Source, c.Port, c.Unit, port.Unit)
		}
		a := e.ports[c.Port]
		if a == nil {
			a = &aggregation{}
			e.ports[c.Port] = a
		}
		a.count++
		switch port.Combine {
		case "priority", "highest", "maxFactor", "lowest":
			// A tie is decided by explicit priority and then registration order.
			better := a.count == 1 || (port.Combine == "priority" || a.value == c.Value) && c.Priority > a.priority
			if port.Combine == "lowest" {
				better = better || c.Value < a.value
			}
			if port.Combine == "highest" || port.Combine == "maxFactor" {
				better = better || c.Value > a.value
			}
			if !better {
				continue
			}
			a.value = c.Value
			a.indices = a.indices[:0]
			a.priority = c.Priority
		case "product":
			if a.count == 1 {
				a.value = 1
			}
			a.value *= 1 + c.Value
		case "any":
			a.value = max(a.value, c.Value)
		case "all":
			if a.count == 1 {
				a.value = 1
			}
			a.value = min(a.value, c.Value)
		default:
			a.value += c.Value
		}
		a.indices = append(a.indices, i)
	}
	for _, port := range e.p.Source.Ports {
		if !port.IsDirect() {
			continue
		}
		a := e.ports[port.ID]
		if a == nil {
			if port.Required {
				return fmt.Errorf("必填端口 %s（%s）没有贡献", port.ID, port.Name)
			}
			a = &aggregation{value: port.Default}
			if port.Output() == Factor && port.Unit == Percent {
				a.value = 1
			}
			e.ports[port.ID] = a
		} else if port.Combine == "sumFactor" || port.Combine == "maxFactor" {
			a.value++
		}
		if !port.Output().accepts(a.value) {
			return fmt.Errorf("端口 %s 聚合得到非有限数值", port.ID)
		}
	}
	return nil
}

func (e *evaluator) compare(id, k string, v float64) {
	if k == "" || e.out.First != nil {
		return
	}
	if native, ok := e.f.Native[k]; ok {
		delta := math.Abs(native - v)
		if delta > 1e-6 && delta > math.Abs(native)*1e-9 {
			e.out.First = &Difference{ID: id, Field: k, Native: native, Value: v}
		}
	}
}
func flag(b bool) float64 {
	if b {
		return 1
	}
	return 0
}
func (e *evaluator) get(i int) float64 {
	if e.err != nil {
		return 0
	}
	if e.done[i] {
		return e.memo[i]
	}
	n := e.p.Code[i]
	fail := func(msg string) {
		if e.err == nil {
			e.err = fmt.Errorf("组 %s · 节点 %s · %s", n.Group, n.ID, msg)
		}
	}
	read := func(k int) float64 { return e.get(n.Args[k]) }
	var v float64
	switch n.Op {
	case "input":
		x, ok := e.f.Inputs[n.Ref]
		if !ok {
			fail("未求值，输入缺失 " + n.Ref)
			return 0
		}
		v = x
	case "attr":
		v = e.p.attrs[n.Ref].Value
	case "const":
		v = n.Value
	case "count":
		v = float64(e.ports[n.Ref].count)
	case "present":
		v = flag(e.ports[n.Ref].count > 0)
	case "port":
		a := e.ports[n.Ref]
		v = a.value
		if !a.used {
			a.used = true
			e.out.Used = append(e.out.Used, a.indices...)
		}
	case "select":
		if read(0) != 0 {
			v = read(1)
		} else {
			v = read(2)
		}
	case "and":
		v = flag(read(0) != 0 && read(1) != 0)
	case "or":
		v = flag(read(0) != 0 || read(1) != 0)
	case "not":
		v = flag(read(0) == 0)
	case "le":
		v = flag(read(0) <= read(1))
	case "ge":
		v = flag(read(0) >= read(1))
	case "lt":
		v = flag(read(0) < read(1))
	case "gt":
		v = flag(read(0) > read(1))
	case "eq":
		v = flag(read(0) == read(1))
	case "add":
		v = read(0) + read(1)
	case "sub":
		v = read(0) - read(1)
	case "mul":
		v = read(0) * read(1)
	case "div":
		a, b := read(0), read(1)
		if b == 0 {
			fail("除数为零")
			return 0
		}
		v = a / b
	case "min":
		v = min(read(0), read(1))
	case "max":
		v = max(read(0), read(1))
	case "clamp":
		a, lo, hi := read(0), read(1), read(2)
		if lo > hi {
			fail("下限大于上限")
			return 0
		}
		v = max(lo, min(hi, a))
	case "abs":
		v = math.Abs(read(0))
	case "neg":
		v = -read(0)
	case "floor":
		v = math.Floor(read(0))
	case "ceil":
		v = math.Ceil(read(0))
	case "round":
		v = math.Round(read(0))
	case "onePlus":
		v = 1 + read(0)
	case "minusOne":
		v = read(0) - 1
	case "scalar", "factor", "amount", "ratio", "call":
		v = read(0)
	default:
		fail("未知指令 " + n.Op)
		return 0
	}
	if !n.Unit.accepts(v) {
		fail("结果非有限或类型不匹配")
		return 0
	}
	if e.err != nil {
		return 0
	}
	e.done[i] = true
	e.memo[i] = v
	origin := n.ID
	if n.Origin != "" {
		origin = n.Origin
	}
	if e.out.Values != nil {
		e.out.Values[n.ID] = v
		e.out.Values[origin] = v
	}
	if e.observe != nil {
		e.observe(n, origin, v)
	}
	e.compare(origin, n.Probe, v)
	return v
}
