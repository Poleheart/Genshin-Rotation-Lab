package sandrone

import (
	"fmt"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	chargeEndFrames      []int
	chargeFirstTick      = 18
	overdriveFirstTick   = 21
	sweepingFireTickRate = []int{24, 18, 25, 15, 18, 24, 18, 18, 22, 18, 18, 24, 18, 18, 24, 18, 18, 24, 18, 18, 24, 18, 18, 24}
	beamTickRate         = 60
)

func init() {
	chargeEndFrames = frames.InitAbilSlice(20) // CA -> N1/CA
	chargeEndFrames[action.ActionAttack] = 2
	chargeEndFrames[action.ActionCharge] = 28
	chargeEndFrames[action.ActionSkill] = 0
	chargeEndFrames[action.ActionBurst] = 0
	chargeEndFrames[action.ActionDash] = 0
	chargeEndFrames[action.ActionJump] = 0
	chargeEndFrames[action.ActionWalk] = 16
	chargeEndFrames[action.ActionSwap] = 1
}

// Charged Attack
// Summons the Facilitatrice Automatisee Generaliste Interactive et Omnitache, or "Fagio," and
// switches it to Decoding mode: Unleashes a sweeping fire attack on enemies in front, as well as
// periodically fires condensed beams, dealing AoE Cryo DMG.
//
// Radiance: Stellar Glimmer: The condensed beams will instead deal AoE Cryo DMG that is considered
// the corresponding Stellar Glimmer reaction DMG.
//
// While in Decoding mode, Fagio's Decoding Power will continuously increase. Firing condensed beams
// will also further increase its Decoding Power.
//
// When Fagio's Decoding Power reaches the maximum of 100 points, it switches to Power Overdrive
// mode, in which it fires at opponents with longer intervals, dealing Cryo DMG. It will be unable
// to switch to Decoding mode at this time.
//
// When not in Decoding mode, Fagio's Decoding Power gradually decreases. When Sandrone is
// off-field, she will focus on maintaining Fagio, causing its Decoding Power to decrease at 300%
// the original rate.
//
// Fagio exits Power Overdrive mode when its Decoding Power has decreased to under 50.
func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	windup := 0
	switch c.Core.Player.CurrentState() {
	// other states have windup included in the endlag animation
	case action.Idle, action.JumpState, action.DashState, action.SwapState:
		windup = 25
	}
	beams, hasBeams := p["beams"]
	hold, hasFrames := p["frames"]
	if hasBeams && hasFrames {
		return action.Info{}, fmt.Errorf("重击段数和持续帧数不能同时指定")
	}
	if !hasBeams {
		beams = c.caMaxBeams
	}
	if beams < 1 || beams > c.caMaxBeams {
		return action.Info{}, fmt.Errorf("桑多涅重击冷凝射线段数需在 1 至 %d 之间", c.caMaxBeams)
	}
	if hasFrames && (hold < 1 || hold > 10800) {
		return action.Info{}, fmt.Errorf("重击持续帧数需在 1 至 10800 之间")
	}
	if !hasFrames {
		hold = beams * beamTickRate
	}
	c.caToBeams = !hasFrames
	c.caShots = 0
	c.caBeamsRemaining = beams
	c.caLength = hold
	c.currSweepingFireTick = 0
	c.c2OnCAStart()
	c.c6OnCaStart()
	start := c.Core.F
	first := windup + chargeFirstTick
	if c.currFagio == stateOverdriveIdle {
		first = windup + overdriveFirstTick
	}
	src := start + first
	c.caSrc = src
	c.Core.Tasks.Add(func() {
		if c.caSrc != src {
			return
		}
		if c.currFagio == stateOverdriveIdle {
			c.currFagio = stateOverdriveCharge
			c.overdriveTicker(src)
		} else {
			c.currFagio = stateDecoding
			c.sweepingFireTicker(src)
			// The attached modifier has an interval, no immediate TriggerThinkInterval.
			c.Core.Tasks.Add(func() { c.gainHeatTicker(src) }, 12)
			c.Core.Tasks.Add(func() { c.beamTicker(src) }, beamTickRate)
		}
	}, first)
	c.Core.Tasks.Add(func() { c.exitCA(src) }, first+hold+1)
	return action.Info{
		Frames:          func(next action.Action) int { return first + c.caLength + 1 + chargeEndFrames[next] },
		AnimationLength: first + hold + 1 + chargeEndFrames[action.ActionCharge],
		CanQueueAfter:   first,
		State:           action.ChargeAttackState,
		OnPoiseBreak: func() bool {
			if c.caSrc != src {
				return false
			}
			c.exitCA(src)
			return true
		},
	}, nil
}

// Stale tasks from a previous hold must never stop a later one.
func (c *char) exitCA(src int) {
	if c.caSrc != src {
		return
	}
	c.caLength = c.Core.F - src - 1
	c.caSrc = -1
	if c.currFagio == stateOverdriveCharge {
		c.currFagio = stateOverdriveIdle
	} else {
		c.currFagio = stateIdle
	}
	c.Core.Player.SetActionLength(c.Core.F-c.Core.Player.CurrentStateStart()+chargeEndFrames[action.ActionCharge], 0)
}

