package anastasya

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

const (
	tapHit       = 18
	holdHit      = 59
	holdRecovery = 65
	crownPeriod  = 120
	// C0 tap E -> Q trial. Two ordinary hits land at E+164 and +170,
	// followed by the burst hit at +185. The last volley can be in flight
	// when the 20 s duration ends.
	crownDelay  = 44
	crownSecond = 6
	crownExtra  = 21
	triumphHit  = 39
)

func (c *char) ice(name string, tag attacks.AttackTag, rate float64) info.AttackInfo {
	return info.AttackInfo{ActorIndex: c.Index(), Abil: name, AttackTag: tag, Element: attributes.Cryo, Mult: rate, Durability: 25, IgnoreInfusion: true, ICDTag: attacks.ICDTagNone, StrikeType: attacks.StrikeTypeSlash}
}

// launch is used by attacks created inside frame callbacks. Their source
// action is known before their stats are. Pass the request explicitly so
// reactions and simultaneous attacks cannot inherit the wrong input.
func (c *char) launch(request int, hit info.AttackInfo, area info.AttackPattern, flight int) {
	attack := info.AttackEvent{Info: hit, Pattern: area, SourceFrame: c.Core.F}
	if request != 0 {
		attack.Lab = &info.LabDecision{Request: request}
	}
	attack.Snapshot = c.Snapshot(&attack.Info)
	c.Core.QueueAttackEvent(&attack, flight)
}

func (c *char) particle(a info.AttackCB) {
	const key = "anastasya-particle"
	if a.Target.Type() != info.TargettableEnemy || c.StatusIsActive(key) {
		return
	}
	c.AddStatus(key, 14*60, false)
	c.Core.QueueParticle(c.Base.Key.String(), 5, attributes.Cryo, c.ParticleDelay)
}
func (c *char) Skill(p map[string]int) (action.Info, error) {
	held := p["hold"] > 0
	if !held && c.special() {
		if c.c6Glory && c.flag(c.c6SelfEnd) {
			c.c6Glory = false
			c.ActionLabel("苍星圣敕·裁灭 · 六命", "额外裁灭")
			length := 111
			if c.quick {
				length = 100
			}
			c.steadyEnd = c.Core.F + length
			c.finalArrow(true)
			return animation(action.SkillState, length), nil
		}
		return c.judgment(p["release"]-1, p["verdict2_hit"]), nil
	}
	f := c.Core.F
	t, duration := tapHit, 33
	hit := c.ice("极星圣裁 · 点按", attacks.AttackTagElementalArt, tap[c.TalentLvlSkill()])
	c.crownID++
	c.crownUntil, c.gloryUntil = 0, 0
	if held {
		t, duration = holdHit, holdRecovery
		if c.quick {
			duration = 60
		}
		hit.Abil, hit.Mult, hit.AttackTag = "极星圣裁 · 长按", hold[c.TalentLvlSkill()], attacks.AttackTagElementalArtHold
		c.gloryUntil = f + 900
		c.steadyEnd = f + duration
	} else {
		c.crownUntil = f + 1200
		c.scheduleCrown(c.crownID)
	}
	c.ActionLabel(hit.Abil, "E")
	c.receiveBlessing(held)
	c.Core.QueueAttack(hit, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 6), t, t, c.particle)
	c.SetCD(action.ActionSkill, 900)
	return animation(action.SkillState, duration), nil
}
func (c *char) scheduleCrown(id int) {
	c.Core.Tasks.Add(func() {
		if id != c.crownID || c.Core.F > c.crownUntil {
			return
		}
		c.Core.Tasks.Add(func() {
			if c.crownID == id {
				c.fireCrown()
			}
		}, crownDelay)
		if c.Core.F < c.crownUntil {
			c.scheduleCrown(id)
		}
	}, crownPeriod)
}
func (c *char) fireCrown() {
	// Re-acquire around the current active member for every pulse.
	search := combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 12)
	nearest := c.Core.Combat.ClosestEnemyWithinArea(search, nil)
	if nearest == nil {
		return
	}
	area := combat.NewCircleHitOnTarget(nearest, nil, 4.5)
	s := c.TalentLvlSkill()
	hit := c.ice("苍星圣冕 · 第一击", attacks.AttackTagElementalArt, crown[s])
	c.Core.QueueAttack(hit, area, 0, 0)
	hit.Abil = "苍星圣冕 · 第二击"
	hit.Durability = 0
	c.stellar(&hit, crownConduct[s], crownSwirl[s], false)
	c.Core.QueueAttack(hit, area, crownSecond, crownSecond)
	if c.flag(c.loveUntil) {
		hit = c.ice("致新世界 · 苍星圣冕", attacks.AttackTagElementalBurst, 0)
		b := c.TalentLvlBurst()
		c.stellar(&hit, crownExtraConduct[b], crownExtraSwirl[b], true)
		c.Core.QueueAttack(hit, area, crownExtra, crownExtra)
	}
}
func (c *char) triumph(extra bool) {
	h := c.ice("苍星圣敕·凯旋", attacks.AttackTagElementalArt, 0)
	r := c.TalentLvlBurst()
	c.stellar(&h, triumphConduct[r], triumphSwirl[r], true)
	if extra {
		h.Abil = "苍星圣敕·凯旋 · 六命"
		h.Mult *= 2
	}
	c.Core.QueueAttack(h, combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 7), triumphHit, triumphHit)
}
func (c *char) judgment(target, secondHit int) action.Info {
	if target < 0 || c.available&(1<<target) == 0 {
		for target = 0; target < info.MaxChars; target++ {
			if c.available&(1<<target) != 0 {
				break
			}
		}
	}
	c.available &^= 1 << target
	c.verdict++
	c.ActionLabel("苍星圣敕·裁灭 · "+[]string{"一段", "二段", "三段"}[c.verdict-1], []string{"裁灭Ⅰ", "裁灭Ⅱ", "裁灭Ⅲ"}[c.verdict-1])
	r := c.TalentLvlBurst()
	length := 50
	if c.quick {
		length = 47
	}
	area := combat.NewCircleHitOnTarget(c.Core.Combat.Player(), info.Point{Y: 1}, 6)
	switch c.verdict {
	case 1:
		hit := c.ice("苍星圣敕·裁灭 · 一段斩击", attacks.AttackTagElementalArt, verdictIce[r]*c.boost())
		hit.ICDTag = attacks.ICDTagElementalArt
		for _, frame := range []int{15, 21, 27, 33, 39} {
			c.Core.QueueAttack(hit, area, frame, frame)
		}
		hit.Abil = "苍星圣敕·裁灭 · 一段"
		c.stellar(&hit, verdict1Conduct[r], verdict1Swirl[r], true)
		hit.Mult *= c.boost()
		c.Core.QueueAttack(hit, area, 45, 45)
	case 2:
		hit := c.ice("苍星圣敕·裁灭 · 二段", attacks.AttackTagElementalArt, 0)
		c.stellar(&hit, verdict2Conduct[r], verdict2Swirl[r], true)
		hit.Mult *= c.boost()
		// Per-cast calibration. The HUD after a spear sequence suggests a
		// later contact. A direct verdict chain has its own reference and
		// keeps the original timing unless the user opts in on this action.
		if secondHit <= 0 {
			secondHit = 23
		}
		secondHit = min(secondHit, 600)
		c.Core.QueueAttack(hit, area, secondHit, secondHit)
		length = 36
		if c.quick {
			length = 39
		}
	case 3:
		c.finalArrow(false)
		length = 111
	}
	c.steadyEnd = c.Core.F + length
	if c.available == 0 || c.verdict >= 3 {
		c.releaseUntil = 0
		c.Core.Tasks.Add(func() { c.resumeGlory() }, length)
	}
	return judgmentAnimation(c.verdict, length, c.earlyVerdict)
}

