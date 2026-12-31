package nefer

import (
	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

const (
	chargeWindup  = 20
	chargeHitmark = 24

	slitherMaxDuration      = 150
	slitherActivationFrames = 60

	slitherMoveInterval     = 1
	slitherMoveDistance     = 0.1
	slitherStamInterval     = 1
	slitherStamTickCost     = 18.15 / 60.0
	phantasmAnimationLength = 106
	phantasmConsumeDewFrame = 9
	c6PhantasmHit2EM        = 0.85
	c6PhantasmEndEM         = 1.20
)

var (
	chargeFrames       []int
	phantasmFrames     []int
	phantasmHitmarks   = []int{10, 10 + 19, 10 + 19 + 8, 10 + 19 + 8 + 24, 10 + 19 + 8 + 24}
	phantasmHitboxes   = []float64{1, 3.3, 3.3, 2.75, 4}
	phantasmOffsets    = [][]float64{{0, 1}, {0.3, 1}, {-0.3, 1}, {0, 2.75}, {0, 2.75}}
	chargeHitlagFrames = []float64{0.06, 0.08}
)

func basicChargeCanQueueAfter() int {
	return min(chargeFrames[action.ActionAttack], chargeFrames[action.ActionSwap])
}

func phantasmChargeCanQueueAfter(phaseStartOffset int) int {
	return phaseStartOffset + 1
}

func init() {
	chargeFrames = frames.InitAbilSlice(72)
	chargeFrames[action.ActionAttack] = 29
	chargeFrames[action.ActionSkill] = 48
	chargeFrames[action.ActionBurst] = 48
	chargeFrames[action.ActionDash] = 48
	chargeFrames[action.ActionJump] = 48
	chargeFrames[action.ActionSwap] = 28
	chargeFrames[action.ActionWalk] = 71

	phantasmFrames = frames.InitAbilSlice(105)
	phantasmFrames[action.ActionAttack] = 69
	phantasmFrames[action.ActionCharge] = 65
	phantasmFrames[action.ActionSkill] = phantasmHitmarks[0]
	phantasmFrames[action.ActionBurst] = phantasmHitmarks[0]
	phantasmFrames[action.ActionDash] = phantasmHitmarks[0]
	phantasmFrames[action.ActionJump] = phantasmHitmarks[0]
	phantasmFrames[action.ActionSwap] = phantasmHitmarks[0]
}

func (c *char) ActionStam(a action.Action, p map[string]int) float64 {
	if a != action.ActionCharge {
		return c.Character.ActionStam(a, p)
	}
	return 0
}

func (c *char) ActionStamina(a action.Action, p map[string]int) action.StaminaSpec {
	if a != action.ActionCharge {
		timing := action.StaminaConsumeOnExec
		if a == action.ActionDash {
			timing = action.StaminaConsumeByAbility
		}
		cost := c.Character.ActionStam(a, p)
		return action.StaminaSpec{
			Requirement: cost,
			Consume:     cost,
			Timing:      timing,
		}
	}
	if c.canTriggerPhantasm() {
		return action.StaminaSpec{
			Timing: action.StaminaConsumeByAbility,
		}
	}
	// Entering Slither is a hard prerequisite for any non-Phantasm charged-attack
	// route. Based on current in-game observation, Nefer needs roughly one second
	// worth of Slither stamina available to begin that route, but this threshold is
	// not consumed up front. Actual stamina consumption still happens only through
	// the Slither tick drain once Slither has non-zero duration.
	return action.StaminaSpec{
		Requirement: slitherStamTickCost * slitherActivationFrames,
		Timing:      action.StaminaConsumeByAbility,
	}
}

func (c *char) canTriggerPhantasm() bool {
	return c.StatusIsActive(shadowDanceKey) && c.phantasmCharges > 0 && c.Core.Player.Dew() > 0
}

func (c *char) phantasmActive() bool {
	return c.chargeRoute.phantasmEndFrame > c.Core.F
}

func (c *char) chargeRouteActive(src int) bool {
	return c.chargeRoute.src == src && c.Core.Player.Active() == c.Index() && c.Core.Player.CurrentState() == action.ChargeAttackState
}

func (c *char) chargeRouteInterrupted(src int) bool {
	if c.chargeRoute.src != src {
		return true
	}
	if c.chargeRouteActive(src) {
		return false
	}
	c.clearPhantasmChargeLoop()
	return true
}

func (c *char) slitherLoopInterrupted(src int) bool {
	if c.chargeRouteInterrupted(src) {
		return true
	}
	return c.chargeRoute.slitherSrc != src || !c.StatusIsActive(slitherKey)
}

func (c *char) clearSlither() {
	c.DeleteStatus(slitherKey)
	c.chargeRoute.slitherSrc = 0
}

func (c *char) clearPhantasmChargeLoop() {
	c.clearSlither()
	c.chargeRoute = chargeRouteState{}
}

// ChargeAttack uses `hold` as an explicit hold duration in frames.
//
// Route split:
//   - omitted: wait for dew during Shadow Dance when Lunar-Bloom is possible.
//   - hold=0: tap. If Phantasm is already available, execute the direct Phantasm CA.
//     Otherwise execute the no-hold ordinary CA route.
//   - hold>0: hold for exactly that many frames, capped to 150. If Phantasm is
//     already available, the result is identical to tap. Otherwise enter Slither
//     first. Slither then resolves into either Phantasm CA as soon as the Phantasm
//     condition becomes true or ordinary CA when the hold route ends.
//
// Ordinary CA is modeled as the no-hold Slither-release path. Workbook ordinary
// CA rows are currently interpreted as button-to-button timings for that full
// route rather than as release-only timings after a separate CA windup. The
// branch does not yet know how many of those frames belong to the embedded
// Slither-entry segment, so it currently assumes that contribution is 0f.
//
// The shared player ReadyCheck therefore gates non-Phantasm charge startup on
// the Slither-entry threshold: if there is not enough stamina to enter Slither,
// the ordinary CA route never begins.
func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	if hold, explicit := p["hold"]; explicit {
		if hold > 0 {
			return c.heldChargeAttack(p, min(hold, slitherMaxDuration))
		}
	} else if c.phantasmCharges > 0 && c.StatusIsActive(shadowDanceKey) && c.Core.Player.Dew() == 0 {
		possible := c.StatusIsActive(a4DewWindowKey)
		for _, u := range c.Core.Player.Chars() {
			possible = possible || u.Base.Element == attributes.Hydro
		}
		if possible {
			return c.heldChargeAttack(p, slitherMaxDuration)
		}
	}
	if c.canTriggerPhantasm() {
		return c.tapPhantasmChargeAttack(p)
	}
	c.clearPhantasmChargeLoop()
	c.labCharge(c.Core.F, "basic")
	return c.basicChargeAttack()
}

