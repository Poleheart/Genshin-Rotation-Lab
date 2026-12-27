package razor

import (
	"github.com/genshinsim/gcsim/pkg/avatar"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// World-time pulses stop on swap. A self application that occurred before
// leaving stays on Razor's own body until consumed or depleted.
func (c *char) wolfAura() {
	if c.Core.Player.Active() != c.Index() || c.StatusDuration(burstBuffKey) <= 0 {
		return
	}
	p, ok := c.Core.Combat.Player().(*avatar.Player)
	if !ok {
		return
	}
	a := &info.AttackEvent{
		Info:        info.AttackInfo{ActorIndex: c.Index(), Abil: "雷牙 · 自身反应", Element: attributes.Electro, Durability: 25},
		SourceFrame: c.Core.F, Pattern: combat.NewSingleTargetHit(0),
	}
	// Razor's burst is immune to self Electro-Charged.
	if p.CharacterAura(c.Index(), attributes.Hydro) <= info.ZeroDur {
		p.ReactWithSelf(a)
	}
	if !a.Reacted {
		p.ApplyCharacterAura(c.Index(), attributes.Electro, 25, 120)
	}
	c.Core.Tasks.Add(c.wolfAura, 120)
}

func (c *char) LabActorResources() map[string]float64 {
	left := func(name string) float64 { return float64(max(0, c.StatusDuration(name))) }
	out := map[string]float64{
		"雷牙剩余帧":   left(burstBuffKey),
		"雷之印剩余帧":  left(skillSigilKey),
		"天狼落雷冷却帧": left(c6ICDKey),
		"苍雷奔涌冷却帧": left(hexereiICDKey),
	}
	if out["雷之印剩余帧"] > 0 {
		out["雷之印数量"] = float64(c.sigils)
	}
	if p, ok := c.Core.Combat.Player().(*avatar.Player); ok {
		out["前台雷附着量"] = float64(p.CharacterAura(c.Core.Player.Active(), attributes.Electro)) / 25
	}
	return out
}
