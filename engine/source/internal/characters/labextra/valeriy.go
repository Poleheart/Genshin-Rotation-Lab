// RotationLab. AGPL-3.0-or-later.
package labextra

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/reactable"
	"math"
)

const (
	mortar  = "臼炮直射·抵近轰击"
	shell   = "雷霰重弹"
	pierced = "穿透敌阵的威能"
)

type artilleryState struct {
	momentum, spent, salvoGain, overflow    float64
	orders, orderEnd, salvoEnd, refundReady int
	firstShield                             bool
}

func (c *model) artilleryResources() map[string]float64 {
	left, spent := c.orders, c.spent
	if c.Core.F >= c.orderEnd {
		left, spent = 0, 0
	}
	return map[string]float64{
		"冲击势能": c.momentum, "攻斥指令": float64(left), "指令消耗势能": spent, "攻斥指令剩余帧": float64(max(0, c.orderEnd-c.Core.F)),
		"徐进弹幕已获取": c.salvoGain, "雷霰重弹剩余帧": float64(max(0, c.salvoEnd-c.Core.F)), "护盾已转化势能": c.overflow,
		"时序回能冷却": float64(max(0, c.refundReady-c.Core.F)),
	}
}

// C4 earns 6.5 per qualifying hit. Keep the fractional part even when the
// display is rounded and only floor full tens for the C1 energy refund.
func (c *model) addMomentum(n float64) {
	limit := 100.
	if c.Base.Cons >= 4 {
		limit = 130
	}
	over := max(0., c.momentum+n-limit)
	c.momentum = min(limit, c.momentum+n)
	if c.Base.Cons < 2 || over <= 0 || c.overflow >= 20 {
		return
	}
	s, ok := c.Core.Player.Shields.Get(shield.ValeriySkill).(*shield.Tmpl)
	if !ok || s.ActorIndex != c.Index() || s.HP <= 0 || s.Expires <= c.Core.F {
		return
	}
	extra := min(over, 20-c.overflow)
	c.overflow += extra
	s.HP += c.TotalAtk() * (.08 * extra)
}

func (c *model) initArtillery() {
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		h := args[1].(*info.AttackEvent)
		ai := &h.Info
		if ai.Element != a.Electro {
			return
		}
		if c.Base.Cons >= 6 && ai.ActorIndex == c.Index() && (ai.Abil == mortar || ai.Abil == shell) {
			h.Snapshot.Stats[a.DmgP]++
		}
		direct := ai.AttackTag == t.AttackTagDirectStellarConduct
		if c.Base.Cons >= 6 && args[0].(info.Enemy).StatusIsActive(pierced) {
			h.Snapshot.Stats[a.CR] += .10
			if direct {
				h.Snapshot.Stats[a.CD] += .40
			}
		}
		if c.orders == 0 || c.Core.F >= c.orderEnd || ai.ActorIndex != c.Core.Player.Active() {
			return
		}
		radiant := c.StatusIsActive(reactable.PolestarFieldKey)
		if direct != radiant {
			return
		}
		rate, step := c.value(0, 7), .003
		if direct {
			rate, step = c.value(0, 8), .009
		} else {
			switch ai.AttackTag {
			case t.AttackTagNormal, t.AttackTagExtra, t.AttackTagPlunge, t.AttackTagElementalArt, t.AttackTagElementalArtHold, t.AttackTagElementalBurst:
			default:
				return
			}
		}
		if c.Base.Ascension >= 4 {
			rate += step * c.spent
		}
		ai.FlatDmg += rate * c.TotalAtk()
		c.orders--
	}, "valeriy-orders")
	if c.Base.Ascension < 1 {
		return
	}
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		ai := args[1].(*info.AttackEvent).Info
		if c.Core.F >= c.salvoEnd || ai.ActorIndex == c.Index() || ai.ActorIndex != c.Core.Player.Active() || ai.Element != a.Electro {
			return
		}
		amount, cap := 5., 80.
		if c.Base.Cons >= 4 {
			amount, cap = 6.5, 104
		}
		amount = min(amount, cap-c.salvoGain)
		if amount > 0 {
			c.salvoGain += amount
			c.addMomentum(amount)
		}
	}, "valeriy-gain")
}

