package blueprint

import (
	"github.com/genshinsim/gcsim/internal/template/dendrocore"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

// A converted core still occupies one of the shared gadget slots. It can be
// hit, but its expiry and its replacement no longer launch a Bloom attack.
type dormantCore struct {
	*gadget.Gadget
	owner *character.CharWrapper
}

func (q *dormantCore) HandleAttack(atk *info.AttackEvent) float64 {
	q.Core.Events.Emit(event.OnGadgetHit, q, atk)
	return 0
}

func coreMatches(t info.Target, group string, h *character.CharWrapper) bool {
	if t == nil {
		return false
	}
	switch x := t.(type) {
	case *dendrocore.Gadget:
		return x.GadgetTyp() == info.GadgetTypDendroCore && (group == "bloomCores" || group == "cores" && !x.Bountiful() || group == "bountifulCores" && x.Bountiful())
	case *dormantCore:
		return group == "convertedCores" || group == "ownCores" && x.owner == h
	}
	return false
}

// Gadgets can be removed without Kill (which would explode a normal core).
// Never revive a retained handle through an event or a saved object set.
func (b *signalBus) currentTarget(q object) bool {
	if q.t == nil || q.t.Type() != info.TargettableGadget {
		return q.alive()
	}
	for _, v := range b.c.Combat.Gadgets() {
		if v == q.t {
			return q.alive()
		}
	}
	return false
}
func (o *abilityOverride) coreCommand(a CharAction, c *Command) {
	list := o.port.selectObjects(c.Targets)
	radius := 0.
	if c.Op == "convertCore" || c.Op == "bountifulCore" {
		radius = o.eval(a.Amount)
		if !(radius >= 0 && radius <= 120) {
			bus(o.c).fail("节点 %s 草原核半径应在 0 至 120 米之间", a.Node)
			return
		}
	}
	for _, q := range list {
		if !o.port.bus.currentTarget(q) {
			continue
		}
		explosive := coreMatches(q.t, "bloomCores", o.owner)
		if !explosive && (c.Op != "takeCore" || !coreMatches(q.t, "convertedCores", o.owner)) {
			continue
		}
		target := q.t
		switch c.Op {
		case "bountifulCore":
			if !coreMatches(q.t, "cores", o.owner) {
				continue
			}
			target.(*dendrocore.Gadget).MakeBountiful(c.Duration, radius)
		case "setCoreLife":
			// Let the selected explosive core expire on its normal tick. Ownership, reaction
			// snapshot, the core cap and conversion during the wait all stay intact.
			target.(*dendrocore.Gadget).Duration = c.Duration
		case "detonateCore":
			target.(*dendrocore.Gadget).Kill()
		case "takeCore":
			o.c.Combat.RemoveGadget(target.Key())
		case "convertCore":
			o.c.Combat.RemoveGadget(target.Key())
			z := &dormantCore{Gadget: gadget.New(o.c, target.Pos(), radius, info.GadgetTypDendroCore), owner: o.owner}
			z.Duration = c.Duration
			o.c.Combat.AddGadget(z)
		}
		o.c.Log.NewEvent("blueprint dendro core", glog.LogElementEvent, o.owner.Index()).Write("core_id", target.Key()).Write("operation", c.Op).Write("duration", c.Duration)
		if t := o.c.Trace; t != nil {
			key := map[string]string{"bountifulCore": "转化为丰穰之核", "takeCore": "移除草原核", "convertCore": "转化草原核", "detonateCore": "引爆草原核", "setCoreLife": "设置草原核剩余帧"}[c.Op]
			line := o.at(a.Addr, "consume", key)
			line.Node, line.Port = a.Node, "objects"
			id := int(target.Key())
			line.Target = &id
			t.Put(line)
		}
	}
}
