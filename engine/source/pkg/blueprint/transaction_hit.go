package blueprint

import (
	"math"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

// Copy the actual attack panel, including modifications made earlier in
// this transaction. Delayed readers retain values rather than an actor pointer.
func snapshotFields(args map[string]float64, s attributes.Stats) {
	args["snapshotAtk"] = s.TotalATK()
	args["snapshotDef"] = s.TotalDEF()
	args["snapshotHP"] = s.MaxHP()
	args["snapshotEM"] = s[attributes.EM]
	args["snapshotCR"] = s[attributes.CR]
	args["snapshotCD"] = s[attributes.CD]
}

// Numeric changes and callbacks for this target commit together. Timers and
// forwarded events never retain the engine's attack pointer.
func (b *signalBus) adjustHit(m *message, pending *info.AttackEvent) {
	m.owner = m.source
	m.adjustingHit = true
	m.captureImpact(pending)
	defer func() { m.adjustingHit = false; m.attack.Callbacks = nil }()
	// The snapshot and attributes.Stats are value types. This copy is the
	// transaction's workspace even when dispatch is re-entered by another hit.
	m.attack = &info.AttackEvent{Info: pending.Info, Snapshot: pending.Snapshot, SourceFrame: pending.SourceFrame}
	m.args["flatDamage"] = pending.Info.FlatDmg
	m.args["attackPayload"] = pending.ModPayload
	snapshotFields(m.args, pending.Snapshot.Stats)
	m.args["arkhe"] = float64(pending.Info.Arkhe)
	b.immediate(m)
	if b.c.GraphErr == nil {
		pending.Info.FlatDmg = m.args["flatDamage"]
		pending.Info.Mult = m.attack.Info.Mult
		pending.Info.IgnoreDefPercent = m.attack.Info.IgnoreDefPercent
		pending.Snapshot.Stats = m.attack.Snapshot.Stats
		if len(m.attack.Callbacks) > 0 {
			// Multi-target events can share their initial callback backing array.
			n := len(pending.Callbacks)
			pending.Callbacks = append(pending.Callbacks[:n:n], m.attack.Callbacks...)
		}
	}
}

// CalcSpecialReactionDmg consumes this contributor's FlatDmg before the
// independently critting contributions are ranked and combined.
func contributorBase(m *message) bool {
	if m.attack == nil {
		return false
	}
	switch m.attack.Info.AttackTag {
	case attacks.AttackTagReactionLunarCharge, attacks.AttackTagReactionLunarCrystallize, attacks.AttackTagReactionStellarSwirl:
		return true
	}
	return false
}

func (o *abilityOverride) adjustHit(a CharAction, src int) {
	p := o.port
	m := p.msg
	var pending *info.AttackEvent
	direct := false
	if s := o.strikeContext; s != nil && s.pending != nil && s.origin == p.bus.current {
		// The combat handler already made one copy for this target. A local
		// launch adjustment belongs to that copy, never the parent attack.
		pending = s.pending
		direct = true
	} else if m != nil && m == p.bus.current && m.adjustingHit && (m.name == "core.beforeHit" || m.name == "core.beforeAttack" || m.name == "core.beforeReaction" && (a.Type == "hitStat" || a.Type == "hitFlat" && contributorBase(m))) {
		pending = m.attack
	}
	if pending == nil || a.Type == "afterHit" && !direct && m.name != "core.beforeHit" {
		if t := o.tape(); t != nil {
			t.Put(o.at(a.Addr, "skip", "当前没有可修改的命中或反应贡献值"))
		}
		o.actions(a.Else, src)
		return
	}
	if a.Type == "afterHit" {
		due := o.independentJob(a, p.capture())
		n := len(pending.Callbacks)
		pending.Callbacks = append(pending.Callbacks[:n:n], func(info.AttackCB) {
			if !p.bus.charge(&message{name: "本击结算后", node: a.Node}, a.Node) {
				return
			}
			prior := o.strikeContext
			o.strikeContext = nil
			defer func() { o.strikeContext = prior }()
			due()
		})
		return
	}
	delta := o.eval(a.Amount)
	before := pending.Info.FlatDmg
	label := "追加本击基础伤害"
	if a.Type == "hitRate" {
		before = pending.Info.Mult
		label = "追加本击倍率"
	}
	if a.Type == "hitIgnore" {
		if !(delta >= 0 && delta <= 1) {
			p.bus.fail("节点 %s 的无视防御比例应为 0 至 1", a.Node)
			return
		}
		before = pending.Info.IgnoreDefPercent
		label = "追加本击无视防御"
	}
	if a.Type == "hitStat" {
		if !validStat(a.Key) {
			p.bus.fail("节点 %s 的本击属性无效", a.Node)
			return
		}
		before = pending.Snapshot.Stats[statFor(a.Key)]
		label = "追加本击快照属性 · " + a.Key
	}
	after := before + delta
	if !(math.Abs(delta) <= 1e12) || math.IsNaN(after) || math.IsInf(after, 0) {
		p.bus.fail("节点 %s 的本击附加值无效", a.Node)
		return
	}
	if a.Type == "hitStat" {
		pending.Snapshot.Stats[statFor(a.Key)] = after
		if !direct {
			snapshotFields(m.args, pending.Snapshot.Stats)
		}
	} else if a.Type == "hitIgnore" {
		pending.Info.IgnoreDefPercent = after
	} else if a.Type == "hitRate" {
		pending.Info.Mult = after
	} else {
		pending.Info.FlatDmg = after
		if !direct {
			m.args["flatDamage"] = after
		}
	}
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, a.Type, label)
		line.Node, line.Port, line.Unit = a.Node, "then", "amount"
		if a.Type == "hitRate" || a.Type == "hitIgnore" {
			line.Unit = "number"
		}
		line.Before, line.After, line.Value = labtrace.N(before), labtrace.N(after), labtrace.N(delta)
		t.Put(line)
	}
	o.actions(a.Then, src)
}
