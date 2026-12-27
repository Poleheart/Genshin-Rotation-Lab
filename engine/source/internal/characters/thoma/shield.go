package thoma

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

func (c *char) genShield(src string, shieldamt float64) {
	existing := c.Core.Player.Shields.Get(shield.ThomaSkill)
	if c.Base.Ascension >= 1 && !c.StatusIsActive("thoma-a1-icd") {
		if existing == nil || existing.CurrentHP() <= 0 || !c.StatusIsActive("thoma-a1") {
			c.a1Stack = 0
		}
		c.a1Stack = min(c.a1Stack+1, 5)
		c.AddStatus("thoma-a1-icd", 18, true)
		c.AddStatus("thoma-a1", 360, true)
	}
	// Both sources add to the remaining barrier, with the skill talent cap.
	if existing != nil {
		shieldamt += existing.CurrentHP()
	}
	shieldamt = min(shieldamt, c.maxShieldHP())
	// add shield
	c.Core.Tasks.Add(func() {
		c.Core.Player.Shields.Add(&shield.Tmpl{
			ActorIndex: c.Index(),
			Target:     -1,
			Src:        c.Core.F,
			ShieldType: shield.ThomaSkill,
			Name:       src,
			HP:         shieldamt,
			Ele:        attributes.Pyro,
			Expires:    c.Core.F + 8*60, // 8 sec
		})
	}, 1)

	if c.Base.Cons >= 6 {
		for _, char := range c.Core.Player.Chars() {
			char.AddAttackMod(character.AttackMod{
				Base: modifier.NewBaseWithHitlag("thoma-c6", 360),
				Amount: func(ae *info.AttackEvent, _ info.Target) []float64 {
					switch ae.Info.AttackTag {
					case attacks.AttackTagNormal, attacks.AttackTagExtra, attacks.AttackTagPlunge:
						return c.c6buff
					}
					return nil
				},
			})
		}
	}
}
