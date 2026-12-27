package enemy

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

func (s *phaseState) perform(e *Enemy, a PhaseAction, h phaseHit) bool {
	c := e.Core
	vals := a.fields()
	read := func(k string) float64 {
		if vals[k] == nil {
			return 0
		}
		n := s.eval(vals[k], h, c.F)
		if !phaseFields[a.Op][k].accept(n) {
			c.GraphErr = fmt.Errorf("敌人节点 %s 的 %s 在 F%d 越界", a.Node, k, c.F)
			return 0
		}
		return n
	}
	amount, x, y := read("value"), read("x"), read("y")
	count, limit, rate := int(read("count")), int(read("limit")), read("rate")
	if c.GraphErr != nil {
		return false
	}
	source := int(e.Key())
	switch a.Op {
	case "form":
		s.changeForm(e, a, int(amount))
	case "set", "add":
		if c.Trace != nil {
			c.Trace.Put(labtrace.Entry{Kind: "input", Actor: -1, Target: labtrace.I(source), Key: a.Key, Node: a.Node,
				Port: "value", Address: labtrace.Address{Asset: "enemy/" + s.def.ID, Path: "$"}, Value: labtrace.N(amount)})
		}
		before := s.counters[a.Key]
		if a.Op == "add" {
			amount += before
		}
		if !phaseBound(amount, -phaseLimit, phaseLimit) {
			c.GraphErr = fmt.Errorf("计数器 %s 超出范围", a.Key)
			return false
		}
		s.counters[a.Key] = amount
		s.note(e, a.Node, "计数 · "+a.Key, amount)
	case "taken":
		s.taken = amount
		s.note(e, a.Node, "受到伤害提高", amount)
	case "spawn":
		s.reinforce(e, a, amount, count, limit, x, y)
	case "unmark":
		c.Player.RevokeBurst(source)
		s.note(e, a.Node, "撤销爆发许可", 0)
	case "permit", "strike", "split", "control":
		targets := s.eligible()
		if a.Op != "split" {
			targets = targets[:min(count, len(targets))]
		}
		if len(targets) == 0 {
			return true
		}
		if a.Op == "split" {
			s.note(e, a.Node, "分摊 · "+a.Name, amount)
			amount /= float64(len(targets))
		}
		origin := e
		if h.unit != nil && h.unit.source != "" {
			for _, r := range s.reserves {
				if r.phase == h.unit {
					origin = r
					break
				}
			}
		}
		for _, i := range targets {
			if s.retired || c.GraphErr != nil {
				return false
			}
			switch a.Op {
			case "control":
				if c.Player.ControlBy(i, source, int(amount)) {
					s.note(e, a.Node, fmt.Sprintf("%s · 队员%d 受到控制", a.Name, i+1), amount)
				}
			case "permit":
				if c.Player.AllowBurst(i, source, int(amount), func(target int, maximum float64) {
					s.cost(e, a, target, maximum*rate, "permit")
				}) {
					s.note(e, a.Node, fmt.Sprintf("%s · 队员%d 获得临时爆发许可", a.Name, i+1), amount)
				}
			default:
				s.cost(origin, a, i, amount, a.Op)
			}
		}
	}
	return !s.retired
}

// Fixed post-mitigation requests, each with one recipient. Shields absorb
// simultaneously. Only the remainder enters the ordinary HP transaction.
func (s *phaseState) cost(origin *Enemy, a PhaseAction, i int, amount float64, kind string) {
	c := origin.Core
	p := c.Player
	if p.Fallen(i) || amount <= 0 {
		return
	}
	left := p.Shields.OnDamage(i, p.Active(), amount, attributes.Physical)
	suffix := "受击"
	if kind == "permit" {
		suffix = "支付爆发代价"
	}
	if left < amount {
		origin.phase.note(origin, a.Node, fmt.Sprintf("%s · 队员%d 护盾吸收", a.Name, i+1), amount-left)
	}
	loss := 0.
	if left > 0 {
		loss = p.Drain(info.DrainInfo{ActorIndex: i, Abil: a.Name, Amount: left, External: true})
	}
	origin.phase.note(origin, a.Node, fmt.Sprintf("%s · 队员%d %s", a.Name, i+1, suffix), loss)
	if c.Trace != nil {
		c.Trace.Put(labtrace.Entry{Kind: "enemyRequest", Actor: -1, Target: labtrace.I(int(origin.Key())), Recipient: labtrace.I(i), Key: a.Name,
			Node: a.Node, Port: kind, Address: labtrace.Address{Asset: "enemy/" + s.def.ID, Path: "$"}, State: kind, Before: labtrace.N(amount), After: labtrace.N(left), Value: labtrace.N(loss), Unit: "hp", Note: origin.phase.name})
	}
}
