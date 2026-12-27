package flowingpurity

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Weapon struct {
	Index int
}

func (w *Weapon) SetIndex(idx int) { w.Index = idx }
func (w *Weapon) Init() error      { return nil }

// When using an Elemental Skill, All Elemental DMG Bonus will be increased by 8/10/12/14/16% for 15s,
// and a Bond of Life worth 24% of Max HP will be granted. This effect can be triggered once every 10s.
// When the Bond of Life is cleared, every 1,000 HP cleared in the process will provide 2/2.5/3/3.5/4% All Elemental DMG Bonus,
// up to a maximum of 12/15/18/21/24%. This effect lasts 15s.

func NewWeapon(c *core.Core, char *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	w := &Weapon{}
	r := p.Refine

	const icdKey = "flowingpurity-icd"
	const bondKey = "flowingpurity-bond"
	eledmg := 0.06 + float64(r)*0.02
	duration := 15 * 60
	icd := 10 * 60

	m := make([]float64, attributes.EndStatType)
	for i := attributes.PyroP; i <= attributes.DendroP; i++ {
		m[i] = eledmg
	}
	hp := 0.24
	bondPercentage := 0.015 + float64(r)*0.005
	bondDMGPCap := 0.09 + float64(r)*0.03
	debt := 0.0

	c.Events.Subscribe(event.OnSkill, func(args ...any) {
		if c.Player.Active() != char.Index() {
			return
		}
		if char.StatusIsActive(icdKey) {
			return
		}
		char.AddStatus(icdKey, icd, true)

		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag("flowingpurity-eledmg-boost", duration),
			AffectedStat: attributes.NoStat,
			Amount: func() []float64 {
				return m
			},
		})

		if !char.StatusIsActive(bondKey) {
			debt = 0
		}
		char.AddStatus(bondKey, -1, true)

		char.ModifyHPDebtByRatio(hp)
	}, fmt.Sprintf("flowingpurity-eledmg%v", char.Base.Key.String()))

	// Count actual reductions, including partial repayments. Recasting
	// never adds an outstanding balance for a second time.
	c.Events.Subscribe(event.OnHPDebt, func(args ...any) {
		if args[0].(int) != char.Index() || !char.StatusIsActive(bondKey) {
			return
		}
		cleared := args[1].(float64)
		if cleared <= 0 {
			return
		}
		debt += cleared
		if char.CurrentHPDebt() > 0 {
			return
		}
		char.DeleteStatus(bondKey)
		value := min(debt/1000*bondPercentage, bondDMGPCap)
		bond := make([]float64, attributes.EndStatType)
		for i := attributes.PyroP; i <= attributes.DendroP; i++ {
			bond[i] = value
		}
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag("flowingpurity-bond-eledmg-boost", duration),
			AffectedStat: attributes.NoStat,
			Amount: func() []float64 {
				return bond
			},
		})
	}, fmt.Sprintf("flowingpurity-bondeledmg%v", char.Base.Key.String()))
	return w, nil
}
