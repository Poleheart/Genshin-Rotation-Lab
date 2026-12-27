package hutao

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	c6ICDKey = "hutao-c6-icd"
)

func (c *char) c6() {
	c.c6buff = make([]float64, attributes.EndStatType)
	c.c6buff[attributes.CR] = 1
	for stat := attributes.PyroRes; stat <= attributes.PhysicalRes; stat++ {
		c.c6buff[stat] = 2
	}
	c.Core.Player.AddConditionalPoise(c.Index(), "hutao-c6-poise", 1, func() bool { return c.StatModIsActive("hutao-c6") })
	c.Core.Events.Subscribe(event.OnLossCheck, func(args ...any) {
		x := args[0].(*player.Loss)
		if x.Target == c.Index() && !c.StatusIsActive(c6ICDKey) && x.AvoidFatal(1, x.Remaining+1) {
			x.Follow = c.checkc6
		}
	}, "hutao-c6-protection")
	// check for C6 proc on hurt
	c.Core.Events.Subscribe(event.OnPlayerHPDrain, func(args ...any) {
		di := args[0].(*info.DrainInfo)
		if di.ActorIndex != c.Index() || di.Amount <= 0 {
			return
		}
		c.checkc6()
	}, "hutao-c6")
	// check for C6 proc every 2s from start of sim regardless of hurt
	c.Core.Tasks.Add(c.c6Pulse, 1)
}

// Use one clock. Drains perform an immediate check without adding a timer.
func (c *char) c6Pulse() {
	if c.CurrentHP() < 2 {
		c.checkc6()
	}
	c.QueueCharTask(c.c6Pulse, 120)
}

func (c *char) checkc6() {
	if c.StatusIsActive(c6ICDKey) || c.CurrentHP() <= 0 || c.CurrentHPRatio() > .25 {
		return
	}
	c.AddStatMod(character.StatMod{
		Base:         modifier.NewBaseWithHitlag("hutao-c6", 600),
		AffectedStat: attributes.NoStat,
		Amount: func() []float64 {
			return c.c6buff
		},
	})

	c.AddStatus(c6ICDKey, 3600, false)
}

// Upon defeating an enemy affected by a Blood Blossom that Hu Tao applied
// herself, all nearby allies in the party (excluding Hu Tao herself) will have
// their CRIT Rate increased by 12% for 15s.
func (c *char) c4() {
	c.c4buff = make([]float64, attributes.EndStatType)
	c.c4buff[attributes.CR] = 0.12
	c.Core.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		t, ok := args[0].(*enemy.Enemy)
		// do nothing if not an enemy
		if !ok {
			return
		}
		if !t.StatusIsActive(bbDebuff) {
			return
		}
		for i, char := range c.Core.Player.Chars() {
			// does not affect hutao
			if c.Index() == i {
				continue
			}
			char.AddStatMod(character.StatMod{
				Base:         modifier.NewBaseWithHitlag("hutao-c4", 900),
				AffectedStat: attributes.CR,
				Amount: func() []float64 {
					return c.c4buff
				},
			})
		}
	}, "hutao-c4")
}
