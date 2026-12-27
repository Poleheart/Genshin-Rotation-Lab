package blueprint

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

type lossContext = player.Loss
type repeatIndex struct {
	id     string
	index  int
	parent *repeatIndex
}

func validateTransaction(a CharAction) error {
	if a.Node == "" || a.Delay != 0 {
		return fmt.Errorf("缺少节点或尝试延迟写入")
	}
	if a.Type == "afterHit" {
		if len(a.Then) == 0 {
			return fmt.Errorf("请连接结算后执行的操作")
		}
		return nil
	}
	if a.Type == "poise" {
		if !objectKey(a.Key) {
			return fmt.Errorf("抗打断需要连接依附对象")
		}
		return nil
	}
	if err := validateExpr(a.Amount, 0); err != nil {
		return err
	}
	if a.Type == "survive" {
		if a.Value < 0 || a.Value > 36000 {
			return fmt.Errorf("救援时限须为 0 到 36000 帧")
		}
		if a.Key != "" && !objectKey(a.Key) {
			return fmt.Errorf("代偿对象槽无效")
		}
		return checkStrikeInputs(a.Inputs, map[string]strikeBound{"capacity": {0, 1e12, false}, "grace": {0, 36000, true}, "rate": {0.000001, 10000, false}})
	}
	if a.Type == "hitStat" && !validStat(a.Key) {
		return fmt.Errorf("本击快照属性不存在 %q", a.Key)
	}
	if k := literal(&a.Amount); k != nil {
		if (a.Type == "hitFlat" || a.Type == "hitRate" || a.Type == "hitStat") && math.Abs(*k) > 1e12 {
			return fmt.Errorf("本击附加值超出范围")
		}
		if a.Type == "hitTaken" && !(math.Abs(*k) <= 1e6) {
			return fmt.Errorf("本次受伤变化比例超出范围")
		}
		if a.Type == "hitIgnore" && (*k < 0 || *k > 1) {
			return fmt.Errorf("本击无视防御比例应为 0 至 1")
		}
		if a.Type == "repeat" && (*k < 0 || *k > 256 || math.Trunc(*k) != *k) {
			return fmt.Errorf("重复次数应为 0 至 256 的整数")
		}
		if a.Type == "mitigate" && (*k < 0 || *k > 1) {
			return fmt.Errorf("减免比例须在 0 到 1 之间")
		}
	}
	return nil
}

