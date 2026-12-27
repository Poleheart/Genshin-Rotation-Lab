package lisa

import "github.com/genshinsim/gcsim/pkg/core/info"

// Read only the selected target's three separately expiring slots. Sampling
// must never refresh or consume a stack, even on the expiry frame.
func (c *char) LabActorResources() map[string]float64 {
	now := c.Core.F
	out := map[string]float64{
		"苍雷蓄力剩余帧":    float64(max(0, c.StatusDuration("lisa-charging"))),
		"脉冲的魔女冷却帧":   float64(max(0, c.c6icd-now)),
		"如雨的电浆上次放电数": float64(c.previousDischargeCount),
	}
	for _, foe := range c.Core.Combat.Enemies() {
		if foe.Key() != c.Core.Combat.DefaultTarget || !foe.IsAlive() {
			continue
		}
		t, ok := foe.(info.Enemy)
		if !ok {
			break
		}
		for i, key := range conductiveSlots {
			if remaining := t.StatusExpiry(key) - now; remaining > 0 {
				out["主目标引雷层数"]++
				out[[]string{"引雷一剩余帧", "引雷二剩余帧", "引雷三剩余帧"}[i]] = float64(remaining)
			}
		}
		break
	}
	return out
}