func (c *char) sweepingFireTicker(src int) {
	if c.caSrc != src {
		return
	}

	if c.currFagio != stateDecoding {
		return
	}

	if c.caLength+c.caSrc < c.Core.F {
		return
	}

	c.fireSweep(chargeSweep[c.TalentLvlAttack()])

	delay := sweepingFireTickRate[c.currSweepingFireTick]
	c.currSweepingFireTick += 1
	c.currSweepingFireTick %= len(sweepingFireTickRate)
	c.Core.Tasks.Add(func() { c.sweepingFireTicker(src) }, delay)
}

func (c *char) overdriveTicker(src int) {
	if c.caSrc != src {
		return
	}

	if c.currFagio != stateOverdriveCharge {
		return
	}

	if c.caLength+c.caSrc < c.Core.F {
		return
	}

	c.fireOverdrive(chargeOverdrive[c.TalentLvlAttack()])

	delay := 24
	c.Core.Tasks.Add(func() { c.overdriveTicker(src) }, delay)
}

func (c *char) beamTicker(src int) {
	if c.caSrc != src {
		return
	}

	if c.currFagio != stateDecoding {
		return
	}

	if c.caLength+c.caSrc < c.Core.F {
		return
	}

	c.fireBeam(chargeBeam[c.TalentLvlAttack()])

	c.caShots++
	c.addDecode(170)
	// UNIQUE_MarionetteForceSet100 is removed on its 0.25 s tick or by E.
	if c.caShots == c.caMaxBeams && c.decode < maxDecode {
		c.ArmChargeCap(15, nil)
	}

	if c.currFagio != stateDecoding {
		return
	}

	c.caBeamsRemaining -= 1
	if c.caToBeams && c.caBeamsRemaining <= 0 {
		c.Core.Tasks.Add(func() { c.exitCA(src) }, 1)
		return
	}

	c.Core.Tasks.Add(func() { c.beamTicker(src) }, beamTickRate)
}

// The team driver ticks every 0.5 s, excluding charging and skill maintenance.
func (c *char) coolTick() {
	active := c.Core.Player.Active() == c.Index()
	if c.caSrc < 0 && (!active || c.Core.Player.CurrentState() != action.SkillState) {
		amount := 25
		if !active {
			amount *= 3
		}
		c.reduceDecode(amount)
	}
	c.Core.Tasks.Add(c.coolTick, 30)
}

func (c *char) gainHeatTicker(src int) {
	if c.caSrc != src || c.currFagio != stateDecoding || c.Core.F > src+c.caLength {
		return
	}
	c.addDecode(32)
	if c.currFagio == stateDecoding {
		c.Core.Tasks.Add(func() { c.gainHeatTicker(src) }, 12)
	}
}

func (c *char) finishPendingCap() {
	if c.forceCapAt == 0 {
		return
	}
	c.forceCapAt = 0
	c.setDecode(maxDecode)
}

func (c *char) addDecode(amt int) { c.setDecode(c.decode + amt/c.c1DecoderGainDiv()) }

func (c *char) setDecode(next int) {
	before := c.decode
	c.decode = min(maxDecode, max(0, next))
	if before == c.decode {
		return
	}
	if c.Core.Flags.LogDebug {
		c.Core.Log.NewEvent(fmt.Sprintf("Gained %.2f Decode (%.2f)", float64(c.decode-before)/10, float64(c.decode)/10), glog.LogCharacterEvent, c.Index())
	}
	// The overload applier starts at 99.5 in the team driver. Keep the
	// fractional counter for the next actual loss, capped at 100.
	if c.currFagio == stateOverdriveCharge || c.currFagio == stateOverdriveIdle || !c.transitionReady(true) {
		return
	}
	if c.Core.Flags.LogDebug {
		c.Core.Log.NewEvent("Enter Overdrive", glog.LogCharacterEvent, c.Index())
	}
	if c.currFagio != stateDecoding {
		c.currFagio = stateOverdriveIdle
		return
	}
	c.currFagio = stateOverdriveCharge
	if c.blueprintCharge {
		return
	}
	src := c.caSrc
	if c.caToBeams {
		c.Core.Tasks.Add(func() { c.exitCA(src) }, 1)
	} else {
		c.Core.Tasks.Add(func() { c.overdriveTicker(src) }, overdriveFirstTick)
	}
}

func (c *char) reduceDecode(amt int) {
	if c.decode <= 0 {
		return
	}

	start := c.decode
	c.decode -= amt

	if c.currFagio == stateOverdriveIdle && c.transitionReady(false) {
		c.currFagio = stateIdle
		if c.Core.Flags.LogDebug {
			c.Core.Log.NewEvent("Exit Overdrive", glog.LogCharacterEvent, c.Index())
		}
	}

	if c.decode < 0 {
		c.decode = 0
	}

	if c.Core.Flags.LogDebug {
		c.Core.Log.NewEvent(fmt.Sprintf("Reduced %.2f Decode (%.2f)", float64(max(0, start-c.decode))/10, float64(c.decode)/10), glog.LogCharacterEvent, c.Index())
	}

	actualAmt := start - c.decode
	c.a1OnDecreaseDecode(actualAmt)
}

