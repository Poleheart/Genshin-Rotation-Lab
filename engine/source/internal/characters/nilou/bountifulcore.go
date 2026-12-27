package nilou

import "github.com/genshinsim/gcsim/internal/template/dendrocore"

// Only affect the core actually in play. A higher-priority conversion may
// already have removed it, regardless of the team's subscription order.
func (c *char) enrichCore(g *dendrocore.Gadget) {
	for _, candidate := range c.Core.Combat.Gadgets() {
		if candidate == g {
			g.MakeBountiful(24, 6.5)
			return
		}
	}
}
