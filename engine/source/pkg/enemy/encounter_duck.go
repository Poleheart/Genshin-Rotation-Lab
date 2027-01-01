// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
)

// Five distinct targets are reserved before the simulator chooses a target.
// The slot survives a second deployment. The enemy, its key, debuffs, threat,
// pending moves, reaction ICDs and timed effects do not.
const devices = 5

type duckFight struct {
	owner               *Enemy
	units               [devices]*Enemy
	wave, live, pending int
	cleared             bool
	childDamage         float64
}
type duckMember struct {
	group                              *duckFight
	label                              string
	generation, since, arrive, actor   int
	direct, feedback, recorded, charge float64
	departure                          info.Point
}

func bindDucks(c *core.Core) error {
	all := c.Combat.Enemies()
	if len(all) == 0 {
		return nil
	}
	owner, ok := all[0].(*Enemy)
	if !ok || owner.lab == nil || owner.lab.Rule != "duck" {
		return nil
	}
	if len(all) != devices+1 || c.Flags.DamageMode {
		return fmt.Errorf("重拳出击鸭需要本体和五个冲鸭机关的独立目标槽")
	}
	c.Combat.PhaseTargets = true
	s := &duckFight{owner: owner}
	b := owner.lab
	b.idx, b.started, b.next = 0, true, b.Start
	b.duck = &duckMember{group: s, generation: 1, label: "常态"}
	for i := 1; i <= devices; i++ {
		r, ok := all[i].(*Enemy)
		if !ok || r.lab == nil || r.lab.Rule != "duck" {
			return fmt.Errorf("第 %d 只冲鸭机关未绑定", i)
		}
		childHP := b.HP * .25
		if b.Mode == "W9" {
			childHP = b.HP * .26
		}
		if i < len(b.TargetHP) && b.TargetHP[i] > 0 {
			childHP = b.TargetHP[i]
		}
		r.lab.HP = childHP
		r.lab.idx, r.lab.started, r.lab.dead, r.lab.hp = i, true, true, 0
		r.lab.Name = fmt.Sprintf("冲鸭机关 %d", i)
		r.lab.duck = &duckMember{group: s, label: "待命"}
		r.Alive = false
		s.units[i-1] = r
	}
	c.Events.Subscribe(event.OnInitialize, func(...any) {
		b.note(owner, "开始挑战")
		for _, device := range s.units {
			device.lab.note(device, "开始挑战")
		}
		s.tick()
	}, "duck-entry")
	return nil
}

func (b *encounter) duckLabel(e *Enemy, label string, stage int, msg string, value float64) {
	u := b.duck
	b.stage, u.since, u.label = stage, e.Core.F, label
	if !e.Core.Flags.LogDebug {
		return
	}
	b.note(e, msg)
	m := rotation.Marker{Frame: e.Core.F, Kind: "encounter", ID: "duck", Slot: b.idx + 1, Instance: int(e.Key()), Text: b.Name + " · " + msg, Value: value}
	e.Core.Log.NewEvent("lab.marker", glog.LogDebugEvent, -1).Write("marker", m)
}

func (s *duckFight) deploy() {
	e := s.owner
	c, b := e.Core, e.lab
	b.active, b.weakEnd, b.expire, b.g = true, 0, c.F+b.Period, devices
	s.wave++
	s.cleared = false
	s.live, s.pending = devices, 0
	if e.behavior != nil {
		// The firing order is local to this generation of five devices.
		// Do not skip the first slots because their predecessors just fired.
		e.behavior.party.nextDuck = 0
	}
	name := "全装甲歼灭鸭"
	if b.Mode == "W9" {
		name = "歼灭鸭"
	}
	b.duckLabel(e, name, 1, "进入"+name+" · 召唤五只冲鸭机关", devices)
	offset := e.Pos().Sub(info.Point{X: e.prof.Pos.X, Y: e.prof.Pos.Y})
	for i, old := range s.units {
		prev := old.lab
		r := old
		if prev.duck.generation > 0 {
			r = New(c, old.prof)
			r.lab = &encounter{labSpec: prev.labSpec, idx: i + 1, started: true, last: -900}
			if !c.Combat.ReplaceEnemy(i+1, old, r) {
				c.GraphErr = fmt.Errorf("冲鸭机关 %d 前一实例仍在场", i+1)
				return
			}
		}
		if old.behavior != nil {
			r.behavior = old.behavior.fresh()
		}
		x := r.lab
		x.duck = &duckMember{group: s, generation: s.wave, direct: prev.duck.direct, feedback: prev.duck.feedback}
		x.active, x.dead, x.hp, x.g, x.expire = true, false, x.HP, x.Gate, b.expire
		s.units[i] = r
		r.Alive = true
		c.Combat.SetEnemyPos(i+1, offset.Add(info.Point{X: r.prof.Pos.X, Y: r.prof.Pos.Y}))
		x.duckLabel(r, "干扰中", 1, "机关登场", x.hp)
	}
}

