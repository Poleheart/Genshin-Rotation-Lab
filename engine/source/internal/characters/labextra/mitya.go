// RotationLab. AGPL-3.0-or-later.
package labextra

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

const (
	steady   = 1
	overload = 2
	gradient = "递变聚爆"
	isotope  = "衰变相生的同位素"
)

type detectorState struct {
	furnace, reactorEnd, nextToggle, toggleEnd     int
	beacons, beaconEnd, beaconRefund, spentBeacons int
	generationEnd, generationID, fireID            int
	critical, criticalEnd, reactorID               int
}

func (c *model) activeBeacons() int {
	if c.beaconEnd > c.Core.F {
		return c.beacons
	}
	return 0
}
func (c *model) criticalStacks() int {
	if c.criticalEnd > c.Core.F {
		return c.critical
	}
	return 0
}
func (c *model) detectorResources() map[string]float64 {
	left := func(end int) float64 { return float64(max(0, end-c.Core.F)) }
	duration := 0.
	if c.activeBeacons() > 0 {
		duration = left(c.beaconEnd)
	}
	return map[string]float64{
		"侦测炉心形态": float64(c.furnace), "侦测炉心剩余帧": left(c.reactorEnd), "切换窗口剩余帧": left(c.toggleEnd), "切换冷却": left(c.nextToggle),
		"递变信标": float64(c.activeBeacons()), "信标剩余帧": duration, "信标生成剩余帧": left(c.generationEnd),
		"超限易爆试剂": float64(c.criticalStacks()), "递变聚爆连射": float64(c.fireID), "信标回能冷却": left(c.beaconRefund), "同位素计数": float64(c.spentBeacons),
	}
}

func (c *model) detectorStat(w *character.CharWrapper, key string, k a.Stat, amount func() float64) {
	w.AddStatMod(character.StatMod{Base: modifier.NewBase(key, -1), AffectedStat: k, Amount: func() []float64 {
		n := amount()
		if n == 0 {
			return nil
		}
		s := make([]float64, a.EndStatType)
		s[k] = n
		return s
	}})
}

func (c *model) initDetector() {
	c.Core.Flags.Custom[reactable.StellarConductEnableKey] = 1
	c.Core.Flags.Custom[reactable.PolestarManualKey] = 1
	c.Core.Player.AddPoiseMod(c.Index(), gradient, func() float64 {
		if c.fireID > 0 {
			return .7
		}
		return 0
	})
	for _, w := range c.Core.Player.Chars() {
		c.detectorStat(w, "mitya-em", a.EM, func() float64 {
			em := 0.
			if c.furnace == steady {
				if c.Base.Ascension >= 1 {
					em = 30 * float64(c.activeBeacons())
				}
				if c.Base.Cons >= 2 {
					em += 123
				}
			} else if c.furnace == overload && c.Base.Cons >= 2 && c.Core.Player.Active() == w.Index() {
				em = 234
			}
			return em
		})
		if c.Base.Cons >= 1 {
			c.detectorStat(w, "mitya-c1", a.CD, func() float64 {
				if c.furnace != 0 && c.Core.Player.Active() == w.Index() {
					return .4
				}
				return 0
			})
		}
	}
	if c.Base.Ascension >= 4 {
		c.detectorStat(c.CharWrapper, "mitya-a4", a.CR, func() float64 { return .05 * float64(c.criticalStacks()) })
	}
	c.Core.Events.Subscribe(event.OnStellarConduct, func(...any) {
		c.generateSignals()
	}, "mitya-generation")
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		ai := &args[1].(*info.AttackEvent).Info
		if ai.AttackTag == t.AttackTagDirectStellarConduct {
			ai.BaseDmgBonus += min(.14, .00028*c.Stat(a.EM))
		}
		if c.Base.Cons >= 2 && c.furnace != 0 {
			e := args[0].(info.Enemy)
			if e.StatusIsActive(reactable.StellarConductShredKey) {
				for _, el := range []a.Element{a.Cryo, a.Electro} {
					e.AddResistMod(info.ResistMod{Base: modifier.NewBaseWithHitlag("mitya-c2-"+el.String(), 1), Ele: el, Value: -.20})
				}
			}
		}
	}, "mitya-protocol")
	if c.Base.Cons >= 6 {
		c.Core.Events.Subscribe(event.OnApplyAttack, func(args ...any) {
			ai := &args[0].(*info.AttackEvent).Info
			if ai.AttackTag == t.AttackTagDirectStellarConduct {
				ai.Elevation += .2
			}
		}, "mitya-c6")
	}
}

