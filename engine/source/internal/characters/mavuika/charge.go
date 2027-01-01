package mavuika

import (
	"errors"
	"math"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	chargeFrames          []int
	bikeChargeFrames      []int
	bikeChargeFinalFrames []int
)

// Minimum CA time before CAF anim is 50f
var (
	bikeChargeAttackMinimumDuration = 50
	bikeChargeAttackStartupHitmark  = 35
)

// Maximum CA time before CAF anim is 375f
var (
	bikeChargeAttackMaximumDuration = 375
	bikeChargeFinalHitmark          = 45
)

const (
	chargeHitmark                = 79
	bikeChargeAttackICD          = 42  // Minimum time between CA hits
	bikeChargeAttackSpinFrames   = 45  // One revolution every ~45f
	bikeChargeAttackHitboxRadius = 3   // Placeholder
	bikeChargeAttackSpinOffset   = 4.0 // Estimated center of hitbox from Mav origin
	maxBufferedBikeChargeFrames  = 15
	cdcLockoutStatus             = "mavuika-cdc-lockout"
)

func init() {
	chargeFrames = frames.InitAbilSlice(99)
	chargeFrames[action.ActionAttack] = 98
	chargeFrames[action.ActionCharge] = 98
	chargeFrames[action.ActionDash] = chargeHitmark
	chargeFrames[action.ActionJump] = chargeHitmark
	chargeFrames[action.ActionSkill] = 98 // TODO 99 for tap E, 97 for hold E, 97 for recast E
	chargeFrames[action.ActionWalk] = 98

	// These static counts are rarely used. Zero values will cancel on the dynamic hitmark. Actions not listed will queue into CAF
	bikeChargeFrames = frames.InitAbilSlice(bikeChargeAttackMinimumDuration + bikeChargeFinalHitmark)
	bikeChargeFrames[action.ActionCharge] = 0
	bikeChargeFrames[action.ActionBurst] = 0
	bikeChargeFrames[action.ActionSkill] = 0
	bikeChargeFrames[action.ActionDash] = 0
	bikeChargeFrames[action.ActionJump] = 0
	bikeChargeFrames[action.ActionSwap] = 0

	bikeChargeFinalFrames = frames.InitAbilSlice(74) // CAF -> NA
	bikeChargeFinalFrames[action.ActionWalk] = 73
	bikeChargeFinalFrames[action.ActionBurst] = bikeChargeFinalHitmark
	bikeChargeFinalFrames[action.ActionDash] = bikeChargeFinalHitmark
	bikeChargeFinalFrames[action.ActionJump] = bikeChargeFinalHitmark
	bikeChargeFinalFrames[action.ActionSwap] = bikeChargeFinalHitmark
	bikeChargeFinalFrames[action.ActionSkill] = bikeChargeFinalHitmark
}

// Charge state struct
type ChargeState struct {
	StartFrame      int
	cAtkFrames      int
	skippedWindupF  int
	LastHit         map[info.TargetKey]int
	FacingDirection float64
	srcFrame        int
}

func (c *char) ChargeAttack(p map[string]int) (action.Info, error) {
	if c.armamentState == bike && c.nightsoulState.HasBlessing() {
		return c.BikeCharge(p)
	}
	if c.Core.Player.CurrentState() == action.DashState && c.chargeCancel {
		return action.Info{}, errors.New("can only cancel a dash with a biked charge")
	}
	ai := info.AttackInfo{
		ActorIndex:         c.Index(),
		Abil:               "Charge",
		AttackTag:          attacks.AttackTagExtra,
		ICDTag:             attacks.ICDTagNormalAttack,
		ICDGroup:           attacks.ICDGroupDefault,
		StrikeType:         attacks.StrikeTypeBlunt,
		PoiseDMG:           120.0,
		Element:            attributes.Physical,
		Durability:         25,
		Mult:               charge[c.TalentLvlAttack()],
		HitlagHaltFrames:   0.15 * 60,
		HitlagFactor:       0.01,
		CanBeDefenseHalted: true,
	}

	c.Core.QueueAttack(
		ai,
		combat.NewCircleHitOnTarget(
			c.Core.Combat.Player(),
			info.Point{Y: 0.3},
			3.3,
		),
		chargeHitmark,
		chargeHitmark,
	)

	return action.Info{
		Frames:          frames.NewAbilFunc(chargeFrames),
		AnimationLength: chargeFrames[action.InvalidAction],
		CanQueueAfter:   chargeHitmark,
		State:           action.ChargeAttackState,
	}, nil
}