func (s *duckFight) withdraw() {
	for _, e := range s.units {
		b := e.lab
		if b.active || b.duck.arrive > 0 {
			b.dead, b.active, b.hp, b.g, b.duck.arrive = true, false, 0, 0, 0
			if e.IsAlive() {
				e.killTarget()
			}
			b.duckLabel(e, "撤回", 4, "机关撤回", 0)
		}
	}
	s.live, s.pending = 0, 0
	s.owner.Core.Combat.RefreshFields()
}

func (s *duckFight) finish() {
	e, b := s.owner, s.owner.lab
	s.withdraw()
	b.active, b.g, b.weakEnd = false, 0, 0
	b.duckLabel(e, "已击破", 3, "击破重拳出击鸭", b.duck.direct+b.duck.feedback)
	if e.IsAlive() {
		e.killTarget()
	}
	e.Core.Combat.RefreshFields()
}

func (s *duckFight) tick() {
	e := s.owner
	b, f := e.lab, e.Core.F
	if f < 0 || b.dead {
		return
	}
	if !b.active {
		if b.weakEnd > 0 && f >= b.weakEnd {
			b.weakEnd = 0
			b.duckLabel(e, "常态", 0, "过载结束 · 恢复行动", 0)
		}
		if f >= b.next {
			s.deploy()
		}
		return
	}
	for _, r := range s.units {
		m := r.lab.duck
		if m.arrive == 0 {
			continue
		}
		if f < m.arrive {
			fraction := float64(f-m.since) / float64(m.arrive-m.since)
			r.SetPos(m.departure.Add(e.Pos().Sub(m.departure).Scale(fraction)))
			continue
		}
		s.collide(r)
		if b.dead {
			return
		}
	}
	if b.g == 0 {
		s.cleared = true
		b.active = false
		b.weakEnd = f + b.Window
		b.next = b.weakEnd + 45*60 // The next wind-up is an approximation.
		b.duckLabel(e, "过载瘫痪", 2, "五次撞击 · 过载瘫痪", 0)
		if e.behavior != nil {
			e.behavior.cancel(e, "过载瘫痪")
		}
		return
	}
	// Devices already on the return flight can still connect. No attack can
	// convert an uncharged survivor after the mechanism has timed out.
	if f >= b.expire {
		for _, r := range s.units {
			if r.lab.active {
				x := r.lab
				x.dead, x.active, x.hp, x.g = true, false, 0, 0
				r.killTarget()
				s.live--
				x.duckLabel(r, "撤回", 4, "歼灭结束 · 机关撤回", 0)
			}
		}
		e.Core.Combat.RefreshFields()
		if s.pending > 0 {
			return
		}
		b.active, b.g, b.next = false, 0, f+45*60
		b.duckLabel(e, "常态", 0, "歼灭结束 · 未触发过载", 0)
	}
}

func (s *duckFight) collide(r *Enemy) {
	e, b := s.owner, s.owner.lab
	x, m := r.lab, r.lab.duck
	m.arrive = 0
	s.pending--
	r.SetPos(e.Pos())
	x.hp, x.g = 0, 0
	loss := min(.05*b.HP, m.recorded*b.Return)
	if b.Mode == "W9" {
		loss = b.HP * b.Return
	}
	b.g = max(0, b.g-1)
	before := b.hp
	b.recoil, b.shares = loss, x.shares
	b.payBack(e, m.actor)
	actual := before - b.hp
	b.duck.feedback += actual
	m.feedback += actual
	x.duckLabel(r, "已撞击", 3, "失控撞击 · 本体扣血", actual)
	if b.dead {
		s.finish()
	}
}

