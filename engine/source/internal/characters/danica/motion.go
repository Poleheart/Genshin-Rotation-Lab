package danica

import (
	"fmt"
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

func animation(state action.AnimationState, length int) action.Info {
	return action.Info{Frames: frames.NewAbilFunc(frames.InitAbilSlice(length)), AnimationLength: length, CanQueueAfter: length, State: state}
}

// Provisional melee timings. Hit count and multipliers are independent of timing.
var normalMarks = [][]int{{21}, {20}, {16, 32}, {29}}
var normalRecovery = []int{40, 39, 54, 64}

// C0 on-field trial. One charge grant per swing, including the double hit on N3.
var anchorMarks = [][]int{{21}, {21}, {23, 41}, {30}}
var anchorRecovery = []int{38, 47, 64, 65}

func (c *char) Attack(_ map[string]int) (action.Info, error) {
	armed := c.anchored()
	if armed && c.mode == cleaner {
		c.NormalCounter = max(c.NormalCounter, min(c.sweeps, 3))
	}
	i := c.NormalCounter
	defer c.AdvanceNormalIndex()
	r := c.TalentLvlAttack()
	marks, length := normalMarks[i], normalRecovery[i]
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: fmt.Sprintf("至洁典律 · 第%d段", i+1), Element: attributes.Physical, Durability: 25, AttackTag: attacks.AttackTagNormal, StrikeType: attacks.StrikeTypeBlunt, ICDTag: attacks.ICDTagNormalAttack, Mult: []float64{attack1[r], attack2[r], attack3[r], attack4[r]}[i]}
	if armed {
		c.ActionLabel(fmt.Sprintf("准雷定锚 · 第%d段", i+1), "锚击")
		r = c.TalentLvlSkill()
		marks, length = anchorMarks[i], anchorRecovery[i]
		ai.Abil = fmt.Sprintf("准雷定锚 · 第%d段", i+1)
		ai.Element, ai.IgnoreInfusion = attributes.Electro, true
		ai.Mult = []float64{anchor1[r], anchor2[r], anchor3[r], anchor4[r]}[i]
	}
	once := false
	id := c.anchorID
	gain := func(a info.AttackCB) {
		if once || !armed || c.anchorID != id || c.mode == protector || !c.anchored() || c.Core.Player.Active() != c.Index() || a.Target.Type() != info.TargettableEnemy {
			return
		}
		once = true
		amount := 25
		if c.Base.Ascension >= 4 {
			amount += 25 * min(3, c.sweeps)
		}
		c.points = min(100, c.points+amount)
	}
	speed := c.Stat(attributes.AtkSpd)
	for _, frame := range marks {
		at := frames.AtkSpdAdjust(frame, speed)
		c.Core.QueueAttack(ai, c.circle(3.5), at, at, gain)
	}
	ready := frames.AtkSpdAdjust(marks[len(marks)-1], speed)
	cancel := frames.InitNormalCancelSlice(ready, frames.AtkSpdAdjust(length, speed))
	if armed {
		// A special skill does not cancel the hit itself. On N3 the
		// second hit can finish even if intent is already full.
		cancel[action.ActionSkill] = min(cancel[action.InvalidAction], ready+18)
		if i == 2 {
			cancel[action.ActionSkill] = min(cancel[action.ActionSkill], ready+3)
		}
	}
	return action.Info{Frames: frames.NewAbilFunc(cancel), AnimationLength: cancel[action.InvalidAction], CanQueueAfter: ready, State: action.NormalAttackState}, nil
}

// The shared stamina gate handles reductions. Sweep orders cost no stamina.
func (c *char) ActionStamina(k action.Action, p map[string]int) action.StaminaSpec {
	if k == action.ActionCharge {
		cost := chargeCost[c.TalentLvlAttack()] * .5
		if c.canOrder() {
			cost = 0
		}
		return action.StaminaSpec{Requirement: cost, Timing: action.StaminaConsumeByAbility}
	}
	cost := c.Character.ActionStam(k, p)
	result := action.StaminaSpec{Requirement: cost, Consume: cost, Timing: action.StaminaConsumeOnExec}
	if k == action.ActionDash {
		result.Timing = action.StaminaConsumeByAbility
	}
	return result
}

func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	if c.canOrder() {
		c.Core.Events.Emit(event.OnSkill)
		return c.sweep(true)
	}
	if c.anchored() {
		return action.Info{}, fmt.Errorf("准雷定锚存在时无法重击")
	}
	r := c.TalentLvlAttack()
	n, ok := p["hits"]
	if !ok {
		n = 1
	}
	if n < 1 || n > int(chargeMax[r]*60)/30 {
		return action.Info{}, fmt.Errorf("达妮卡重击 hits 应为 1 至 10")
	}
	loops := min(n, int(c.Core.Player.Stam/max(1, chargeCost[r]*.5*max(0, 1+c.Core.Player.StamPercentMod(action.ActionCharge)))))
	if loops == 0 {
		return action.Info{}, fmt.Errorf("达妮卡体力不足以完成一段重击")
	}
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: "至洁典律 · 重击", Element: attributes.Physical, Durability: 25, StrikeType: attacks.StrikeTypeBlunt, ICDTag: attacks.ICDTagNormalAttack, AttackTag: attacks.AttackTagExtra, Mult: chargeLoop[r]}
	for i := 0; i < loops; i++ {
		at := 30 * (i + 1)
		c.Core.Tasks.Add(func() {
			c.Core.Player.UseStam(chargeCost[r]*.5*max(0, 1+c.Core.Player.StamPercentMod(action.ActionCharge)), action.ActionCharge)
		}, at-12)
		c.Core.QueueAttack(ai, c.circle(3), at, at)
	}
	ai.Abil, ai.Mult = "至洁典律 · 重击终结", chargeEnd[r]
	at := 30*loops + 36
	c.Core.QueueAttack(ai, c.circle(3.5), at, at)
	return animation(action.ChargeAttackState, at+14), nil
}
func (c *char) plunge(p map[string]int, high bool) (action.Info, error) {
	if c.Core.Player.Airborne() == player.Grounded {
		return action.Info{}, fmt.Errorf("请先进入腾空状态再使用下落攻击")
	}
	defer c.Core.Player.SetAirborne(player.Grounded)
	r := c.TalentLvlAttack()
	at, mult := 38, plungeLow[r]
	if high {
		at, mult = 48, plungeHigh[r]
	}
	ai := info.AttackInfo{ActorIndex: c.Index(), Abil: "至洁典律 · 下坠期间", Element: attributes.Physical, Durability: 25, StrikeType: attacks.StrikeTypeBlunt, AttackTag: attacks.AttackTagPlunge, Mult: collision[r]}
	if p["collision"] > 0 {
		c.Core.QueueAttack(ai, c.circle(1.5), at-12, at-12)
	}
	ai.Abil, ai.Mult = "至洁典律 · 坠地冲击", mult
	c.Core.QueueAttack(ai, c.circle(4), at, at)
	return animation(action.PlungeAttackState, at+10), nil
}
func (c *char) HighPlungeAttack(p map[string]int) (action.Info, error) { return c.plunge(p, true) }
func (c *char) LowPlungeAttack(p map[string]int) (action.Info, error)  { return c.plunge(p, false) }