func (o *abilityOverride) transactionAction(a CharAction, src int) {
	p := o.port
	switch a.Type {
	case "hitTaken":
		m := p.msg
		if m == nil || m != p.bus.current || m.incoming == nil {
			if t := o.tape(); t != nil {
				t.Put(o.at(a.Addr, "skip", "当前没有待结算的来袭伤害"))
			}
			o.actions(a.Else, src)
			return
		}
		v := o.eval(a.Amount)
		if !(math.Abs(v) <= 1e6) {
			p.bus.fail("节点 %s 的受伤变化比例无效", a.Node)
			return
		}
		before := m.incoming.Change
		m.incoming.Change += v
		if t := o.tape(); t != nil {
			row := o.at(a.Addr, a.Type, "修改本次受伤")
			row.Node, row.Port, row.Unit = a.Node, "then", "number"
			row.Before, row.After, row.Value = labtrace.N(before), labtrace.N(m.incoming.Change), labtrace.N(v)
			t.Put(row)
		}
		o.actions(a.Then, src)
		return
	case "afterHit", "hitFlat", "hitRate", "hitIgnore", "hitStat":
		o.adjustHit(a, src)
		return
	case "repeat":
		n := o.eval(a.Amount)
		if !(n >= 0 && n <= 256 && math.Trunc(n) == n) {
			p.bus.fail("节点 %s 重复次数无效 %g", a.Node, n)
			return
		}
		o.traceInput(a, "count", "重复次数", "count", n)
		outer := p.loop
		defer func() { p.loop = outer }()
		for i := 1; i <= int(n); i++ {
			if !p.bus.charge(&message{name: "重复执行", node: a.Node}, a.Node) {
				return
			}
			p.loop = &repeatIndex{id: a.Node, index: i, parent: outer}
			if t := o.tape(); t != nil {
				line := o.at(a.Addr, "repeat", "重复执行")
				line.Node = a.Node
				line.Port = "each"
				line.Value = labtrace.N(float64(i))
				line.Unit = "count"
				t.Put(line)
			}
			o.actions(a.Then, src)
		}
		return
	case "poise":
		x := o.currentObject(a.Key)
		if x.alive() {
			index := o.owner.Index()
			if x.poise == nil {
				x.poise = map[int]func(){}
			}
			if x.poise[index] == nil {
				x.poise[index] = o.c.Player.ProtectControl(index, x.deadline)
			}
		}
		return
	}
	m := p.msg
	if m == nil || m.loss == nil || !m.loss.Open {
		if t := o.tape(); t != nil {
			t.Put(o.at(a.Addr, "skip", "仅在本次生命扣除前有效"))
		}
		o.actions(a.Else, src)
		return
	}
	x := m.loss
	value := o.eval(a.Amount)
	before := x.Remaining
	if a.Type == "mitigate" {
		if !(value >= 0 && value <= 1) {
			p.bus.fail("节点 %s 的减免比例无效", a.Node)
			return
		}
		if x.Floor > 0 {
			return
		}
		x.Remaining *= 1 - value
	} else {
		capacity := math.Inf(1)
		if input, ok := a.Inputs["capacity"]; ok {
			capacity = o.eval(input)
			if !(capacity >= 0 && capacity <= 1e12) {
				p.bus.fail("节点 %s 的代偿上限无效", a.Node)
				return
			}
		}
		v := sampledInputs{p: p, node: a.Node, inputs: a.Inputs}
		wait := v.integer("grace", a.Value, 0, 36000)
		rate := v.get("rate", 1, 0.000001, 10000, false)
		if v.bad {
			return
		}
		var payer *livingObject
		if a.Key != "" {
			payer = o.lookupObject(a.Key)
			if !payer.alive() || payer.pet == nil || payer.finishing() || payer.pet.current <= 0 {
				o.actions(a.Else, src)
				return
			}
			capacity = min(capacity, payer.pet.current/rate)
		}
		if !x.AvoidFatal(value, capacity) {
			o.actions(a.Else, src)
			return
		}
		x.Commit = func() {
			if wait > 0 {
				o.c.Player.WaitRecovery(x.Target, wait, func(state string) {
					if t := o.tape(); t != nil {
						line := o.at(a.Addr, "rescue", state)
						line.Node = a.Node
						line.Recipient = labtrace.I(x.Target)
						line.State = state
						line.Value = labtrace.N(float64(wait))
						line.Unit = "frames"
						t.Put(line)
					}
				})
			}
			if payer != nil && payer.alive() {
				payer.changeHP(a.Addr, a.Node, "absorb", -x.Protected*rate)
			}
		}
		restore, inputs := p.capture(), o.inputs
		x.Follow = func() {
			if p.closed || o.c.GraphErr != nil {
				return
			}
			defer restore()()
			old := o.inputs
			o.inputs = inputs
			defer func() { o.inputs = old }()
			m.args["absorbed"] = x.Protected
			m.args["actual"] = x.Actual
			o.actions(a.Then, o.src)
		}
	}
	m.args["amount"] = x.Remaining
	m.args["fatal"] = num(x.HP > 0 && x.Remaining >= x.HP)
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "loss", a.Type)
		line.Node = a.Node
		line.Port = "then"
		line.Recipient = labtrace.I(x.Target)
		line.Before = labtrace.N(before)
		line.After = labtrace.N(x.Remaining)
		line.Value = labtrace.N(before - x.Remaining)
		if a.Type == "survive" {
			line.Value = labtrace.N(x.Protected)
		}
		t.Put(line)
	}
}

// A preview is synchronous even when a handler itself causes another health
// transaction. Keep the normal signal queue intact and share the depth budget.
func (b *signalBus) immediate(m *message) {
	prev, processing, queue := b.current, b.processing, b.queue
	defer func() { b.current = prev; b.processing = processing; b.queue = queue }()
	b.processing = false
	b.queue = nil
	b.post(m, "team", nil)
}
func (b *signalBus) transactionSignal(k string) bool {
	var kind event.Event
	switch k {
	case "core.beforeLoss":
		kind = event.OnLossCheck
	case "core.afterLoss":
		kind = event.OnLossSettled
	default:
		return false
	}
	b.c.Events.Subscribe(kind, func(args ...any) {
		x := args[0].(*player.Loss)
		if x.HP <= 0 {
			return
		}
		amount := x.Remaining
		if !x.Open {
			amount = x.Actual
		}
		m := &message{name: k, node: k, source: b.actor(x.Target), target: b.actor(x.Target), owner: b.actor(x.Target),
			args: map[string]float64{"transaction": float64(x.ID), "amount": amount, "previous": x.HP, "maxHP": x.MaxHP,
				"requested": x.Requested, "external": num(x.External), "fatal": num(amount >= x.HP), "absorbed": x.Protected, "actual": x.Actual}}
		if x.Open {
			m.loss = x
			b.immediate(m)
		} else {
			b.post(m, "team", nil)
		}
	}, "bp.health."+k)
	return true
}
