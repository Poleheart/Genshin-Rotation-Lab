package sigewinne

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
)

// A new action may already have installed its shield by the time the
// preceding animation receives OnRemoved. Only end this cast's instance.
func (c *char) addC2Shield(length int) func() {
	if c.Base.Cons < 2 {
		return func() {}
	}
	s := &shield.Tmpl{
		ActorIndex: c.Index(),
		Target:     c.Index(),
		Src:        c.Core.F,
		Name:       "Bubbly Shield (C2)",
		ShieldType: shield.SigewinneC2,
		HP:         0.3 * c.MaxHP(),
		Ele:        attributes.Hydro,
		Expires:    c.Core.F + 15*60,
	}
	c.Core.Player.Shields.Add(s)
	end := func() {
		s.Expires = min(s.Expires, c.Core.F+1)
	}
	// Idle removes the animation one tick after the cast window. End this
	// shield at the window boundary as well as on any earlier cancel.
	c.Core.Tasks.Add(end, length)
	return end
}
