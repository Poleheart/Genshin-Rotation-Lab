package kaeya

import (
	"fmt"
	"strconv"
	"strings"

	"github.com/genshinsim/gcsim/internal/frames"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

var burstFrames []int

const (
	burstCDStart  = 48
	burstHitmark  = 53
	burstDuration = 480
	burstKey      = "kaeya-q"
)

func init() {
	burstFrames = frames.InitAbilSlice(78) // Q -> E
	burstFrames[action.ActionAttack] = 77  // Q -> N1
	burstFrames[action.ActionDash] = 62    // Q -> D
	burstFrames[action.ActionJump] = 61    // Q -> J
	burstFrames[action.ActionSwap] = 77    // Q -> Swap
}

// A repeatable collision schedule for comparing stationary and moving
// targets. Each optional iceN value is relative to the burst input.
// A missed icicle does not consume ICD or change the next rotation.
// The C2 extension keeps its original cadence.
type iciclePlan struct {
	count  int
	custom map[int]int
}

func planIcicles(cons int, p map[string]int) (*iciclePlan, error) {
	w := &iciclePlan{count: 3}
	if cons >= 6 {
		w.count++
	}
	for key, value := range p {
		if !strings.HasPrefix(key, "ice") {
			continue
		}
		slot, err := strconv.Atoi(key[3:])
		if err != nil || slot < 1 || slot > 4*w.count+1 || key != "ice"+strconv.Itoa(slot) {
			return nil, fmt.Errorf("凯亚当前命座的冰棱参数范围为 ice1 至 ice%d", 4*w.count+1)
		}
		center := w.nominal(slot)
		radius := 60/w.count - 1
		from, to := max(burstHitmark, center-radius), min(burstHitmark+burstDuration, center+radius)
		if value != 0 && (value < from || value > to) {
			return nil, fmt.Errorf("凯亚第 %d 次冰棱接触须填 0（未命中）或起手后 %d 至 %d 帧", slot, from, to)
		}
		if w.custom == nil {
			w.custom = make(map[int]int)
		}
		w.custom[slot] = value
	}
	return w, nil
}

func (w *iciclePlan) nominal(slot int) int {
	return burstHitmark + (slot-1)*(120/w.count)
}

func (w *iciclePlan) at(slot int) int {
	if f := w.custom[slot]; f > 0 {
		return f
	}
	return w.nominal(slot)
}

func (c *char) Burst(p map[string]int) (action.Info, error) {
	plan, err := planIcicles(c.Base.Cons, p)
	if err != nil {
		return action.Info{}, err
	}
	ai := info.AttackInfo{
		ActorIndex: c.Index(),
		Abil:       "Glacial Waltz",
		AttackTag:  attacks.AttackTagElementalBurst,
		ICDTag:     attacks.ICDTagElementalBurst,
		ICDGroup:   attacks.ICDGroupDefault,
		StrikeType: attacks.StrikeTypeDefault,
		Element:    attributes.Cryo,
		Durability: 25,
		Mult:       burst[c.TalentLvlBurst()],
	}
	snap := c.Snapshot(&ai)

	// add burst status for icicle ticks
	// +1 to get 13 instead of 12 ticks total (ingame you can get 14/15 procs max on a single enemy)
	c.Core.Status.Add(burstKey, burstDuration+burstHitmark+1)

	// Schedule one chain per icicle. Only the requested contacts move.
	c.burstTickSrc = c.Core.F
	for slot := 1; slot <= plan.count; slot++ {
		c.Core.Tasks.Add(c.burstTickerFunc(ai, snap, c.Core.F, plan, slot), plan.at(slot))
	}

	c.ConsumeEnergy(51)
	if c.Base.Cons >= 6 {
		c.Core.Tasks.Add(func() { c.AddEnergy("kaeya-c6", 15) }, 52)
	}

	c.SetCDWithDelay(action.ActionBurst, 900, burstCDStart)

	// reset c2 proc count
	c.c2ProcCount = 0

	return action.Info{
		Frames:          frames.NewAbilFunc(burstFrames),
		AnimationLength: burstFrames[action.InvalidAction],
		CanQueueAfter:   burstFrames[action.ActionJump], // earliest cancel
		State:           action.BurstState,
	}, nil
}

func (c *char) burstTickerFunc(ai info.AttackInfo, snap info.Snapshot, src int, plan *iciclePlan, slot int) func() {
	return func() {
		// check if burst is up
		if c.Core.Status.Duration(burstKey) == 0 {
			return
		}
		// check if it's still the same burst
		if c.burstTickSrc != src {
			c.Core.Log.NewEvent("kaeya burst tick ignored, src diff", glog.LogCharacterEvent, c.Index()).
				Write("src", src).
				Write("new src", c.burstTickSrc)
			return
		}
		if frame, set := plan.custom[slot]; !set || frame != 0 {
			c.Core.QueueAttackWithSnap(ai, snap, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 4), 0)
		}
		next := slot + plan.count
		c.Core.Tasks.Add(c.burstTickerFunc(ai, snap, src, plan, next), plan.at(next)-plan.at(slot))
	}
}
