package blueprint

import (
	"math"

	"github.com/genshinsim/gcsim/internal/template/nightsoul"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

func readNightsoul(h *character.CharWrapper, what string) float64 {
	if h == nil || h.NightsoulPool == nil {
		return 0
	}
	switch what {
	case "nightActive":
		return num(h.NightsoulPool.HasBlessing())
	case "nightPoints":
		return h.NightsoulPool.Points()
	case "nightLimit":
		return h.NightsoulPool.Limit()
	}
	return 0
}

// The six operations are independent. A graph decides whether exhausting
// the pool ends a stance immediately, after an animation, or not at all.
func (o *abilityOverride) applyNightsoul(op string, amount float64) {
	if o.owner == nil || math.IsNaN(amount) || math.IsInf(amount, 0) {
		return
	}
	amount = max(0, min(amount, 1e8))
	p := o.owner.NightsoulPool
	if p == nil {
		if op == "nightEnd" || op == "nightClear" || op == "nightSpend" {
			return
		}
		p = nightsoul.New(o.c, o.owner)
	}
	switch op {
	case "nightLimit":
		p.SetLimit(amount)
	case "nightBegin":
		if cap := p.Limit(); cap > 0 {
			amount = min(amount, cap)
		}
		p.EnterBlessing(amount)
	case "nightEnd":
		if p.HasBlessing() {
			p.ExitBlessing()
		}
	case "nightGive":
		if amount > 0 {
			p.GeneratePoints(amount)
		}
	case "nightSpend":
		if amount > 0 {
			p.ConsumePoints(amount)
		}
	case "nightClear":
		p.ClearPoints()
	}
}

func (a *customActor) Condition(fields []string) (any, error) {
	if len(fields) == 2 && fields[0] == "nightsoul" {
		switch fields[1] {
		case "state":
			return readNightsoul(a.CharWrapper, "nightActive") != 0, nil
		case "points":
			return readNightsoul(a.CharWrapper, "nightPoints"), nil
		case "limit":
			return readNightsoul(a.CharWrapper, "nightLimit"), nil
		case "duration":
			return a.StatusDuration(nightsoul.NightsoulBlessingStatus), nil
		}
	}
	// Resolve editable readouts through the same pure expressions as the
	// frame inspector. Keep the built-in action and resource names reserved.
	if a.bus != nil && (len(fields) == 1 || len(fields) == 2 && fields[0] == "readout") {
		name := fields[len(fields)-1]
		// LabActorResources writes the last occurrence of a shared label.
		for i := len(a.bus.graphs) - 1; i >= 0; i-- {
			g := a.bus.graphs[i]
			for _, r := range g.spec.Reads {
				if r.Name == name {
					return g.eval(r.Value), nil
				}
			}
		}
	}
	return a.Character.Condition(fields)
}

// A supplemental pulse inherits the real strike. It does not reset the
// team's natural cooldown or create another hit.
func (o *abilityOverride) additionalNightPulse(node string) {
	b := bus(o.c)
	if b.inNightPulse || b.current != nil && b.current.name == "core.nightsoulBurst" {
		b.fail("节点 %s 不可从夜魂迸发事件再次触发夜魂迸发", node)
		return
	}
	h := o.hook
	if h == nil || h.attack == nil || h.target == nil || h.target.Type() != info.TargettableEnemy {
		b.fail("节点 %s 需要在攻击命中敌人的回调中触发夜魂迸发", node)
		return
	}
	b.inNightPulse = true
	defer func() { b.inNightPulse = false }()
	o.c.Events.Emit(event.OnNightsoulBurst, h.target, h.attack)
}