// A repeated reaction extends the running clock. In particular, changing to
// steady mode cannot shorten a generation window earned while overloaded.
func (c *model) generateSignals() {
	now := c.Core.F
	dur := 180
	if c.furnace == overload && c.Base.Ascension >= 1 {
		dur = 360
	}
	start := c.generationEnd <= now
	c.generationEnd = max(c.generationEnd, now+dur)
	if !start {
		return
	}
	c.generationID++
	id := c.generationID
	var pulse func()
	pulse = func() {
		if id != c.generationID || c.Core.F >= c.generationEnd {
			return
		}
		c.obtainBeacon()
		c.Core.Tasks.Add(pulse, 90)
	}
	c.Core.Tasks.Add(pulse, 48)
}
func (c *model) obtainBeacon() {
	cap, life := 4, 360
	if c.Base.Cons >= 1 {
		cap = 5
	}
	if c.Base.Ascension >= 4 {
		life = 600
		c.critical = min(4, c.criticalStacks()+1)
		c.criticalEnd = c.Core.F + 900
	}
	if c.Base.Cons >= 1 && c.Core.F >= c.beaconRefund {
		c.beaconRefund = c.Core.F + 480
		c.AddEnergy("缺位寻踪的观察者", 10)
	}
	reactable.ProjectPolestar(c.Core, c.Index(), 20, 360, true)
	n := c.activeBeacons()
	c.beaconEnd = c.Core.F + life
	c.beacons = min(n+1, cap)
	if n == cap && c.furnace == steady {
		c.detectorStar("稳态炉心 · 信标溢出", c.value(1, 4), true)
		c.isotopeHit(1)
	}
}
func (c *model) isotopeHit(n int) {
	if c.Base.Cons < 4 || c.furnace == 0 {
		return
	}
	c.spentBeacons += n
	if c.spentBeacons >= 5 {
		c.spentBeacons -= 5
		c.detectorStar(isotope, 3, true)
	}
}
func (c *model) coreScale() float64 {
	if c.Base.Cons >= 6 && c.furnace == steady {
		return 1.15
	}
	return 1
}
func (c *model) detectorStar(name string, mult float64, core bool) {
	if core {
		mult *= c.coreScale()
	}
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: name + "（星超导）", AttackTag: t.AttackTagDirectStellarConduct,
		IgnoreDefPercent: 1, IgnoreInfusion: true, Element: a.Electro, FlatDmg: c.Stat(a.EM) * mult, StrikeType: t.StrikeTypeDefault}
	c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 4), 0, 0)
}
func (c *model) reactorHit(name string, tag t.AttackTag, mult, flat float64) {
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: tag, Element: a.Electro, IgnoreInfusion: true, Mult: mult, FlatDmg: flat,
		StrikeType: t.StrikeTypeDefault, Durability: 25, ICDTag: t.ICDTagNone, ICDGroup: t.ICDGroupDefault}
	var cb info.AttackCBFunc
	switch name {
	case "稳态炉心":
		ai.ICDTag, ai.ICDGroup = t.ICDTagElementalArt, t.ICDGroupEveryOtherFiveSeconds
	case "元素爆发":
		ai.Durability = 50
	case "元素战技":
		dropped := false
		cb = func(h info.AttackCB) {
			if !dropped && h.Target.Type() == info.TargettableEnemy {
				dropped = true
				c.Core.QueueParticle(c.id, 5, a.Electro, c.ParticleDelay)
			}
		}
	}
	c.Core.QueueAttack(ai, combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 4), 0, 0, cb)
}
func (c *model) retireCore() {
	if n := c.activeBeacons(); c.furnace == steady && n > 0 {
		c.detectorStar("稳态炉心 · 引爆", float64(n)*c.value(1, 5), true)
		c.isotopeHit(n)
		c.beacons = 0
		c.beaconEnd = 0
	}
	c.furnace = 0
}
func (c *model) mayToggle() bool                      { return c.id == "mitya" && c.toggleEnd > c.Core.F && c.furnace != 0 }
func (c *model) LabSkillToggle(p map[string]int) bool { return c.mayToggle() && p["hold"] != 1 }
func (c *model) detectorSkill(p map[string]int) action.Info {
	if c.LabSkillToggle(p) {
		c.furnace = steady + overload - c.furnace
		c.nextToggle = c.Core.F + 90
		return motion(action.SkillState, 20)
	}
	c.retireCore()
	c.reactorID++
	id := c.reactorID
	duration := int(60 * c.value(1, 6))
	c.furnace = steady
	if p["hold"] == 1 {
		c.furnace = overload
	}
	kind := c.furnace
	c.reactorEnd = c.Core.F + duration
	c.toggleEnd = c.Core.F + 360
	c.nextToggle = c.Core.F + 90
	if c.Base.Cons >= 1 {
		c.obtainBeacon()
	}
	c.Core.Tasks.Add(func() { c.reactorHit("元素战技", t.AttackTagElementalArt, c.value(1, kind), 0) }, 18)
	// Schedule only the next pulse, just like the periodic task on the
	// blueprint. Reserving every tick here changes order with allies' hits.
	var pulse func()
	pulse = func() {
		if id != c.reactorID || c.Core.F >= c.reactorEnd {
			return
		}
		if c.furnace == steady {
			c.reactorHit("稳态炉心", t.AttackTagElementalArt, c.value(1, 3)*c.coreScale(), 0)
		}
		if c.Core.F+90 < c.reactorEnd {
			c.Core.Tasks.Add(pulse, 90)
		}
	}
	c.Core.Tasks.Add(pulse, 90)
	c.Core.Tasks.Add(func() {
		if id == c.reactorID {
			c.retireCore()
		}
	}, duration)
	c.SetCD(action.ActionSkill, int(60*c.value(1, 7)))
	return motion(action.SkillState, 43)
}
func (c *model) detectorBurst() {
	c.Core.Tasks.Add(func() {
		c.reactorHit("元素爆发", t.AttackTagElementalBurst, c.value(2, 1), c.Stat(a.EM)*c.value(2, 2))
		for range int(c.value(2, 3)) {
			c.obtainBeacon()
		}
	}, 45)
}
func (c *model) canDetonate() bool {
	return c.id == "mitya" && c.furnace == overload && c.activeBeacons() > 0
}

