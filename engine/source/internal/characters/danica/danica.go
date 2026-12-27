// Package danica models 涤尘准锚, the two servant modes and 净世卫仪.
package danica

import (
	"fmt"
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/internal/template/starblessing"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

func init() { core.RegisterCharFunc(keys.Danica, NewChar) }

type servant int

const (
	idle servant = iota
	protector
	cleaner
)

type char struct {
	guardBonus float64
	linkFrames int
	quick      bool // Optional fast cancels calibrated separately from the C0 trial.
	*tmpl.Character
	mode                                        servant
	points, sweeps, anchorEnd, anchorID         int
	linkReady, gainReady, guardReady, busyUntil int
	particlesReady, refundReady, teamReady      int
	orderEnd, burstEnd                          int
	entryUsed, filled                           bool
	songs                                       []int
	guardShield                                 *shield.Tmpl
}

func NewChar(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := &char{Character: tmpl.NewWithWrapper(s, w), quick: p.Params["quick"] == 1}
	c.linkFrames = linkTravel
	if v, ok := p.Params["link_travel"]; ok {
		c.linkFrames = min(120, max(0, v))
	}
	c.NormalHitNum = 4
	c.EnergyMax = 60
	c.SkillCon = 5
	c.BurstCon = 3
	w.Character = c
	return nil
}
func (c *char) Init() error {
	starblessing.Install(c.Character, false)
	c.songs = make([]int, len(c.Core.Player.Chars()))
	c.installPassives()
	c.Core.Events.Subscribe(event.OnCharacterSwap, c.swap, "danica-swap")
	c.Core.Events.Subscribe(event.OnEnemyDamage, c.onDamage, "danica-link")
	return nil
}
func (c *char) live(end int) bool { return end > 0 && c.Core.F < end }
func (c *char) anchored() bool    { return c.live(c.anchorEnd) }
func (c *char) radiant() bool     { return c.StatusIsActive(reactable.PolestarFieldKey) }
func (c *char) earlyGuard() bool  { return c.Base.Cons >= 2 && !c.entryUsed && !c.anchored() }
func (c *char) canSweep() bool    { return c.anchored() && c.mode != protector && c.points == 100 }
func (c *char) canOrder() bool    { return c.live(c.orderEnd) && c.mode == protector }
func (c *char) swap(args ...any) {
	if args[0].(int) == c.Index() {
		c.orderEnd = 0
		if c.mode == cleaner {
			c.dismiss()
		}
	}
}

func (c *char) guardLength() int {
	if c.quick {
		return 58
	}
	return guardRecovery
}

func (c *char) EntrySkill(_ bool) func() action.Info {
	early := c.earlyGuard()
	if !early && (!c.anchored() || c.points < 100 || c.mode == cleaner || c.Core.F < c.guardReady) {
		return nil
	}
	return func() action.Info {
		c.castGuard(early)
		return animation(action.SkillState, c.guardLength())
	}
}
func (c *char) NextQueueItemIsValid(k keys.Char, a action.Action, p map[string]int) error {
	// The preceding swing can fill the gauge during its own animation.
	// Check the explicit choice only once the skill can actually start.
	if a == action.ActionSkill && !c.Core.Player.IsAnimationLocked(a) {
		if p["sweep"] != 0 && p["guard"] != 0 {
			return fmt.Errorf("达妮卡的「荡除之志」与「护持之志」不能同时指定")
		}
		if p["sweep"] != 0 && !c.canSweep() {
			return fmt.Errorf("达妮卡需要准雷定锚存在、心意已满且不处于御前护卫状态才能施放「荡除之志」")
		}
		if p["guard"] != 0 && !c.earlyGuard() {
			return fmt.Errorf("达妮卡仅可在解锁第二命之座且尚未召唤准雷定锚时主动施放「护持之志」")
		}
	}
	if c.anchored() && (a == action.ActionLowPlunge || a == action.ActionHighPlunge || a == action.ActionCharge && !c.canOrder()) {
		return fmt.Errorf("达妮卡的「准雷定锚」存在时不能使用重击与下落攻击，持有「清扫御令」时可长按普攻施放「荡除之志」")
	}
	return c.Character.NextQueueItemIsValid(k, a, p)
}
func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	if a == action.ActionSkill {
		if p["guard"] != 0 {
			if c.earlyGuard() {
				return true, action.NoFailure
			}
			return false, action.GraphBlocked
		}
		if c.canSweep() {
			return true, action.NoFailure
		}
		if p["sweep"] != 0 {
			return false, action.GraphBlocked
		}
	}
	return c.Character.ActionReady(a, p)
}
func (c *char) Cooldown(a action.Action) int {
	if a == action.ActionSkill && c.canSweep() {
		return 0
	}
	return c.Character.Cooldown(a)
}
func (c *char) Charges(a action.Action) int {
	if a == action.ActionSkill && c.canSweep() {
		return 1
	}
	return c.Character.Charges(a)
}
func (c *char) Condition(fields []string) (any, error) {
	if len(fields) > 0 {
		switch fields[0] {
		case "anchor":
			return max(0, c.anchorEnd-c.Core.F), nil
		case "intent":
			return c.points, nil
		case "sweeps":
			return c.sweeps, nil
		case "guard":
			return c.mode == protector, nil
		case "cleaner":
			return c.mode == cleaner, nil
		}
	}
	return c.Character.Condition(fields)
}
func (c *char) LabActorResources() map[string]float64 {
	out := map[string]float64{"涤尘的心意": float64(c.points)}
	for key, end := range map[string]int{"准雷定锚剩余帧": c.anchorEnd, "护持之志冷却帧": c.guardReady, "协同攻击冷却帧": c.linkReady, "护持之志动作剩余帧": c.busyUntil, "清扫御令剩余帧": c.orderEnd, "净世卫仪强化剩余帧": c.burstEnd} {
		if c.live(end) {
			out[key] = float64(end - c.Core.F)
		}
	}
	if c.live(c.refundReady) {
		out["冰宫殿的奉侍冷却帧"] = float64(c.refundReady - c.Core.F)
	}
	if c.live(c.teamReady) {
		out["苦寒地的护持冷却帧"] = float64(c.teamReady - c.Core.F)
	}
	if c.mode == protector {
		out["女仆·御前护卫"] = 1
	}
	if c.mode == cleaner {
		out["女仆·清扫者"] = 1
		out["荡除之志次数"] = float64(c.sweeps)
	}
	if s := c.Core.Player.Shields.Get(shield.DanicaGuard); s != nil {
		out["御卫护盾吸收量"] = s.CurrentHP()
	}
	if c.Base.Cons >= 2 && len(c.songs) > c.Index() {
		out["祝歌"] = float64(c.songs[c.Index()])
	}
	return out
}