func (c *model) artilleryHit(name string, tag t.AttackTag, ratio, radius float64) {
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: tag, Element: a.Electro, Mult: ratio, Durability: 25, IgnoreInfusion: true, StrikeType: t.StrikeTypeDefault, ICDTag: t.ICDTagNone, ICDGroup: t.ICDGroupDefault}
	if name == shell {
		ai.ICDTag, ai.ICDGroup = t.ICDTagElementalBurst, t.ICDGroupOnceTwoSeconds
	}
	var cb info.AttackCBFunc
	if name == "元素战技" {
		done := false
		cb = func(h info.AttackCB) {
			if !done && h.Target.Type() == info.TargettableEnemy {
				done = true
				c.Core.QueueParticle(c.id, 3, a.Electro, c.ParticleDelay)
			}
		}
	} else if c.Base.Cons >= 6 && (name == mortar || name == shell) {
		cb = func(h info.AttackCB) {
			if e, ok := h.Target.(info.Enemy); ok {
				e.AddStatus(pierced, 420, true)
			}
		}
	}
	c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, radius), 0, 0, cb)
}

func (c *model) fireMortar() {
	cost := c.momentum
	c.momentum = 0
	c.Core.Tasks.Add(func() {
		c.artilleryHit(mortar, t.AttackTagExtra, c.value(0, 5), 4)
		c.orders, c.orderEnd, c.spent = int(c.value(0, 9)), c.Core.F+int(60*c.value(0, 10)), cost
		if c.Base.Cons >= 1 && c.Core.F >= c.refundReady {
			c.refundReady = c.Core.F + 900
			c.AddEnergy("持续压制的时序", min(15., 6+1.5*math.Floor((cost-40)/10)))
		}
	}, 24)
}

func (c *model) artillerySkill() {
	m := func(i int) float64 { return c.value(1, i) }
	c.overflow = 0
	c.Core.Player.Shields.Add(&shield.Tmpl{ActorIndex: c.Index(), Target: -1, Name: "蓄雷护盾", Src: c.Core.F, ShieldType: shield.ValeriySkill, Ele: a.Electro, HP: c.TotalAtk()*m(2) + m(3), Expires: c.Core.F + int(60*m(4))})
	gain := 40.
	if c.Base.Cons >= 1 && !c.firstShield {
		gain += 60
	}
	if c.Base.Cons >= 4 {
		gain *= 1.3
	}
	c.firstShield = true
	c.addMomentum(gain)
	if c.Base.Cons >= 2 {
		for _, w := range c.Core.Player.Chars() {
			partyStat(w, "valeriy-c2", a.EM, 100, 1080)
		}
	}
	c.Core.Tasks.Add(func() { c.artilleryHit("元素战技", t.AttackTagElementalArt, m(1), 4) }, 18)
	c.SetCD(action.ActionSkill, int(60*m(5)))
}

// 200 single-target trials averaged 12.98 hits (10-17). Select a repeatable
// subset of a 12 s schedule so simultaneous contacts share one application
// timer. Timings are a calibration profile, not measurements of each shell.
func (c *model) artilleryBurst(n int) {
	if n <= 0 {
		n = 13
	}
	n = min(n, 17)
	c.Core.Tasks.Add(func() {
		c.salvoGain = 0
		c.salvoEnd = c.Core.F + int(60*c.value(2, 3))
		c.artilleryHit("元素爆发", t.AttackTagElementalBurst, c.value(2, 1), 8)
	}, 45)
	for _, p := range [][2]int{{15, 1}, {49, 14}, {72, 2}, {98, 11}, {146, 3}, {201, 4}, {249, 12}, {284, 5}, {324, 6}, {377, 15}, {410, 7}, {448, 16}, {492, 13}, {555, 8}, {599, 9}, {644, 17}, {688, 10}} {
		if n >= p[1] {
			c.Core.Tasks.Add(func() { c.artilleryHit(shell, t.AttackTagElementalBurst, c.value(2, 2), 8) }, 45+p[0])
		}
	}
}
