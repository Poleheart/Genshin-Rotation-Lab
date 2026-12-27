package sourcewaterdroplet

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

const Class = 1

type Gadget = gadget.Pickup

func As(g info.Gadget) (*Gadget, bool) {
	p, ok := g.(*Gadget)
	return p, ok && p.Class == Class && p.IsAlive()
}

func New(c *core.Core, pos info.Point, typ info.GadgetTyp) *Gadget {
	p := gadget.NewPickup(c, pos, typ, Class, 878)
	c.Combat.AddGadget(p)
	return p
}
