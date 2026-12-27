package xiangling

import (
	"fmt"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var (
	burstFrames   []int
	burstHitmarks = []int{18, 33, 57} // initial 3 hits
	burstRadius   = []float64{2.5, 2.5, 3}
)

func init() {
	burstFrames = frames.InitAbilSlice(80)
	burstFrames[action.ActionSwap] = 79
}

func (c *char) Burst(p map[string]int) (action.Info, error) {
	for i := range pyronadoInitial {
		initialHit := info.AttackInfo{
			Abil:               fmt.Sprintf("Pyronado Hit %v", i+1),
			ActorIndex:         c.Index(),
			AttackTag:          attacks.AttackTagElementalBurst,
			ICDTag:             attacks.ICDTagElementalBurst,
			ICDGroup:           attacks.ICDGroupDefault,
			StrikeType:         attacks.StrikeTypeDefault,
			Element:            attributes.Pyro,
			Durability:         25,
			HitlagHaltFrames:   0.03 * 60,
			HitlagFactor:       0.01,
			CanBeDefenseHalted: true,
			Mult:               pyronadoInitial[i][c.TalentLvlBurst()],
		}
		radius := burstRadius[i]
		c.QueueCharTask(func() {
			c.Core.QueueAttack(initialHit, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, radius), 0, 0)
		}, burstHitmarks[i])
	}

	burstHit := info.AttackInfo{
		Abil:       "Pyronado",
		ActorIndex: c.Index(),
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     attacks.ICDTagNone,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Pyro,
		Durability: 25,
		Mult:       pyronadoSpin[c.TalentLvlBurst()],
	}

	// Capture before C6. Keep the original character-clock windup so hitlag
	// can postpone it. The orbit itself runs in world frames.
	var snap info.Snapshot
	c.QueueCharTask(func() { snap = c.Snapshot(&burstHit) }, 46)
	c.QueueCharTask(func() {
		// Geometry and starting phase are estimates, see 旋火轮 in the
		// battlefield notes. Damage and replay share all contact samples.
		motion := combat.Orbit{Radius: 3, Period: 75, Phase: -69, Lock: 36, Duration: 600}
		if c.Base.Cons >= 4 {
			motion.Duration = 840
		}
		c.Core.Status.Add("xianglingburst", motion.Duration)
		c.Core.Combat.StartOrbit(c.Index(), "旋火轮", motion, 2.5, func(pattern info.AttackPattern) {
			c.Core.QueueAttackWithSnap(burstHit, snap, pattern, 0)
		}, nil)
		if c.Base.Cons >= 6 {
			c.c6(motion.Duration)
		}
	}, 56)

	// add cooldown to sim
	c.SetCDWithDelay(action.ActionBurst, 20*60, 18)
	// use up energy
	c.ConsumeEnergy(24)

	return action.Info{
		Frames:          frames.NewAbilFunc(burstFrames),
		AnimationLength: burstFrames[action.InvalidAction],
		CanQueueAfter:   burstFrames[action.ActionSwap], // earliest cancel
		State:           action.BurstState,
	}, nil
}