// Relative to bike charge start with no windup skip, Mav is unable to cdc
// between 79 and 87f (inclusive), and every rotation thereafter
// This only applies if mav is actively spinning, not if she goes into a finisher.
func (c *char) cdcLockout(src int) {
	if c.caState.StartFrame != src {
		return
	}
	c.AddStatus(cdcLockoutStatus, 87-79+1, true)

	c.QueueCharTask(func() {
		c.cdcLockout(src)
	}, bikeChargeAttackSpinFrames)
}

// This starts the CA, then goes to a loop handler for duration calc
func (c *char) BikeCharge(p map[string]int) (action.Info, error) {
	// Parameters for tuning CA
	durationCA := p["hold"]
	final := p["final"]
	bufferedFrames, ok := p["buffered"]
	if !ok {
		bufferedFrames = maxBufferedBikeChargeFrames
	}

	// Check if a continuing CA or new
	skippedWindupFrames := 0
	segmented := true
	if c.Core.Player.CurrentState() != action.ChargeAttackState || c.caState.StartFrame == 0 {
		segmented = false
		startFrame := c.Core.F
		dir := c.Core.Combat.PrimaryTarget().Pos().Sub(c.Core.Combat.Player().Pos())
		c.caState = ChargeState{
			StartFrame:      startFrame,
			LastHit:         make(map[info.TargetKey]int),
			FacingDirection: -math.Atan2(dir.X, dir.Y) * 180 / math.Pi,
		}
		skippedWindupFrames = c.GetSkippedWindupFrames(bufferedFrames)
		// If the full windup is not skipped, mav's ca windup will proc n0 abilities like Yelan/XQ
		if skippedWindupFrames < 15 {
			c.Core.Events.Emit(event.OnStateChange, action.NormalAttackState, action.NormalAttackState, false)
		}
		c.caState.skippedWindupF = skippedWindupFrames // Used for syncing CA frames on CA hook

		c.DeleteStatus(cdcLockoutStatus)
		c.QueueCharTask(func() {
			c.cdcLockout(startFrame)
		}, 79-skippedWindupFrames)
	}

	c.caState.srcFrame = c.Core.F
	src := c.caState.srcFrame
	nightSoulDuration := c.GetRemainingNightSoulDuration()
	if final == 1 {
		return c.BikeChargeAttackFinal(0, skippedWindupFrames, segmented)
	}

	// Predict only when another input can be queued. The player may move
	// or the target may leave, enter or be replaced before this instant.
	prev := c.caState.cAtkFrames
	limit := min(bikeChargeAttackMaximumDuration, prev+nightSoulDuration)
	if durationCA > 0 && segmented {
		durationCA = min(durationCA, bikeChargeAttackSpinFrames)
	} else {
		target := c.Core.Combat.PrimaryTarget()
		earliest := max(prev+1, bikeChargeAttackStartupHitmark)
		if last, ok := c.caState.LastHit[target.Key()]; ok {
			earliest = max(earliest, last+bikeChargeAttackICD)
		}
		at := c.bikeContact(target, earliest)
		if at < 0 {
			durationCA = maxBufferedBikeChargeFrames + 2
		} else {
			durationCA = at - prev
		}
	}
	c.caState.cAtkFrames = min(prev+durationCA, limit)
	durationCA = max(0, c.caState.cAtkFrames-prev-skippedWindupFrames)
	if c.caState.cAtkFrames >= limit {
		return c.BikeChargeAttackFinal(durationCA, skippedWindupFrames, segmented)
	}

	// Start queue CAF for invalid actions
	// Check if bike angle is in spot where CAF has delay, 15f window (used for CAF queue)
	currentBikeSpinFrame := c.caState.cAtkFrames % bikeChargeAttackSpinFrames
	newMinSpinDuration := GetCAFDelay(currentBikeSpinFrame)
	c.scheduleBikeSweep(durationCA+newMinSpinDuration, prev+skippedWindupFrames)

	c.QueueCharTask(func() {
		if c.caState.srcFrame != src {
			return
		}
		c.finishBikeCharge(0, 0, true, true)
	}, durationCA+1)

	return action.Info{
		Frames: func(next action.Action) int {
			f := bikeChargeFrames[next]

			if f == 0 {
				f = durationCA
			} else {
				f = durationCA + newMinSpinDuration + bikeChargeFinalFrames[next]
			}
			return f
		},
		AnimationLength: durationCA + newMinSpinDuration + bikeChargeFinalFrames[action.InvalidAction],
		CanQueueAfter:   durationCA,
		Segmented:       segmented,
		State:           action.ChargeAttackState,
		OnRemoved: func(next action.AnimationState) {
			if next != action.ChargeAttackState {
				c.caState = ChargeState{}
			}
		},
	}, nil
}

