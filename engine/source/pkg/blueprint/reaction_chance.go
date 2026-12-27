package blueprint

import "github.com/genshinsim/gcsim/pkg/reactable"

var bonusReactions = []string{"lunarcharged", "lunarcrystallize"}

// Zero restores the engine default, including the absence of a random draw.
func setReactionChance(flags map[string]float64, reaction string, amount float64) {
	var key string
	switch reaction {
	case "lunarcharged":
		key = reactable.LcExtraHitOverride
	case "lunarcrystallize":
		key = reactable.LcrExtraHitOverride
	default:
		return
	}
	if amount > 0 {
		flags[key] = min(amount, 1)
	} else {
		delete(flags, key)
	}
}
