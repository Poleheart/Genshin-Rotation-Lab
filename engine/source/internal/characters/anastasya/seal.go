package anastasya

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
)

type damageStamp struct {
	actor, source int
	ability       string
}

func (c *char) Burst(_ map[string]int) (action.Info, error) {
	f, r := c.Core.F, c.TalentLvlBurst()
	c.clearSeal()
	c.loveUntil, c.nightUntil = 0, 0
	c.loveArmed = false
	c.SetCD(action.ActionBurst, 18*60)
	c.ConsumeEnergy(7)
	if c.glory() {
		c.ActionLabel("元素爆发·永夜将明", "Q")
		c.nightUntil = f + 14*60
		c.gloryUntil += 14 * 60
		c.startSeal(true)
		id := c.sealID
		c.Core.Tasks.Add(func() {
			if c.sealID == id {
				c.resumeGlory()
			}
		}, 14*60)
		request := c.Core.LabRequest
		c.Core.Tasks.Add(func() {
			h := c.ice("永夜将明", attacks.AttackTagElementalBurst, 0)
			c.stellar(&h, dawnConduct[r], dawnSwirl[r], true)
			h.Mult *= c.boost()
			c.launch(request, h, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 10), 0)
		}, 119)
		if c.quick {
			return animation(action.BurstState, 116), nil
		}
		return animation(action.BurstState, 156), nil
	}
	// Mercy is the default even without having used the skill. A burst
	// pauses an existing crown but never creates one.
	c.loveUntil = f + 20*60
	c.loveArmed = true
	if c.flag(c.crownUntil) {
		c.crownUntil += 20 * 60
	}
	h := c.ice("致新世界", attacks.AttackTagElementalBurst, newWorld[r])
	c.Core.QueueAttack(h, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 9), 112, 112)
	return animation(action.BurstState, 107), nil
}
func (c *char) resumeGlory() {
	if c.nightUntil > 0 {
		c.gloryUntil = max(0, c.gloryUntil-c.remaining(c.nightUntil))
		c.nightUntil = 0
	}
}
func (c *char) clearSeal() {
	if c.removeGate != nil {
		c.removeGate()
		c.removeGate = nil
	}
	c.sealID++
	c.sealEnd, c.sharedUntil, c.releaseUntil, c.rawEnd = 0, 0, 0, 0
	c.available, c.sealed, c.verdict, c.grants = 0, 0, 0, 0
}
func (c *char) startSeal(glory bool) {
	c.clearSeal()
	c.wasGlory = glory
	targets := []int{}
	for i := range c.Core.Player.Chars() {
		if (i != c.Index()) == glory && !c.Core.Player.Fallen(i) {
			targets = append(targets, i)
			c.sealed |= 1 << i
		}
	}
	if c.sealed == 0 {
		return
	}
	c.grants = int(c.sealed)
	// Both progress bars gain five points per second. The Glory bar has
	// 120 points but cannot outlive its 14-second burst.
	c.rawEnd = c.Core.F + 100*12
	c.sealEnd = c.rawEnd
	if glory {
		c.rawEnd = c.Core.F + 120*12
		c.sealEnd = min(c.rawEnd, c.nightUntil)
	}
	c.sharedUntil = c.sealEnd + 480
	c.removeGate = c.Core.Player.RestrictEntry(c.Index(), "封存", targets, func() int { return c.sealEnd })
	c.checkDeadline()
	c.Core.Log.NewEvent("封存", glog.LogCharacterEvent, c.Index()).Write("targets", targets).Write("until", c.sealEnd)
}
func (c *char) checkDeadline() {
	id, deadline := c.sealID, c.sealEnd
	if deadline <= c.Core.F {
		c.unlock()
		return
	}
	c.Core.Tasks.Add(func() {
		if c.sealID == id && c.sealEnd == deadline && c.sealed != 0 {
			c.unlock()
		}
	}, deadline-c.Core.F)
}
func (c *char) shorten(points int) {
	if c.sealed == 0 {
		return
	}
	c.rawEnd -= 12 * points
	if c.rawEnd >= c.sealEnd {
		return
	}
	c.sealEnd = max(c.Core.F, c.rawEnd)
	c.sharedUntil = c.sealEnd + 480
	c.checkDeadline()
}
func (c *char) unlock() {
	if c.removeGate != nil {
		c.removeGate()
		c.removeGate = nil
	}
	c.sealEnd = 0
	c.available, c.sealed = c.sealed, 0
	c.sharedUntil = c.Core.F + 480
	c.releaseUntil = c.Core.F + 480
	if c.wasGlory {
		c.c6Glory = false
	}
	c.Core.Log.NewEvent("解封", glog.LogCharacterEvent, c.Index()).Write("until", c.releaseUntil)
}
func (c *char) swap(args ...any) {
	from := args[0].(int)
	if from == c.Index() {
		if c.glory() {
			c.gloryUntil, c.nightUntil, c.available, c.releaseUntil = 0, 0, 0, 0
			c.c6Glory = false
		}
		if c.loveArmed && c.flag(c.loveUntil) {
			c.loveArmed = false
			c.startSeal(false)
		}
		if c.c6Love && c.flag(c.c6TeamEnd) {
			c.c6Love = false
			c.triumph(true)
		}
	}
}

func (c *char) EntrySkill(manual bool) func() action.Info {
	if !manual || c.wasGlory || !c.flag(c.releaseUntil) || c.available == 0 {
		return nil
	}
	return func() action.Info {
		c.available, c.releaseUntil = 0, 0
		c.ActionLabel("苍星圣敕·凯旋", "凯旋")
		c.steadyEnd = c.Core.F + 63
		c.triumph(false)
		return animation(action.SkillState, 63)
	}
}