// All contacts, including those on newly spawned bodies, use the live
// positions and the same discrete angle convention as the blueprint.
func (c *char) bikeContact(t info.Target, first int) int {
	if t == nil || !t.IsAlive() {
		return -1
	}
	circle, ok := t.Shape().(*info.Circle)
	if !ok {
		return -1
	}
	d := t.Pos().Sub(c.Core.Combat.Player().Pos())
	return int(info.OrbitContact(d.X, d.Y, circle.Radius(), bikeChargeAttackSpinOffset, bikeChargeAttackHitboxRadius,
		c.caState.FacingDirection, 9, 7, 15, 14, float64(first), 1))
}

// Sample each live target on each active spin frame. Never reserve a hit,
// its cooldown or its damage in advance. A replacement has its own key.
func (c *char) scheduleBikeSweep(frames, start int) {
	src, chain := c.caState.srcFrame, c.caState.StartFrame
	end := start + frames
	phase := max(start+1, bikeChargeAttackStartupHitmark)
	if phase > end {
		return
	}
	var tick func()
	tick = func() {
		if c.caState.srcFrame != src || c.caState.StartFrame != chain ||
			c.Core.Player.Active() != c.Index() || c.armamentState != bike ||
			c.Core.Player.CurrentState() != action.ChargeAttackState {
			return
		}
		collide := func(t info.Target) {
			if t == nil || !t.IsAlive() {
				return
			}
			key := t.Key()
			if last, hit := c.caState.LastHit[key]; hit && phase-last < bikeChargeAttackICD {
				return
			}
			if c.bikeContact(t, phase) != phase {
				return
			}
			c.caState.LastHit[key] = phase
			c.Core.QueueAttack(c.GetBikeChargeAttackAttackInfo(), combat.NewSingleTargetHit(key), 0, 0)
		}
		for _, t := range c.Core.Combat.Enemies() {
			collide(t)
		}
		for _, g := range c.Core.Combat.Gadgets() {
			if g != nil && g.GadgetTyp().TargetableByAbilities() {
				collide(g)
			}
		}
		phase++
		if phase <= end {
			c.Core.Tasks.Add(tick, 1)
		}
	}
	c.Core.Tasks.Add(tick, phase-start)
}

// CAF occurs after reaching maximum CA duration, exiting NS, or letting go of CA
func (c *char) BikeChargeAttackFinal(caFrames, skippedWindupFrames int, segmented bool) (action.Info, error) {
	return c.finishBikeCharge(caFrames, skippedWindupFrames, segmented, false)
}

func (c *char) finishBikeCharge(caFrames, skippedWindupFrames int, segmented, automatic bool) (action.Info, error) {
	// cAtkFrames already includes the segment which exhausted the gauge.
	bikeChargeAttackElapsedTime := c.caState.cAtkFrames
	var newMinSpinDuration int
	if bikeChargeAttackElapsedTime > 0 {
		// Check if bike angle is in spot where CAF has delay, 20f window
		currentBikeSpinFrame := bikeChargeAttackElapsedTime % bikeChargeAttackSpinFrames
		newMinSpinDuration = GetCAFDelay(currentBikeSpinFrame)
	} else { // If new CA, include frames leading up to earliest Final CA
		newMinSpinDuration = bikeChargeAttackMinimumDuration
	}
	start := max(skippedWindupFrames, bikeChargeAttackElapsedTime-caFrames)
	caFrames += newMinSpinDuration
	adjustedBikeChargeFinalHitmark := bikeChargeFinalHitmark + caFrames
	if !automatic {
		c.scheduleBikeSweep(caFrames, start)
	}

	src := c.caState.srcFrame
	c.QueueCharTask(func() {
		// char must be active
		if c.Core.Player.Active() != c.Index() {
			return
		}

		// Check that CAF matches original CA
		if c.caState.srcFrame != src {
			return
		}

		// Mavuika must be on the bike
		if c.armamentState != bike {
			return
		}

		ai := info.AttackInfo{
			ActorIndex:       c.Index(),
			Abil:             "Flamestrider Charged Attack (Final)",
			AttackTag:        attacks.AttackTagExtra,
			AdditionalTags:   []attacks.AttackTag{attacks.AttackTagNightsoul},
			ICDTag:           attacks.ICDTagMavuikaFlamestrider,
			ICDGroup:         attacks.ICDGroupDefault,
			StrikeType:       attacks.StrikeTypeBlunt,
			PoiseDMG:         120.0,
			Element:          attributes.Pyro,
			Durability:       25,
			Mult:             skillChargeFinal[c.TalentLvlSkill()],
			HitlagFactor:     0.01,
			HitlagHaltFrames: 0.04 * 60,
			IgnoreInfusion:   true,
			FlatDmg:          c.burstBuffCA() + c.c2BikeCA(),
		}

		radius := 4.0
		if c.StatusIsActive(burstKey) {
			radius = 4.5
		}

		c.Core.QueueAttack(
			ai,
			combat.NewCircleHitOnTarget(
				c.Core.Combat.Player(),
				info.Point{Y: 2},
				radius,
			),
			0,
			0,
		)

		// Reset c.caState upon finisher landing
		c.caState = ChargeState{}
		c.DeleteStatus(cdcLockoutStatus)
	}, adjustedBikeChargeFinalHitmark)

	nightSoulDuration := c.GetRemainingNightSoulDuration()
	if nightSoulDuration <= adjustedBikeChargeFinalHitmark {
		c.QueueCharTask(func() {
			c.nightsoulState.ConsumePoints(c.nightsoulState.Points())
			c.exitNightsoul()
		}, nightSoulDuration)
	}

	return action.Info{
		Frames:          func(next action.Action) int { return bikeChargeFinalFrames[next] + caFrames },
		AnimationLength: bikeChargeFinalFrames[action.InvalidAction] + caFrames,
		CanQueueAfter:   bikeChargeFinalFrames[action.ActionDash] + caFrames,
		Segmented:       segmented,
		State:           action.ChargeAttackState,
	}, nil
}

