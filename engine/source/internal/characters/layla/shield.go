package layla

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

const (
	searching         = 1
	locked            = 2
	nightStars        = "nightstars"
	starSkillIcd      = "nightstar-skill-icd"
	starBurstIcd      = "nightstar-burst-icd"
	shootingStars     = "shooting-stars"
	shootingStarsAbil = "Shooting Star"
)

var starsTravel = []int{35, 33, 30, 28}

type ICDNightStar int

const (
	ICDNightStarNone  ICDNightStar = iota
	ICDNightStarSkill              // 0.3s
	ICDNightStarBurst              // 0.5s
)

func (c *char) removeShield() {
	// Four waiting stars without a target still belong to the shield.
	// Once the volley has locked on, let all four projectiles finish.
	if c.Tag(shootingStars) != locked {
		c.RemoveTag(shootingStars)
		c.shootStarSrc = -1
		c.SetTag(nightStars, 0)
	}
	c.a1Stack = 0
}

func (c *char) newShield(base float64, dur int) *shd {
	n := &shd{}
	n.Tmpl = &shield.Tmpl{}
	n.ActorIndex = c.Index()
	n.Target = -1
	n.Src = c.Core.F
	n.ShieldType = shield.LaylaSkill
	n.Ele = attributes.Cryo
	n.HP = base
	n.Name = "Curtain of Slumber (Shield)"
	n.Expires = c.Core.F + dur
	n.c = c
	return n
}

func (c *char) addNightStars(count int, icd ICDNightStar) {
	if c.Tag(shootingStars) > 0 {
		return
	}

	switch icd {
	case ICDNightStarSkill:
		if c.StatusDuration(starSkillIcd) > 0 {
			return
		}
		c.AddStatus(starSkillIcd, 0.3*60, false)
	case ICDNightStarBurst:
		if c.StatusDuration(starBurstIcd) > 0 {
			return
		}
		c.AddStatus(starBurstIcd, 0.5*60, false)
	}

	old := c.Tag(nightStars)
	stars := min(count+old, 4)
	if c.Base.Ascension >= 1 {
		c.a1Stack = min(c.a1Stack+stars-old, 4)
	}
	c.SetTag(nightStars, stars)
	c.Core.Log.NewEvent("adding stars", glog.LogCharacterEvent, c.Index()).
		Write("stars", stars)

	if stars == 4 && c.Tag(shootingStars) == 0 {
		c.SetTag(shootingStars, searching)
		c.shootStarSrc = c.Core.F
		c.Core.Tasks.Add(c.shootStars(c.shootStarSrc, nil, c.makeParticleCB()), 0.1*60)
	}
}

func (c *char) shootStars(src int, last info.Enemy, particleCB info.AttackCBFunc) func() {
	return func() {
		if c.shootStarSrc != src {
			return
		}
		if c.Tag(shootingStars) == 0 {
			return
		}

		// find near target
		enemy := c.Core.Combat.ClosestEnemyWithinArea(combat.NewCircleHitOnTarget(c.Core.Combat.Player(), nil, 10), nil)
		enemyNotFound := enemy == nil

		if last == nil {
			// if not found
			if enemyNotFound {
				c.Core.Tasks.Add(c.shootStars(src, nil, particleCB), 0.1*60)
				return
			}
			c.SetTag(shootingStars, locked)
			c.Core.Tasks.Add(c.shootStars(src, enemy, particleCB), 0.5*60)
			return
		}
		if enemyNotFound {
			enemy = last
		}

		stars := c.Tag(nightStars)
		if stars == 4 && c.Base.Cons >= 4 {
			for _, char := range c.Core.Player.Chars() {
				char.AddStatus(c4Key, 3*60, true)
			}
		}

		ai := info.AttackInfo{
			ActorIndex: c.Index(),
			Abil:       shootingStarsAbil,
			AttackTag:  attacks.AttackTagElementalArt,
			ICDTag:     attacks.ICDTagElementalArt,
			ICDGroup:   attacks.ICDGroupLayla,
			StrikeType: attacks.StrikeTypeDefault,
			Element:    attributes.Cryo,
			Durability: 25,
			Mult:       starDmg[c.TalentLvlSkill()],
			FlatDmg:    c.a4(),
		}

		done := false
		c2CB := func(_ info.AttackCB) {
			if done {
				return
			}
			done = true
			if c.Base.Cons >= 2 {
				c.AddEnergy("layla-c2", 1)
			}
		}

		c.Core.QueueAttack(
			ai,
			combat.NewCircleHit(c.Core.Combat.Player(), enemy, nil, 0.8),
			0,
			starsTravel[len(starsTravel)-stars],
			c2CB,
			particleCB,
		)

		stars--
		c.SetTag(nightStars, stars)
		if stars != 0 {
			c.Core.Tasks.Add(c.shootStars(src, enemy, particleCB), 0.45*60)
			return
		}

		c.RemoveTag(shootingStars)
		c.starTickSrc = c.Core.F
		c.tickNightStar(c.starTickSrc, false)()
	}
}

func (c *char) makeParticleCB() info.AttackCBFunc {
	var particleICDKey string
	if c.particleCBSwitch {
		particleICDKey = particleICD2Key
	} else {
		particleICDKey = particleICD1Key
	}
	c.particleCBSwitch = !c.particleCBSwitch
	return func(a info.AttackCB) {
		if a.Target.Type() != info.TargettableEnemy {
			return
		}
		if c.StatusIsActive(particleICDKey) {
			return
		}
		c.AddStatus(particleICDKey, 3.5*60, false)

		count := 1.0
		if c.Core.Rand.Float64() < 0.33 {
			count = 2
		}
		c.Core.QueueParticle(c.Base.Key.String(), count, attributes.Cryo, c.ParticleDelay)
	}
}

func (c *char) tickNightStar(src int, star bool) func() {
	return func() {
		if c.starTickSrc != src {
			return
		}
		exist := c.Core.Player.Shields.Get(shield.LaylaSkill)
		if exist == nil {
			return
		}

		if star {
			c.addNightStars(1, ICDNightStarNone)
		}

		interval := 1.5 * 60
		if c.Base.Cons >= 6 {
			interval = 1.5 * 0.8 * 60
		}
		c.QueueCharTask(c.tickNightStar(src, true), int(interval))
	}
}

type shd struct {
	*shield.Tmpl
	c *char
}

func (s *shd) OnExpire() {
	s.c.removeShield()
}

func (s *shd) OnDamage(dmg float64, ele attributes.Element, bonus float64) (float64, bool) {
	taken, ok := s.Tmpl.OnDamage(dmg, ele, bonus)
	if !ok {
		s.c.removeShield()
	}
	return taken, ok
}

// Never advance the clock or refresh a status while examining a frame.
func (c *char) Condition(fields []string) (any, error) {
	switch fields[0] {
	case "stars":
		return c.Tag(nightStars), nil
	case "sleep":
		return c.a1Stack, nil
	case "shield":
		if s, ok := c.Core.Player.Shields.Get(shield.LaylaSkill).(*shd); ok {
			return s.HP, nil
		}
		return 0, nil
	}
	return c.Character.Condition(fields)
}
