package columbina

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

const (
	lunarBonusKey      = "columbina-lunar-bonus"
	a1Key              = "columbina-a1"
	moonridgeDewICDKey = "moonridge-dew-icd"
)

func (c *char) moonsignInit() {
	c.Core.Flags.Custom[reactable.LunarChargeEnableKey] = 1
	c.Core.Flags.Custom[reactable.LunarBloomEnableKey] = 1
	c.Core.Flags.Custom[reactable.LunarCrystallizeEnableKey] = 1
	c.Core.Events.Subscribe(event.OnEnemyHit, func(args ...any) {
		atk := args[1].(*info.AttackEvent)
		if !atk.Info.AttackTag.IsLunarDirect() {
			return
		}

		bonus := min(c.MaxHP()/1000.0*0.002, 0.07)

		if c.Core.Flags.LogDebug {
			c.Core.Log.NewEvent("columbina adding lunar base damage", glog.LogCharacterEvent, c.Index()).Write("bonus", bonus)
		}

		atk.Info.BaseDmgBonus += bonus
	}, lunarBonusKey)

	c.Core.Events.Subscribe(event.OnSpecialReactionAttack, func(args ...any) {
		atk := args[1].(*info.AttackEvent)
		if !atk.Info.AttackTag.IsLunarReact() {
			return
		}

		bonus := min(c.MaxHP()/1000.0*0.002, 0.07)

		if c.Core.Flags.LogDebug {
			c.Core.Log.NewEvent("columbina adding lunar base damage", glog.LogCharacterEvent, c.Index()).Write("bonus", bonus)
		}

		atk.Info.BaseDmgBonus += bonus
	}, lunarBonusKey+"-lunar-atk")
}

func (c *char) a1Init() {
	if c.Base.Ascension < 1 {
		return
	}
	c.a1Buff = make([]float64, attributes.EndStatType)
}

func (c *char) a1OGravityTick() {
	if c.Base.Ascension < 1 {
		return
	}
	if !c.StatModIsActive(a1Key) {
		c.a1Stacks = 1
	} else {
		c.a1Stacks = min(c.a1Stacks+1, 3)
	}

	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBaseWithHitlag(a1Key, 10*60),
		AffectedStat: attributes.CR,
		Amount: func() []float64 {
			c.a1Buff[attributes.CR] = 0.05 * float64(c.a1Stacks)
			return c.a1Buff
		},
	})
}

func (c *char) a4Init() {
	if c.Base.Ascension < 4 {
		return
	}
	c.Core.Events.Subscribe(event.OnLunarCharged, c.a4OnLunarCharge, "columbina-a4-lc")
	c.Core.Events.Subscribe(event.OnLunarBloom, c.a4OnLunarBloom, "columbina-a4-lb")
	c.Core.Events.Subscribe(event.OnLunarCrystallize, c.a4OnLunarCrystallize, "columbina-a4-lcr")
}

func (c *char) a4OnLunarCharge(args ...any) {
	if _, ok := args[0].(*enemy.Enemy); !ok {
		return
	}

	if c.StatusIsActive(burstBuffKey) {
		c.Core.Flags.Custom[reactable.LcExtraHitOverride] = 0.33
		return
	}

	// player is outside of lunar domain, reset buffs
	delete(c.Core.Flags.Custom, reactable.LcExtraHitOverride)
}

func (c *char) a4OnLunarCrystallize(args ...any) {
	if _, ok := args[0].(*enemy.Enemy); !ok {
		return
	}

	if c.StatusIsActive(burstBuffKey) {
		c.Core.Flags.Custom[reactable.LcrExtraHitOverride] = 0.33
		return
	}

	// player is outside of lunar domain, reset buffs
	delete(c.Core.Flags.Custom, reactable.LcrExtraHitOverride)
}

func (c *char) a4OnLunarBloom(args ...any) {
	enemyTarget, ok := args[0].(*enemy.Enemy)
	if !ok {
		return
	}
	t := c.Core.Trace
	if t != nil {
		defer t.Push(labtrace.Entry{Kind: "decision", Key: "山月草露生成判定", Actor: c.Index(), Target: labtrace.I(int(enemyTarget.Key())), Address: labtrace.Address{Asset: "native/columbina"}, Node: "moon.gate", Value: labtrace.N(c.a4MoondewCount)})()
	}
	if !c.StatusIsActive(burstBuffKey) {
		if t != nil {
			t.Put(labtrace.Entry{Kind: "skip", Key: "山月草露", Actor: c.Index(), Note: "未处于元素爆发领域"})
		}
		return
	}

	if c.StatusIsActive(moonridgeDewICDKey) {
		if t != nil {
			t.Put(labtrace.Entry{Kind: "skip", Key: "山月草露", Actor: c.Index(), Note: "生成间隔未满 3 帧"})
		}
		return
	}

	if c.Core.F >= c.moonResetFrame {
		c.a4MoondewCount = 0
	}
	if c.a4MoondewCount >= 3 || c.Core.Player.MoonridgeDew() >= 3 {
		if t != nil {
			note := "本轮已生成 3 枚"
			if c.Core.Player.MoonridgeDew() >= 3 {
				note = "持有量已达 3 枚"
			}
			t.Put(labtrace.Entry{Kind: "skip", Key: "山月草露", Actor: c.Index(), Note: note})
		}
		return
	}
	if c.a4MoondewCount == 0 {
		// This is a team resource. Hitlag on the caster must not delay the next window.
		reset := c.Core.F + 18*60
		c.moonResetFrame = reset
		c.Core.Tasks.Add(func() {
			if c.moonResetFrame == reset {
				if t != nil {
					t.Put(labtrace.Entry{Kind: "reset", Key: "山月草露可生成", Actor: c.Index(), Node: "moon.reset", Address: labtrace.Address{Asset: "native/columbina"}, Before: labtrace.N(3 - c.a4MoondewCount), After: labtrace.N(3), Note: "18 秒窗口重置"})
				}
				c.a4MoondewCount = 0
			}
			c.Core.Combat.Log.NewEventBuildMsg(glog.LogCharacterEvent, c.Index(), "moonridge dew timer reset")
		}, 18*60)
	}
	c.AddStatus(moonridgeDewICDKey, 3, false)
	if t != nil {
		t.Put(labtrace.Entry{Kind: "write", Key: "山月草露可生成", Actor: c.Index(), Before: labtrace.N(3 - c.a4MoondewCount), After: labtrace.N(2 - c.a4MoondewCount), Value: labtrace.N(c.moonResetFrame), Unit: "frame", Note: "数值为下一次重置帧"})
	}
	c.a4MoondewCount++
	c.Core.Player.AddMoonridgeDew()

	// Only an actual grant refreshes the shared 60s lifetime.
	expires := c.Core.F + 60*60
	if t != nil {
		t.Put(labtrace.Entry{Kind: "window", Key: "山月草露到期帧", Actor: c.Index(), Before: labtrace.N(c.moonExpireFrame), After: labtrace.N(expires), Unit: "frame", Note: "获得后刷新 60 秒"})
	}
	c.moonExpireFrame = expires
	c.Core.Tasks.Add(func() {
		if c.moonExpireFrame == expires && c.Core.Player.MoonridgeDew() > 0 {
			c.Core.Player.SetMoonridgeDew(0)
		}
	}, 60*60)
}

func (c *char) LabMoonDew() (int, int) {
	if c.Base.Ascension < 4 {
		return 0, 0
	}
	return 3 - c.a4MoondewCount, max(0, c.moonResetFrame-c.Core.F)
}