func (c *char) removeCharge(src int, next action.AnimationState) {
	if c.chargeRoute.src != src {
		return
	}
	if t := c.Core.Trace; t != nil {
		line := c.traceCharge(src, "end")
		line.Kind = "cancel"
		line.Key = "重击结束"
		if next == action.DashState {
			line.State = "dash"
			line.Note = "闪避衔接 · " + line.Note
		}
		if c.chargeRoute.slitherSrc == src {
			line.State = "cancel"
			line.Note = "等待已取消 · " + line.Note
		}
		t.Put(line)
	}
	if next == action.DashState && c.chargeRoute.cancelSecondHit != nil {
		c.chargeRoute.cancelSecondHit()
	}
	c.clearPhantasmChargeLoop()
}

// A late cancel keeps both personal hits. The next charged input in the
// repeated combo starts winding up during the dash (timing approximation).
func phantasmCancelFrame(next action.Action, p map[string]int) int {
	if next == action.ActionDash && p["late_dash"] == 1 {
		return phantasmHitmarks[3]
	}
	return phantasmFrames[next]
}

func (c *char) chargeOverlap(p map[string]int) int {
	switch c.Core.Player.CurrentState() {
	case action.NormalAttackState, action.BurstState:
		return chargeWindup
	case action.SkillState:
		// Optional replay experiment. A charge held through the previous E
		// may have completed its windup. Keep the E lock, dew requirement
		// and the ordinary Slither path intact. Never infer this from E alone.
		if p["continue_hold"] == 1 && c.canTriggerPhantasm() {
			return chargeWindup
		}
	}
	if p["late_dash"] == 1 && p["buffer"] == 1 {
		return chargeWindup
	}
	return 0
}

