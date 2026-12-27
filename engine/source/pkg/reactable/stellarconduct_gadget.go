package reactable

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/gadget"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

const (
	// Added to the pulse, never to the raw count of elemental applications.
	PolestarPulseBonusKey  = "polestar-field-pulse-bonus"
	PolestarFieldStacksKey = PolestarFieldKey + "-stacks"
	PolestarIntervalKey    = "polestar-field-interval"
	PolestarDurationKey    = PolestarFieldKey + "-duration"
	sscRecordKey           = PolestarFieldKey + "-recorded"
	sscFieldDur            = 6 * 60
	sscStackICDKey         = PolestarFieldKey + "-icd"
	sscStackICDDur         = 0.1 * 60
	sscMaxStacks           = 12
	sscThinkInterval       = 4 * 60
)

var stellarConductBuff = []float64{
	0.2,
	0.29,
	0.3,
	0.31,
	0.32,
	0.33,
	0.34,
	0.35,
	0.36,
	0.37,
	0.38,
	0.39,
	0.4,
}

type PolestarField struct {
	*gadget.Gadget
	mCryo     []float64
	mElectro  []float64
	fieldArea info.AttackPattern
	radius    float64
	follow    bool
}

// ProjectPolestar reuses the existing field, so successive creations retain
// the pending application count and the pulse clock.
func ProjectPolestar(c *core.Core, actor int, radius float64, frames int, follow bool) {
	if !(radius > 0 && radius <= 100) || frames < 1 || frames > 36000 || c.Combat.Player() == nil {
		return
	}
	pos := c.Combat.Player().Pos()
	for _, g := range c.Combat.Gadgets() {
		if p, ok := g.(*PolestarField); ok {
			p.follow = follow
			p.place(pos, radius)
			p.Duration = frames
			c.Log.NewEvent("polestar field refreshed", glog.LogElementEvent, actor).Write("field_id", p.Key()).Write("field_frames", p.Duration)
			return
		}
	}
	p := newPolestarField(c, pos, radius, frames, follow)
	c.Log.NewEvent("polestar field created", glog.LogElementEvent, actor).Write("field_id", p.Key()).Write("field_frames", p.Duration)
}

func (p *PolestarField) place(pos info.Point, radius float64) {
	if p.Pos() == pos && p.radius == radius {
		return
	}
	p.SetPos(pos)
	p.radius = radius
	p.fieldArea = combat.NewCircleHitOnTarget(p, nil, radius)
}

func newPolestarField(c *core.Core, pos info.Point, radius float64, frames int, follow bool) *PolestarField {
	p := &PolestarField{follow: follow}
	p.Gadget = gadget.New(c, pos, 1, info.GadgetTypPolestarField)
	p.ThinkInterval = c.Elements.Frames("polestar", "interval", sscThinkInterval)
	if frames := int(c.Flags.Custom[PolestarIntervalKey]); frames > 0 && frames <= 10800 {
		p.ThinkInterval = frames
	}
	p.resetDuration()
	if frames > 0 {
		p.Duration = frames
	}
	p.mCryo = make([]float64, attributes.EndStatType)
	p.mElectro = make([]float64, attributes.EndStatType)
	p.OnThinkInterval = p.refreshBuffs
	p.OnKill = p.unsub
	p.OnExpiry = p.unsub
	p.place(pos, radius)
	c.Combat.AddGadget(p)
	p.Core.Events.Subscribe(event.OnElementApplied, func(args ...any) {
		target := args[0].(info.Target)
		if target.Type() != info.TargettableEnemy {
			return
		}

		if !target.IsWithinArea(p.fieldArea) {
			return
		}

		ai := args[1].(*info.AttackEvent).Info

		switch ai.Element {
		case attributes.Electro:
		case attributes.Cryo:
		default:
			return
		}

		if ai.Durability <= info.ZeroDur {
			return
		}

		if ai.ActorIndex < 0 || ai.ActorIndex >= len(p.Core.Player.Chars()) || p.Core.Flags.Custom[sscRecordKey] >= p.Core.Elements.Param("polestar", "limit", sscMaxStacks) {
			return
		}
		char := p.Core.Player.Chars()[ai.ActorIndex]
		if char.StatusIsActive(sscStackICDKey) {
			return
		}

		char.AddStatus(sscStackICDKey, p.Core.Elements.Frames("polestar", "icd", sscStackICDDur), true)

		p.Core.Flags.Custom[sscRecordKey] = min(p.Core.Flags.Custom[sscRecordKey]+1, p.Core.Elements.Param("polestar", "limit", sscMaxStacks))
		p.Core.Log.NewEvent("Adding polestar field stored stacks", glog.LogElementEvent, ai.ActorIndex).Write("field_id", p.Key()).Write("new_stacks", int(p.Core.Flags.Custom[sscRecordKey])).Write("stack_limit", p.Core.Elements.Count("polestar", "limit", sscMaxStacks))
	}, p.subscriptionKey())

	p.refreshBuffs()
	return p
}

func (p *PolestarField) HandleAttack(atk *info.AttackEvent) float64 { return 0 }