const maxGradientShots = 500

func (c *model) detonate(p map[string]int) action.Info {
	count := 1
	if p["hold"] == 1 {
		count = maxGradientShots
	}
	if p["count"] > 0 {
		count = min(p["count"], maxGradientShots)
	}
	start := c.Core.F
	length := 48 + (count-1)*24
	result := motion(action.ChargeAttackState, length)
	result.Frames = func(action.Action) int { return length }
	c.fireID = 1
	c.hit(gradient, t.AttackTagExtra, c.el, c.value(0, 9), 0, 24)
	// Reserve the cast's ordering among simultaneous hits, but keep only
	// one future shot in the queue even for a long guaranteed-refund test.
	queue := c.Core.Tasks.ReserveSeries()
	var fire func()
	var cancel func() bool
	result.OnRemoved = func(action.AnimationState) {
		c.fireID = 0
		if cancel != nil {
			cancel()
		}
	}
	force := p["c6"] == 1
	fire = func() {
		cancel = nil
		if c.fireID == 0 || c.Core.Player.CurrentStateStart() != start || c.Core.Player.Active() != c.Index() {
			return
		}
		used := c.canDetonate()
		if used {
			c.beacons--
			count--
			c.detectorStar(gradient, c.value(0, 10), false)
			c.isotopeHit(1)
		}
		// Stop before rolling C6. An immediate refund cannot prolong the last
		// shot, but it can be spent by the next distinct charged attack.
		if !used || count == 0 || !c.canDetonate() {
			c.fireID = 0
			length = c.Core.F - start + 12
			c.Core.Player.SetActionLength(length, length-1)
		} else {
			cancel = queue(fire, 24)
		}
		if used && c.Base.Cons >= 6 && (force || c.Core.Rand.Float64() < .34) {
			c.obtainBeacon()
		}
	}
	cancel = queue(fire, 36)
	return result
}