func (c *char) GetBikeChargeAttackAttackInfo() info.AttackInfo {
	ai := info.AttackInfo{
		ActorIndex:     c.Index(),
		Abil:           "Flamestrider Charged Attack (Cyclic)",
		AttackTag:      attacks.AttackTagExtra,
		AdditionalTags: []attacks.AttackTag{attacks.AttackTagNightsoul},
		ICDTag:         attacks.ICDTagMavuikaFlamestrider,
		ICDGroup:       attacks.ICDGroupDefault,
		StrikeType:     attacks.StrikeTypeBlunt,
		PoiseDMG:       60.0,
		Element:        attributes.Pyro,
		Durability:     25,
		Mult:           skillCharge[c.TalentLvlSkill()],
		HitlagFactor:   0.01,
		// HitlagHaltFrames: 0.03 * 60,
		IsDeployable:   true,
		IgnoreInfusion: true,
		FlatDmg:        c.burstBuffCA() + c.c2BikeCA(),
	}
	return ai
}

func (c *char) GetSkippedWindupFrames(bufferedFrames int) int {
	x := c.Core.Player.CurrentState()
	var skippedWindupFrames int // If none of the following cases apply, no windup can be skipped
	// TODO: Refactor this when handling initial CA frames in separate function for unique velocity
	// Currently the angle/hitbox tracking uses raw CA frames to determine position
	// Subtracting this at the wrong time can cause hits to get out of sync
	switch {
	case x == action.DashState:
		// You can only allow less than max buffered frames if you allow dash to finish completely
		if c.chargeCancel {
			c.chargeCancel = false
			c.Core.Log.NewEvent(
				"Mav cancelled charge cancel",
				glog.LogCharacterEvent,
				c.Index(),
			)
			return maxBufferedBikeChargeFrames
		}
		skippedWindupFrames = maxBufferedBikeChargeFrames
	case x == action.NormalAttackState || x == action.ChargeAttackState && c.caState.StartFrame == c.Core.F:
		skippedWindupFrames = maxBufferedBikeChargeFrames
	case x == action.BurstState:
		if bufferedFrames == 0 {
			skippedWindupFrames = 0
		} else {
			skippedWindupFrames = maxBufferedBikeChargeFrames
		}
	// Skill recast is called from skill Hold and Recast, recast has forced n0 frames
	case x == action.SkillState && c.StatusIsActive(skillRecastCDKey):
		if c.StatusDuration(skillRecastCDKey) > 45 {
			skippedWindupFrames = 13
		} else {
			skippedWindupFrames = maxBufferedBikeChargeFrames
		}
	case x == action.PlungeAttackState:
		skippedWindupFrames = 13
	}
	skippedWindupFrames = min(skippedWindupFrames, bufferedFrames)
	return skippedWindupFrames
}

// CA NightSoul consumption is 11/s, with skill.go function reducing this every 6f
func (c *char) GetRemainingNightSoulDuration() int {
	curPoints := c.nightsoulState.Points()
	framesSinceLastNSReduce := (c.Core.F - c.nightsoulSrc) % 6

	nsDur := int(math.Ceil(curPoints / 1.1))
	nsDur *= 6
	nsDur -= framesSinceLastNSReduce
	if c.StatusIsActive(burstKey) {
		nsDur += c.StatusDuration(burstKey)
	}

	return nsDur
}

// 20f window during spin where CAF cannot start
func GetCAFDelay(currentBikeSpinFrame int) int {
	newMinSpinDuration := 0

	if currentBikeSpinFrame < 10 {
		newMinSpinDuration = 10 - currentBikeSpinFrame
	} else if currentBikeSpinFrame >= 35 {
		newMinSpinDuration = 55 - currentBikeSpinFrame
	}
	return newMinSpinDuration
}