func (p *PolestarField) resetDuration() {
	// A calibration plan can choose a lifetime without changing the
	// pulse clock, recorded hits, or any other simulation.
	p.Duration = p.Core.Elements.Frames("polestar", "duration", sscFieldDur)
	if frames := int(p.Core.Flags.Custom[PolestarDurationKey]); frames > 0 && frames <= 10800 {
		p.Duration = frames
	}
}

func (p *PolestarField) subscriptionKey() string {
	return fmt.Sprintf("stellarconduct-hook-%d", p.Key())
}

func (p *PolestarField) unsub() {
	p.Core.Events.Unsubscribe(event.OnElementApplied, p.subscriptionKey())
	p.Core.Flags.Custom[sscRecordKey] = 0
	p.Core.Flags.Custom[PolestarFieldStacksKey] = 0
	for _, char := range p.Core.Player.Chars() {
		char.DeleteStatus(PolestarFieldKey)
		char.DeleteStatus(sscStackICDKey)
		char.DeleteStatMod(PolestarFieldKey + "-cryo")
		char.DeleteStatMod(PolestarFieldKey + "-electro")
		char.SetTag(PolestarFieldStacksKey, 0)
	}
	// The previous pulse can have reached targets outside the current disk.
	for _, target := range p.Core.Combat.Enemies() {
		if e, ok := target.(info.Enemy); ok {
			e.DeleteResistMod(StellarConductShredKey)
		}
	}
	p.Core.Log.NewEvent("polestar field ended", glog.LogElementEvent, -1).Write("field_id", p.Key())
}

func (p *PolestarField) refreshBuffs() {
	// Bridge the deadline through the pulse. A duration refresh never
	// rephases the pulse clock, including for a non-standard interval.
	buffDuration := p.ThinkInterval + 1
	oldStacks := int(p.Core.Flags.Custom[PolestarFieldStacksKey])
	newStacks := min(p.Core.Elements.Count("polestar", "limit", sscMaxStacks), int(p.Core.Flags.Custom[sscRecordKey]+p.Core.Flags.Custom[PolestarPulseBonusKey]))
	p.Core.Flags.Custom[PolestarFieldStacksKey] = float64(newStacks)
	p.Core.Flags.Custom[sscRecordKey] = 0
	power, bonus := p.stackValues(newStacks)
	if p.Core.F != p.Src() {
		p.Core.Log.NewEvent("Updating polestar field buff stacks", glog.LogElementEvent, -1).
			Write("field_id", p.Key()).Write("old_stacks", oldStacks).Write("new_stacks", newStacks).
			Write("stack_bonus", bonus).Write("stack_mult", power)
	}

	for _, e := range p.Core.Combat.EnemiesWithinArea(p.fieldArea, nil) {
		e.AddResistMod(info.ResistMod{
			Base:  modifier.NewBaseWithHitlag(StellarConductShredKey, buffDuration),
			Ele:   attributes.Physical,
			Value: -p.Core.Elements.Param("polestar", "shred", .4),
		})
	}

	if !p.Core.Combat.Player().IsWithinArea(p.fieldArea) {
		return
	}
	for _, char := range p.Core.Player.Chars() {
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag(PolestarFieldKey+"-cryo", buffDuration),
			AffectedStat: attributes.CryoP,
			Amount: func() []float64 {
				if !char.StatusIsActive(PolestarFieldKey) {
					return nil
				}

				p.mCryo[attributes.CryoP] = bonus
				return p.mCryo
			},
		})

		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag(PolestarFieldKey+"-electro", buffDuration),
			AffectedStat: attributes.ElectroP,
			Amount: func() []float64 {
				if !char.StatusIsActive(PolestarFieldKey) {
					return nil
				}

				p.mElectro[attributes.ElectroP] = bonus
				return p.mElectro
			},
		})

		char.AddStatus(PolestarFieldKey, buffDuration, true)
		char.SetTag(PolestarFieldStacksKey, newStacks)
	}
}

func (p *PolestarField) stackValues(level int) (float64, float64) {
	s := p.Core.Elements
	return s.StackValue("polestarLevels", level, false, StellarconductMult[level]), s.StackValue("polestarLevels", level, true, stellarConductBuff[level])
}
func (p *PolestarField) LabFieldShape() info.Shape { return p.fieldArea.Shape }
func (p *PolestarField) LabStellar() []any {
	n := int(p.Core.Flags.Custom[PolestarFieldStacksKey])
	row := []any{"field", p.Key(), p.Duration, int(p.Core.Flags.Custom[sscRecordKey]), n, p.ThinkInterval - (p.Core.F-p.Src())%p.ThinkInterval, p.Core.Combat.Player().IsWithinArea(p.fieldArea)}
	// Keep the old frame ABI for an unedited rule. Optional fields carry
	// the exact values when a custom curve or cap overrides that table.
	limit := p.Core.Elements.Count("polestar", "limit", sscMaxStacks)
	power, bonus := p.stackValues(n)
	if limit != sscMaxStacks || power != StellarconductMult[n] || bonus != stellarConductBuff[n] {
		row = append(row, limit, power, bonus*100)
	}
	return row
}
func (p *PolestarField) Tick() {
	if p.follow {
		p.place(p.Core.Combat.Player().Pos(), p.radius)
	}
	p.Gadget.Tick()
}
