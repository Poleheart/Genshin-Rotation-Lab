package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/gadget"
)

var (
	sswStackMult   = []float64{0, 2, 2, 3, 3, 3, 3}
	sswStackRadius = []float64{0, 6, 6, 8, 8, 8, 8}
)

const (
	sswDuration = 180
)

type StellarVortex struct {
	*gadget.Gadget
	r *Reactable
}

func (r *Reactable) newStellarVortex() *StellarVortex {
	p := &StellarVortex{r: r}

	p.Gadget = gadget.New(r.core, r.core.Combat.Player().Pos(), 1, info.GadgetTypStellarVortex)
	p.Duration = r.core.Elements.Frames("vortex", "duration", sswDuration)
	p.ThinkInterval = p.Duration + 1
	p.OnKill = p.explode
	p.OnExpiry = p.explode
	r.core.Combat.AddGadget(p)
	r.core.Events.Emit(event.OnStellarVortex, p.Gadget, r.sswOwner(), p)
	return p
}

func (r *Reactable) vortexStackValues(stacks int) (int, float64, float64) {
	s := r.core.Elements
	return s.Count("vortex", "limit", sswMaxStacks), s.StackValue("vortexLevels", stacks, false, sswStackMult[stacks]), s.StackValue("vortexLevels", stacks, true, sswStackRadius[stacks])
}
func (p *StellarVortex) LabStellar() []any {
	n := p.r.sswStacks()
	row := []any{"vortex", p.Key(), p.Duration, n, p.GadgetTyp() == info.GadgetTypWanderingVortex}
	limit, mult, radius := p.r.vortexStackValues(n)
	if limit != sswMaxStacks || mult != sswStackMult[n] || radius != sswStackRadius[n] {
		// Slots 5, 6, 8 and 9 are reserved for the Polestar field.
		row = append(row, nil, nil, limit, nil, nil, mult, radius)
	}
	return row
}
func (p *StellarVortex) explode() {
	owner := p.r.sswOwner()
	// A full vortex is marked dead before its kill callback. Notify observers
	// before sampling the individual contributions, also on natural expiry.
	p.Core.Events.Emit(event.OnStellarVortexDetonating, p.Gadget, owner, p)
	contribMap := p.r.sswContributors()
	p.r.removeSSwContributors()
	ai := info.AttackInfo{
		ActorIndex:       owner,
		DamageSrc:        p.Key(),
		Abil:             "Stellar Swirl Detonation",
		AttackTag:        attacks.AttackTagReactionStellarSwirl,
		ICDTag:           attacks.ICDTagNone,      // TODO: use stellar swirl ICD tag
		ICDGroup:         attacks.ICDGroupDefault, // TODO: use stellar swirl ICD group
		StrikeType:       attacks.StrikeTypeDefault,
		Element:          attributes.Cryo,
		Durability:       info.Durability(p.Core.Elements.Param("vortex", "gauge", 25)),
		IgnoreDefPercent: 1,
	}

	stacks := p.r.sswStacks()
	limit, mult, radius := p.r.vortexStackValues(stacks)
	p.Core.Log.NewEvent("stellar vortex detonated", glog.LogElementEvent, owner).
		Write("vortex_id", p.Key()).Write("stacks", stacks).Write("wandering", p.GadgetTyp() == info.GadgetTypWanderingVortex).
		Write("remaining", p.Duration).Write("stack_limit", limit).Write("stack_mult", mult).Write("stack_radius", radius)
	ap := combat.NewCircleHitOnTarget(p, nil, radius)

	for _, e := range p.r.core.Combat.Enemies() {
		if willHit, _ := e.AttackWillLand(ap); !willHit {
			continue
		}
		ai, snap := p.r.calcStellarSwirlDmg(e, ai, ap, contribMap, mult)
		ai.ActorIndex = owner
		p.r.core.QueueAttackWithSnap(ai, snap, combat.NewSingleTargetHit(e.Key()), 0)
	}

	p.r.core.Flags.Custom[sswStackKey] = 0

	p.grantJump()

	p.Core.Events.Emit(event.OnStellarVortexDetonate, owner, &contribMap, &ap, p.Gadget, p)
}

func (p *StellarVortex) grantJump() {
	// The wind that grants the one-use jump reaches farther than the hitbox.
	// Resolve it once for the active player, not once per registered character.
	if p.Core.Combat.Player().Pos().Distance(p.Pos()) <= 12 {
		h := p.Core.Player
		if h.CurrentState() == action.JumpState && h.Airborne() == player.Grounded && p.Core.F-h.CurrentStateStart() <= 10 {
			// The first ten frames approximate the rising part of a jump.
			h.SetAirborne(player.AirborneStellarSwirl)
			p.Core.Status.Delete(player.StellarSwirlAirborneBuff)
		} else {
			p.Core.Status.Add(player.StellarSwirlAirborneBuff, 5*60)
		}
	}
}

func (p *StellarVortex) HandleAttack(atk *info.AttackEvent) float64 { return 0 }

func (p *StellarVortex) Tick() {
	p.Gadget.Tick()
}
