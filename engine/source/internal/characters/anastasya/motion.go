package anastasya

import (
	"fmt"
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

// Timing estimates are kept apart from talent multipliers. All times in
// this file are 60 Hz frames, relative to the start of an accepted input.
var bowMarks = [][]int{{13}, {12}, {10, 16}, {12, 16, 20}, {24}}

// C0 trial, relative to the burst hit. First visible damage at
// +52, +72/90, +120, +146/164/170 and +212/224/230.
var lanceMarks = [][]int{{15}, {13, 31}, {15}, {10, 28, 34}, {20, 32, 38}}
var bowRecovery = []int{21, 24, 29, 37, 48}
var lanceRecovery = []int{22, 46, 31, 56, 52}

// The optional N3 cancel sequence has separate hit and input frames.
// In particular the committed N3 continues through the following dash.
var quickLanceMarks = [][]int{{15}, {13, 28}, {18}}
var quickLanceRecovery = []int{18, 38, 31}
var progress = []int{10, 20, 20, 30, 30}

func animation(state action.AnimationState, length int) action.Info {
	return action.Info{Frames: frames.NewAbilFunc(frames.InitAbilSlice(length)), AnimationLength: length, CanQueueAfter: length, State: state}
}

// Optional observation on a single attack. No default timeout is inferred
// from the recording. An ordinary attack after a pause still uses the normal
// counter. The supplied interval includes the recovery of the third strike.
func (c *char) validRestart(gap int) bool {
	return c.glory() && c.NormalCounter == 3 && c.thirdLanceLength > 0 && gap > c.thirdLanceLength && gap <= 600
}

func (c *char) LabCanRestartNormal(gap int) bool {
	return c.validRestart(gap) && c.Core.F-c.thirdLanceStart >= gap
}

func (c *char) Attack(_ map[string]int) (action.Info, error) {
	i := c.NormalCounter
	defer c.AdvanceNormalIndex()
	speed := c.Stat(attributes.AtkSpd)
	marks, length := bowMarks[i], bowRecovery[i]
	lance := c.glory()
	request := c.Core.LabRequest
	if lance {
		c.ActionLabel(fmt.Sprintf("圣佑之枪·德戈梅诺 · 第%d段", i+1), "枪击")
		marks, length = lanceMarks[i], lanceRecovery[i]
		if c.quick && i < len(quickLanceMarks) {
			marks, length = quickLanceMarks[i], quickLanceRecovery[i]
		}
		if c.sealed != 0 && c.wasGlory {
			id := c.sealID
			// The advancement belongs to the swing, not to each target or hit.
			c.Core.Tasks.Add(func() {
				if c.sealID == id {
					c.shorten(progress[i])
				}
			}, frames.AtkSpdAdjust(marks[0]-2, speed))
		}
	}
	for j, frame := range marks {
		at := frames.AtkSpdAdjust(frame, speed)
		if !lance {
			mult := []float64{attack1[c.TalentLvlAttack()], attack2[c.TalentLvlAttack()], attack3[c.TalentLvlAttack()], attack4[c.TalentLvlAttack()], attack5[c.TalentLvlAttack()]}[i]
			hit := info.AttackInfo{ActorIndex: c.Index(), Abil: fmt.Sprintf("长冬破晓 · 第%d段", i+1), AttackTag: attacks.AttackTagNormal,
				Element: attributes.Physical, Durability: 25, StrikeType: attacks.StrikeTypePierce, ICDTag: attacks.ICDTagNormalAttack, Mult: mult * c.boost()}
			c.Core.QueueAttack(hit, combat.NewBoxHit(c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget(), info.Point{Y: -.5}, .1, 1), at, at+8)
			continue
		}
		// Resolve the last hit's reaction when it lands. The preceding Cryo hit
		// can create the field that converts the last one of the same swing.
		// During a fast N1 -> Q cancel the spear is already in flight.
		// Keep its pre-seal stats even if medals move before contact.
		if c.quick && i == 0 {
			c.lance(i, true, at, request)
			continue
		}
		c.Core.Tasks.Add(c.BindNormal(func() { c.lance(i, j == len(marks)-1, 0, request) }), at)
	}
	ready := frames.AtkSpdAdjust(marks[len(marks)-1], speed)
	cancel := frames.InitNormalCancelSlice(ready, frames.AtkSpdAdjust(length, speed))
	if lance && c.quick {
		switch i {
		case 0:
			ready = frames.AtkSpdAdjust(4, speed)
			cancel[action.ActionBurst] = ready
		case 2:
			ready = frames.AtkSpdAdjust(8, speed)
			cancel[action.ActionDash] = ready
			cancel[action.ActionSwap] = frames.AtkSpdAdjust(12, speed)
			if c.verdict == 0 {
				cancel[action.ActionSkill] = ready
			}
		}
	}
	if lance && i == 4 {
		cancel[action.ActionSkill] = ready + 8
		cancel[action.ActionSwap] = ready + 8
	}
	c.thirdLanceLength = 0
	if lance && i == 2 {
		c.thirdLanceStart, c.thirdLanceLength = c.Core.F, cancel[action.InvalidAction]
	}
	return action.Info{Frames: frames.NewAbilFunc(cancel), AnimationLength: cancel[action.InvalidAction], CanQueueAfter: ready, State: action.NormalAttackState}, nil
}
func (c *char) lance(i int, last bool, flight, request int) {
	r := c.TalentLvlSkill()
	rate := []float64{spear1[r], spear2[r], spear3[r], spear4[r], spear5[r]}
	hit := c.ice(fmt.Sprintf("圣佑之枪·德戈梅诺 · 第%d段", i+1), attacks.AttackTagNormal, rate[i])
	hit.ICDTag = attacks.ICDTagNormalAttack
	hit.ICDGroup = attacks.ICDGroupEveryOther
	hit.StrikeType = attacks.StrikeTypePierce
	if last {
		sc := []float64{spear1Conduct[r], spear2Conduct[r], spear3Conduct[r], spear4Conduct[r], spear5Conduct[r]}
		sw := []float64{spear1Swirl[r], spear2Swirl[r], spear3Swirl[r], spear4Swirl[r], spear5Swirl[r]}
		c.stellar(&hit, sc[i], sw[i], false)
	}
	hit.Mult *= c.boost()
	c.launch(request, hit, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1.3}, 3.5), flight)
}
func (c *char) ChargeAttack(p map[string]int) (action.Info, error) { return c.Aimed(p) }
func (c *char) Aimed(p map[string]int) (action.Info, error) {
	hold, ok := p["hold"]
	if !ok {
		hold = 1
	}
	if hold < 0 || hold > 1 {
		return action.Info{}, fmt.Errorf("安娜丝塔夏的瞄准射击 hold 只接受 0 或 1")
	}
	travel, ok := p["travel"]
	if !ok {
		travel = 10
	}
	if travel < 0 || travel > 600 {
		return action.Info{}, fmt.Errorf("箭矢飞行时间应为 0 至 600 帧")
	}
	at := 86
	hit := c.ice("长冬破晓 · 满蓄力瞄准射击", attacks.AttackTagExtra, charged[c.TalentLvlAttack()])
	hit.HitWeakPoint = p["weakspot"] == 1
	hit.StrikeType = attacks.StrikeTypePierce
	if hold == 0 {
		hit.Abil, hit.Element, hit.Mult = "长冬破晓 · 瞄准射击", attributes.Physical, aimed[c.TalentLvlAttack()]
		at = 14
	}
	c.Core.QueueAttack(hit, combat.NewBoxHit(c.Core.Combat.Player(), c.Core.Combat.PrimaryTarget(), info.Point{Y: -.5}, .1, 1), at, at+travel)
	return animation(action.AimState, at+6), nil
}
func (c *char) plunge(p map[string]int, high bool) (action.Info, error) {
	if c.Core.Player.Airborne() == player.Grounded {
		return action.Info{}, fmt.Errorf("请先进入腾空状态再使用下落攻击")
	}
	defer c.Core.Player.SetAirborne(player.Grounded)
	t, m := 38, plungeLow[c.TalentLvlAttack()]
	if high {
		t, m = 48, plungeHigh[c.TalentLvlAttack()]
	}
	hit := info.AttackInfo{ActorIndex: c.Index(), Abil: "长冬破晓 · 下坠期间", AttackTag: attacks.AttackTagPlunge, StrikeType: attacks.StrikeTypePierce, Element: attributes.Physical, Mult: collision[c.TalentLvlAttack()]}
	if p["collision"] > 0 {
		c.Core.QueueAttack(hit, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1}, 1), t-12, t-12)
	}
	hit.Abil, hit.Mult, hit.StrikeType = "长冬破晓 · 坠地冲击", m, attacks.StrikeTypeBlunt
	c.Core.QueueAttack(hit, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1}, 3.5), t, t)
	return animation(action.PlungeAttackState, t+9), nil
}
func (c *char) HighPlungeAttack(p map[string]int) (action.Info, error) { return c.plunge(p, true) }
func (c *char) LowPlungeAttack(p map[string]int) (action.Info, error)  { return c.plunge(p, false) }
