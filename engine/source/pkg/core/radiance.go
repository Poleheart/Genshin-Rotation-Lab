package core

type radianceGrant struct {
	frames, until int
}

// ExtendRadiance affects only future entries into the swirl state. Refreshing
// one source must not cancel any other grant or prolong an existing status.
func (c *Core) ExtendRadiance(source string, frames, duration int) {
	if c.radianceBonuses == nil {
		c.radianceBonuses = make(map[string]radianceGrant)
	}
	if frames <= 0 || duration <= 0 {
		delete(c.radianceBonuses, source)
		return
	}
	c.radianceBonuses[source] = radianceGrant{frames, c.F + duration}
}

func (c *Core) RadianceExtension() int {
	best := 0
	for k, v := range c.radianceBonuses {
		if c.F >= v.until {
			delete(c.radianceBonuses, k)
			continue
		}
		best = max(best, v.frames)
	}
	return best
}