// Single-dummy measurements are to the target's near surface: ~20 m while
// decoding and ~14 m in overdrive. Use the attack type at emission so a
// pending beam keeps its reach across the transition. Sweep and C6 share
// the measured beam estimate until they can be isolated.
const (
	sweepingFireLength   = 20.0
	condensedBeamLength  = 20.0
	powerOverdriveLength = 14.0
	clusterBeamLength    = 20.0
)

// The character is the midpoint of the near edge, not the box center.
func (c *char) chargePattern(length float64) info.AttackPattern {
	return combat.NewBoxHitOnTarget(c.Core.Combat.Player(), nil, 3, length)
}

func (c *char) fireSweep(mult float64) {
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Sweeping Fire",
		AttackTag:  attacks.AttackTagExtra,
		ICDTag:     attacks.ICDTagSandroneExtraAttackSweepingFire,
		ICDGroup:   attacks.ICDGroupSandroneSweepingFire,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Cryo,
		Durability: 25,
		Mult:       mult,
	}

	ap := c.chargePattern(sweepingFireLength)

	c.Core.QueueAttack(ai, ap, 0, 0)
}

func (c *char) fireOverdrive(mult float64) {
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Power Overdrive",
		AttackTag:  attacks.AttackTagExtra,
		ICDTag:     attacks.ICDTagSandroneExtraAttackSweepingFire,
		ICDGroup:   attacks.ICDGroupSandroneSweepingFire,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Cryo,
		Durability: 25,
		Mult:       mult,
	}

	ap := c.chargePattern(powerOverdriveLength)
	c.Core.QueueAttack(ai, ap, 0, 10)
}

func (c *char) fireBeam(mult float64) {
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Condensed Beam",
		AttackTag:  attacks.AttackTagExtra,
		ICDTag:     attacks.ICDTagSandroneExtraAttackLaser, ICDGroup: attacks.ICDGroupDefault,
		Element: attributes.Cryo, Durability: 25, Mult: mult,
	}
	cb := c.PrepareChargeBeam(&ai)
	ap := c.chargePattern(condensedBeamLength)

	c.Core.QueueAttack(ai, ap, 0, 0, cb)
}

// PrepareChargeBeam supplies only the character-specific part of a beam.
func (c *char) PrepareChargeBeam(ai *info.AttackInfo) info.AttackCBFunc {
	ai.AdditionalTags = []attacks.AttackTag{attacks.AttackTagSandroneBeam}
	ai.StrikeType = attacks.StrikeTypeBlunt
	ai.PoiseDMG = 45
	level := c.TalentLvlAttack()
	scale := ai.Mult / chargeBeam[level]
	c.toStellar(ai, chargeBeamSSC[level]*scale, chargeBeamSSw[level]*scale)
	c.c2OnBeam()
	c.c6OnBeam()
	return c.particleCB
}

// The last beam completes a team resource effect, even after a normal release.
// Skill consumes it immediately, invalidating the scheduled callback.
func (c *char) ArmChargeCap(delay int, onCap func()) {
	end := c.Core.F + delay
	c.forceCapAt = end
	c.Core.Tasks.Add(func() {
		if c.forceCapAt == end {
			c.finishPendingCap()
			if onCap != nil {
				onCap()
			}
		}
	}, delay)
}

// The graph owns timing and power changes. The native character remains the
// single owner of Fagio, so E, Q, A1 and constellations read the same state.
func (c *char) BindCharge(transition func(int, bool) bool, beforeSkill func(), overlay func(int) int) {
	c.blueprintCharge = true
	c.chargeTransition = transition
	c.beforeSkill = beforeSkill
	c.chargeOverlay = overlay
}

func (c *char) transitionReady(enter bool) bool {
	if c.chargeTransition != nil {
		return c.chargeTransition(max(0, c.decode), enter)
	}
	if enter {
		return c.decode >= maxDecode-5
	}
	return c.decode <= maxDecode/2
}
func (c *char) StartCharge() {
	c.c2OnCAStart()
	c.c6OnCaStart()
}
func (c *char) SetChargeMode(mode int) {
	switch mode {
	case 1:
		c.currFagio = stateDecoding
	case 2:
		c.currFagio = stateOverdriveCharge
	default:
		if c.currFagio == stateOverdriveCharge || c.currFagio == stateOverdriveIdle {
			c.currFagio = stateOverdriveIdle
		} else {
			c.currFagio = stateIdle
		}
	}
}
func (c *char) SetChargePower(power int) {
	if power < c.decode {
		c.reduceDecode(c.decode - power)
	} else {
		c.setDecode(power)
	}
}
func (c *char) ChargePower() int { return c.decode }
func (c *char) FireChargeHit(mult float64, beam, overdrive bool) {
	switch {
	case overdrive:
		c.fireOverdrive(mult)
	case beam:
		c.fireBeam(mult)
	default:
		c.fireSweep(mult)
	}
}