// Contributions and reaction counts are local to a single device. Triggering a
// malfunction consumes no extra HP. A device on its return path is untargetable.
func (b *encounter) duckHit(e *Enemy, at *info.AttackEvent, raw float64, evt glog.Event) float64 {
	if !e.IsAlive() || b.dead || raw <= 0 {
		return 0
	}
	m := b.duck
	s := m.group
	ai := at.Info
	child := b.idx > 0
	dmg := raw
	if child {
		if !b.active {
			return 0
		}
		charged := ai.AttackTag == attacks.AttackTagECDamage || ai.AttackTag == attacks.AttackTagReactionLunarCharge || ai.AttackTag == attacks.AttackTagDirectLunarCharged
		if charged {
			b.g = max(0, b.g-1)
			// 观测枢 § 幽境危战机制（难5及以上）: damage increased by 150%.
			if b.Mode != "W9" {
				dmg *= 2.5
			}
		} else if b.Mode == "W9" {
			// Open-world electro hits supply 1/100. The two named devices also
			// receive an estimated extra 1/10 charge per actual hit.
			if ai.Element == a.Electro {
				b.g = max(0, b.g-.1)
			}
			if ai.ActorIndex >= 0 && ai.ActorIndex < len(e.Core.Player.Chars()) {
				key := e.Core.Player.ByIndex(ai.ActorIndex).Base.Key
				if key == keys.Aino && ai.Abil == "Cool Your Jets Ducky" || key == keys.Ineffa && ai.Abil == "Birgitta" {
					b.g = max(0, b.g-1)
				}
			}
		}
	}
	d := min(b.hp, dmg)
	before := b.hp
	b.hp -= d
	m.direct += d
	if at.Rule != nil {
		at.Rule.After = d
	}
	if child {
		m.charge = math.Round((b.Gate-b.g)*100) / 100
		s.childDamage += d
		m.recorded += d
		if ai.ActorIndex >= 0 && ai.ActorIndex < len(b.shares) {
			b.shares[ai.ActorIndex] += d
		}
		if b.hp <= 0 || b.g < 1e-8 {
			if b.g < 1e-8 {
				b.g = 0
			}
			b.dead, b.active, b.deathFrame = true, false, e.Core.F
			m.actor, m.departure = ai.ActorIndex, e.Pos()
			// Travel speed approximates the return flight. A valid collision is
			// settled on the boss clock even if there are no further player attacks.
			m.arrive = e.Core.F + max(12, min(120, int(math.Ceil(e.Pos().Distance(s.owner.Pos())*5))))
			s.live--
			s.pending++
			e.killTarget()
			e.Core.Combat.RefreshFields()
			msg := "机关击破 · 失控冲撞"
			if b.hp > 0 {
				msg = "干扰完成 · 失控冲撞"
			}
			b.duckLabel(e, "失控冲撞", 2, msg, m.recorded)
		}
	} else if b.hp <= 0 {
		b.dead, b.deathFrame = true, e.Core.F
		s.finish()
	}
	if e.Core.Flags.LogDebug && evt != nil {
		evt.Write("raw_hit", raw).Write("enemy_hp", b.hp).Write("hp_before", before).Write("hp_lost", d).
			Write("enemy_gauge", b.g).Write("enemy_phase", b.active).Write("duck_slot", b.idx+1).Write("duck_wave", s.wave)
		if child {
			evt.Write("duck_damage", d).Write("display_damage", d)
		}
	}
	return d
}

func (b *encounter) duckResist(el a.Element) float64 {
	if b.idx > 0 {
		if b.Mode == "W9" && el != a.Electro {
			return 1.4
		}
		return 0
	}
	if b.active {
		return b.Armor
	}
	v := 0.
	if b.weakEnd > 0 {
		v = -b.Weak
	}
	if b.Mode != "W9" && el == a.Electro && b.duck.group.wave > 0 && b.duck.group.cleared {
		v -= .6
	}
	return v
}

func (b *encounter) duckFrame(e *Enemy, row []any) []any {
	m, f := b.duck, e.Core.F
	s := m.group
	pos := e.Pos()
	title, owner, total := "首领", 0, m.direct+m.feedback
	charged, needed := 0., 0.
	until := b.next
	if b.active {
		until = b.expire
	} else if b.weakEnd > 0 {
		until = b.weakEnd
	}
	if b.idx > 0 {
		title, owner, total = "机关", int(s.owner.Key()), m.direct
		if !b.active {
			until = m.arrive
			row[1] = []string{}
		}
		needed = b.Gate
		if b.active || b.stage == 2 || b.stage == 3 {
			charged = m.charge
		}
	}
	if b.dead && m.arrive == 0 {
		until = 0
	}
	detail := map[string]any{"duck": true, "slot": b.idx + 1, "generation": m.generation, "live": s.live,
		"feedback": m.feedback, "direct": m.direct, "charged": charged, "needed": needed, "wave": s.wave,
		"childDamage": s.childDamage, "collisionIn": max(0, m.arrive-f), "pending": s.pending, "since": m.since,
		"recorded": m.recorded}
	return append(row, b.hp, math.Round(b.g*1000)/1000, m.label, max(0, until-f), "", b.stage, m.recorded, title, b.Name, e.IsAlive(),
		b.HP, pos.X, pos.Y, owner, 0., total, detail)
}
