package talkingstick

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Weapon struct{ Index int }

func (w *Weapon) SetIndex(idx int) { w.Index = idx }
func (w *Weapon) Init() error      { return nil }

func NewWeapon(c *core.Core, char *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	r := float64(p.Refine)
	atk := make([]float64, attributes.EndStatType)
	atk[attributes.ATKP] = 0.12 + r*0.04
	elem := make([]float64, attributes.EndStatType)
	for i := attributes.PyroP; i <= attributes.DendroP; i++ {
		elem[i] = 0.09 + r*0.03
	}
	apply := func(key string, values []float64) {
		if char.StatusIsActive(key + "-icd") {
			return
		}
		char.AddStatus(key+"-icd", 720, true)
		char.AddStatMod(character.StatMod{
			Base:         modifier.NewBaseWithHitlag(key, 900),
			AffectedStat: attributes.NoStat,
			Amount:       func() []float64 { return values },
		})
	}
	c.Events.Subscribe(event.OnCharacterAura, func(args ...any) {
		if args[0].(int) != char.Index() {
			return
		}
		switch args[1].(attributes.Element) {
		case attributes.Pyro:
			apply("talking-stick-atk", atk)
		case attributes.Hydro, attributes.Cryo, attributes.Electro, attributes.Dendro:
			apply("talking-stick-element", elem)
		}
	}, "talking-stick-"+char.Base.Key.String())
	return &Weapon{}, nil
}