func (c *char) tapPhantasmChargeAttack(p map[string]int) (action.Info, error) {
	earlyCancel := p["early_cancel"] != 0
	c.clearPhantasmChargeLoop()
	src := c.Core.F
	c.labCharge(src, "phantasm_windup")
	c.chargeRoute.src = src
	windup := c.chargeOverlap(p)
	c.QueueCharTask(func() {
		c.startPhantasmPhase(src, earlyCancel)
	}, chargeWindup-windup)

	return action.Info{
		Frames: func(next action.Action) int {
			return chargeWindup - windup + phantasmCancelFrame(next, p)
		},
		AnimationLength: chargeWindup - windup + phantasmAnimationLength,
		CanQueueAfter:   chargeWindup - windup + 1,
		State:           action.ChargeAttackState,
		OnRemoved:       func(next action.AnimationState) { c.removeCharge(src, next) },
	}, nil
}

func (c *char) heldChargeAttack(p map[string]int, slitherDuration int) (action.Info, error) {
	// If Phantasm is already available, hold and tap intentionally collapse to the
	// same direct Phantasm route. The only difference between tap and hold is the
	// Slither prefix used while waiting for either Phantasm or the ordinary release.
	earlyCancel := p["early_cancel"] != 0

	if c.canTriggerPhantasm() {
		return c.tapPhantasmChargeAttack(p)
	}

	c.clearPhantasmChargeLoop()
	src := c.Core.F
	windup := c.chargeOverlap(p)
	c.labCharge(src, "held_windup")
	c.chargeRoute.src = src
	c.QueueCharTask(func() {
		if c.chargeRouteInterrupted(src) {
			return
		}
		c.startSlitherPhase(src, earlyCancel)
	}, max(1, chargeWindup-windup))
	c.QueueCharTask(func() {
		c.finishHeldCharge(src, earlyCancel)
	}, chargeWindup-windup+slitherDuration)

	return action.Info{
		Frames: func(next action.Action) int {
			if c.phantasmActive() {
				return c.chargeRoute.phantasmStartFrame - src + phantasmCancelFrame(next, p)
			}
			if c.chargeRoute.releaseStartFrame > 0 {
				return c.chargeRoute.releaseStartFrame - src + chargeFrames[next]
			}
			// Do not execute a queued dash (or swap) while still waiting for dew.
			return chargeWindup - windup + slitherDuration + chargeFrames[next]
		},
		AnimationLength: chargeWindup - windup + slitherDuration + phantasmFrames[action.InvalidAction],
		CanQueueAfter:   chargeWindup - windup + 1,
		State:           action.ChargeAttackState,
		OnRemoved:       func(next action.AnimationState) { c.removeCharge(src, next) },
	}, nil
}

func (c *char) startSlitherPhase(src int, earlyCancel bool) {
	if !c.chargeRouteActive(src) {
		return
	}
	if c.StatusIsActive(slitherKey) {
		return
	}
	c.labCharge(src, "slither")
	c.AddStatus(slitherKey, -1, false)
	c.chargeRoute.slitherSrc = src
	c.QueueCharTask(c.slitherTickTask(src, earlyCancel), 0)
}