// The rapid rotation can start a normal during recovery. A visible skill
// icon alone does not prove another verdict or a swap can start then.
// Leave the attack tasks, protection and the end of Glory on their clocks.
func judgmentAnimation(stage, length int, early bool) action.Info {
	result := animation(action.SkillState, length)
	if !early {
		return result
	}
	normal := min(length, [...]int{0, 42, 39, 105}[stage])
	result.CanQueueAfter = normal
	base := result.Frames
	result.Frames = func(next action.Action) int {
		if next == action.ActionAttack {
			return normal
		}
		return base(next)
	}
	return result
}
func (c *char) finalArrow(extra bool) {
	// Retain the target and the current boon until the arrow lands.
	r := c.TalentLvlBurst()
	area := combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 8)
	delay := 91
	if extra && c.quick {
		delay = 80
	}
	// This arrow constructs its stats on impact. Retain only the triggering
	// input here, without inheriting another action at impact time.
	request := c.Core.LabRequest
	c.Core.Tasks.Add(func() {
		hit := c.ice("苍星圣敕·裁灭 · 三段", attacks.AttackTagElementalArt, 0)
		c.stellar(&hit, verdict3Conduct[r], verdict3Swirl[r], true)
		hit.Mult *= c.boost()
		if extra {
			hit.Abil = "苍星圣敕·裁灭 · 三段 · 六命"
			hit.Mult *= 2.5
			c.fullMedalShot = c.sealed == 0
			defer func() { c.fullMedalShot = false }()
		}
		c.launch(request, hit, area, 0)
	}, delay)
}
