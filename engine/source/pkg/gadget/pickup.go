package gadget

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Pickup is an inert world item. Class describes its collection protocol.
// Mirrored items have a separate lifetime owner that also handles consumption.
type Pickup struct {
	*Gadget
	Class    int
	Mirrored bool
}

func NewPickup(c *core.Core, pos info.Point, typ info.GadgetTyp, class, duration int) *Pickup {
	p := &Pickup{Gadget: New(c, pos, 1, typ), Class: class}
	p.Duration = duration
	return p
}

func (s *Pickup) HandleAttack(*info.AttackEvent) float64 { return 0 }
func (s *Pickup) SetDirection(trg info.Point)            {}
func (s *Pickup) SetDirectionToClosestEnemy()            {}
func (s *Pickup) CalcTempDirection(trg info.Point) info.Point {
	return info.DefaultDirection()
}

func (s *Pickup) Type() info.TargettableType                           { return info.TargettableGadget }
func (s *Pickup) Attack(*info.AttackEvent, glog.Event) (float64, bool) { return 0, false }