func (c *char) slitherTickTask(src int, earlyCancel bool) func() {
	return func() {
		if c.slitherLoopInterrupted(src) {
			return
		}
		if t := c.Core.Trace; t != nil && t.Values() {
			line := c.traceCharge(src, "retry")
			line.Kind = "retry"
			t.Put(line)
		}
		if c.canTriggerPhantasm() {
			c.triggerPhantasmFromLoop(src, earlyCancel)
			return
		}
		if c.phantasmActive() {
			c.clearSlither()
			return
		}

		req := slitherStamTickCost * (1 + c.Core.Player.StamPercentMod(action.ActionCharge))
		if req < 0 {
			req = 0
		}
		if c.Core.Player.Stam < req {
			c.finishHeldCharge(src, earlyCancel)
			return
		}

		c.Core.Player.UseStam(req, action.ActionWait)
		c.absorbSeedsOfDeceit()
		c.QueueCharTask(c.slitherTickTask(src, earlyCancel), max(slitherMoveInterval, slitherStamInterval))
	}
}

// finishHeldCharge resolves the non-Phantasm hold path into the same ordinary
// CA release used by the tap route. At this point the only difference from an
// immediate ordinary CA is the Slither prefix that already happened.
func (c *char) finishHeldCharge(src int, earlyCancel bool) {
	// A timeout from a previous hold must never clear a later charge.
	if c.chargeRoute.slitherSrc != src || c.chargeRouteInterrupted(src) || c.phantasmActive() || c.chargeRoute.releaseStartFrame > 0 {
		return
	}
	if c.canTriggerPhantasm() {
		c.triggerPhantasmFromLoop(src, earlyCancel)
		return
	}
	c.clearSlither()
	c.startBasicChargeRelease(src)
}

func (c *char) triggerPhantasmFromLoop(src int, earlyCancel bool) {
	if !c.chargeRouteActive(src) || !c.canTriggerPhantasm() {
		return
	}

	c.clearSlither()
	c.startPhantasmPhase(src, earlyCancel)
	phaseStartOffset := c.chargeRoute.phantasmStartFrame - src
	c.Core.Player.SetActionLength(c.chargeRoute.phantasmEndFrame-src, phantasmChargeCanQueueAfter(phaseStartOffset))
}

func (c *char) startPhantasmPhase(src int, earlyCancel bool) {
	if c.chargeRoute.src != src {
		return
	}
	if t := c.Core.Trace; t != nil {
		defer t.Push(c.traceCharge(src, "check"))()
	}
	if !c.canTriggerPhantasm() {
		c.labCharge(src, "unavailable")
		return
	}
	c.traceCharges(src, c.phantasmCharges-1, "幻戏发动")
	c.phantasmCharges--
	c.labCharge(src, "phantasm")
	c.chargeRoute.phantasmStartFrame = c.Core.F
	c.chargeRoute.phantasmEndFrame = c.Core.F + phantasmAnimationLength
	c.queuePhantasmPerformance(src, earlyCancel)
	c.QueueCharTask(func() {
		if c.chargeRoute.src != src {
			return
		}
		c.chargeRoute.phantasmStartFrame = 0
		c.chargeRoute.phantasmEndFrame = 0
	}, phantasmAnimationLength)
}

func (c *char) startBasicChargeRelease(src int) {
	if c.chargeRoute.src != src {
		return
	}
	c.labCharge(src, "basic")
	c.chargeRoute.releaseStartFrame = c.Core.F
	c.queueBasicChargeRelease()
	offset := c.chargeRoute.releaseStartFrame - src
	c.Core.Player.SetActionLength(offset+chargeFrames[action.InvalidAction], offset+basicChargeCanQueueAfter())
}

func (c *char) basicChargeAttack() (action.Info, error) {
	c.clearPhantasmChargeLoop()
	c.queueBasicChargeRelease()

	return action.Info{
		Frames:          frames.NewAbilFunc(chargeFrames),
		AnimationLength: chargeFrames[action.InvalidAction],
		CanQueueAfter:   basicChargeCanQueueAfter(),
		State:           action.ChargeAttackState,
	}, nil
}

func (c *char) queueBasicChargeRelease() {
	ai := info.AttackInfo{
		ActorIndex:       c.Index(),
		Abil:             "Charge Attack",
		AttackTag:        attacks.AttackTagExtra,
		ICDTag:           attacks.ICDTagNone,
		ICDGroup:         attacks.ICDGroupDefault,
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Dendro,
		Durability:       25,
		HitlagFactor:     0.01,
		HitlagHaltFrames: 0.07 * 60,
		Mult:             charge[c.TalentLvlAttack()],
	}

	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1}, 3),
		chargeHitmark,
		chargeHitmark,
	)
	c.QueueCharTask(c.absorbSeedsOfDeceit, chargeHitmark)
}

