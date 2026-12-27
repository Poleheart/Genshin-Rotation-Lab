package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/catalog"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

func init() {
	core.RegisterWeaponFunc(keys.LabBlueprint, NewWeapon)
	core.RegisterSetFunc(keys.LabBlueprintSet, NewSet)
	core.RegisterCharacterOverride(wrapCharacter)
	core.RegisterEquipmentEffects(attachModifiers)
}

type weapon struct {
	in      *instance
	index   int
	profile info.WeaponProfile
}

func (w *weapon) SetIndex(i int) { w.index = i }

// LabWeaponStacks keeps the frame readout working for blueprint stacks.
func (w *weapon) LabWeaponStacks() (string, int) {
	if len(w.in.spec.Stacks) == 0 {
		return w.in.spec.Name, 0
	}
	st := w.in.spec.Stacks[0]
	name := st.Name
	if name == "" {
		name = st.ID
	}
	return name, w.in.stackCount(st.ID)
}

func (w *weapon) Init() error { return nil }

// Resolve the authored base and substat before any character (including
// other teammates) can sample the opening panel in its Init hook.
func (w *weapon) ResolveBaseStats(base []float64) error {
	want := w.in.spec.Weapon
	if want == nil || (want.Curve == "" && want.BaseAtk <= 0 && (want.Substat == "" || want.SubstatValue == 0)) {
		return nil
	}
	if want.Curve != "" {
		key, err := keys.WeaponString(want.Curve)
		if err != nil || catalog.WeaponMap[key] == nil {
			return fmt.Errorf("unknown weapon curve %q", want.Curve)
		}
		desired, err := character.WeaponBaseStat(w.profile, catalog.WeaponMap[key])
		if err != nil {
			return err
		}
		copy(base, desired)
		return nil
	}
	atk := base[attributes.BaseATK]
	clear(base)
	if want.BaseAtk > 0 {
		atk = want.BaseAtk
	}
	base[attributes.BaseATK] = atk
	if want.Substat != "" && want.SubstatValue != 0 {
		if stat := statFor(want.Substat); stat >= 0 {
			base[stat] += want.SubstatValue
		}
	}
	return nil
}

func NewWeapon(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) (info.Weapon, error) {
	spec := specFor(h.Base.Key.String(), KindWeapon)
	if spec == nil {
		return nil, fmt.Errorf("blueprint weapon for %v is not loaded", h.Base.Key)
	}
	in := newInstance(c, h, spec, p.Refine, 0, p)
	return &weapon{in: in, profile: p}, nil
}

type artifactSet struct {
	instances []*instance
	index     int
	count     int
}

func (s *artifactSet) SetIndex(i int) { s.index = i }
func (s *artifactSet) GetCount() int  { return s.count }
func (s *artifactSet) Init() error    { return nil }

func NewSet(c *core.Core, h *character.CharWrapper, count int, param map[string]int) (info.Set, error) {
	// The simulator has one catalog slot. Keep independent modifier keys,
	// subscriptions, counters and piece thresholds for every equipped set.
	result := &artifactSet{count: count}
	total := 0
	if loaded != nil {
		for i := range loaded.Items {
			item := &loaded.Items[i]
			if item.Kind != KindSet || item.Who != h.Base.Key.String() {
				continue
			}
			pieces := item.Pieces
			if pieces == 0 {
				pieces = count
			} // legacy single-set snapshots
			total += pieces
			result.instances = append(result.instances, newInstance(c, h, &item.Spec, 1, pieces, info.WeaponProfile{}))
		}
	}
	if total != count || total == 0 {
		return nil, fmt.Errorf("blueprint set count for %v: got %d, want %d", h.Base.Key, total, count)
	}
	return result, nil
}

// Order matches the equipped stack. Each entry owns its timers, keys and stacks.
func attachModifiers(c *core.Core, h *character.CharWrapper, p info.WeaponProfile) {
	if loaded == nil {
		return
	}
	for i := range loaded.Items {
		item := &loaded.Items[i]
		if item.Kind == KindModifier && item.Who == h.Base.Key.String() {
			newInstance(c, h, &item.Spec, p.Refine, item.Pieces, p)
		}
	}
}