func (c *char) queuePhantasmPerformance(src int, earlyCancel bool) {
	c.QueueCharTask(func() {
		if c.chargeRoute.src != src {
			return
		}
		if t := c.Core.Trace; t != nil {
			defer t.Push(c.traceCharge(src, "pay"))()
		}
		c.Core.Player.ConsumeDew(1)
		c.absorbSeedsOfDeceit()
	}, phantasmConsumeDewFrame)

	neferHit1 := info.AttackInfo{
		ActorIndex:       c.Index(),
		Abil:             "Phantasm Performance (Nefer 1)",
		AttackTag:        attacks.AttackTagExtra,
		ICDTag:           attacks.ICDTagNone,
		ICDGroup:         attacks.ICDGroupDefault,
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Dendro,
		Durability:       25,
		HitlagFactor:     0.01,
		HitlagHaltFrames: chargeHitlagFrames[0] * 60,
		Mult:             phantasm_nefer_1_att[c.TalentLvlSkill()],
		FlatDmg:          c.Stat(attributes.EM) * phantasm_nefer_1_em[c.TalentLvlSkill()],
	}

	neferHit2 := neferHit1
	neferHit2.Abil = "Phantasm Performance (Nefer 2)"
	neferHit2.HitlagHaltFrames = chargeHitlagFrames[1] * 60
	neferHit2.Mult = phantasm_nefer_2_att[c.TalentLvlSkill()]
	neferHit2.FlatDmg = c.Stat(attributes.EM) * phantasm_nefer_2_em[c.TalentLvlSkill()]

	shadeHit1 := info.AttackInfo{
		ActorIndex:       c.Index(),
		Abil:             "Phantasm Performance (Shade 1)",
		AttackTag:        attacks.AttackTagDirectLunarBloom,
		ICDTag:           attacks.ICDTagNone,
		ICDGroup:         attacks.ICDGroupDefault,
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Dendro,
		UseEM:            true,
		HitlagFactor:     0.01,
		IgnoreDefPercent: 1,
		Mult:             phantasm_shade_1_em[c.TalentLvlSkill()] + c.c1ShadeScaleBonus(),
	}

	shadeHit2 := shadeHit1
	shadeHit2.Abil = "Phantasm Performance (Shade 2)"
	shadeHit2.Mult = phantasm_shade_2_em[c.TalentLvlSkill()] + c.c1ShadeScaleBonus()

	shadeHit3 := shadeHit1
	shadeHit3.Abil = "Phantasm Performance (Shade 3)"
	shadeHit3.HitlagHaltFrames = 0.08 * 60
	shadeHit3.Mult = phantasm_shade_3_em[c.TalentLvlSkill()] + c.c1ShadeScaleBonus()

	// Dash cancels Nefer's second strike, never the three independent shade hits.
	skipSecond := earlyCancel
	c.chargeRoute.cancelSecondHit = func() { skipSecond = true }
	if !earlyCancel {
		c.c6Charge(&neferHit2)
	}
	phantasmHits := []*info.AttackInfo{&neferHit1, &shadeHit1, &shadeHit2, &neferHit2, &shadeHit3}
	for i, ai := range phantasmHits {
		c.Core.Tasks.Add(func() {
			if ai == &neferHit2 && skipSecond {
				return
			}
			ai.Mult *= c.phantasmVeilBonus()
			ai.FlatDmg *= c.phantasmVeilBonus()

			offset := info.Point{X: phantasmOffsets[i][0], Y: phantasmOffsets[i][1]}
			c.Core.QueueAttack(*ai,
				combat.NewCircleHitOnTarget(c.Core.Combat.Player(), offset, phantasmHitboxes[i]),
				0,
				0)
		}, phantasmHitmarks[i])
	}
}
