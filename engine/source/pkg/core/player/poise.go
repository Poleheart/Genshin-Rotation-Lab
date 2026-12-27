package player

import (
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

// Gauge and clock are per member. Only a resolved hit mutates the state.
// Queries from the frame viewer, forecasts or node conditions are read-only.
type poiseState struct {
	left        float64
	frame       int
	brokenUntil int
}
type poiseMod struct {
	actor  int
	key    string
	sample func() float64
}

func (h *Handler) AddPoiseMod(actor int, key string, sample func() float64) {
	if actor < 0 || actor >= len(h.chars) || key == "" || sample == nil {
		return
	}
	for i, v := range h.poiseMods {
		if v.actor == actor && v.key == key {
			h.poiseMods[i].sample = sample
			return
		}
	}
	h.poiseMods = append(h.poiseMods, poiseMod{actor, key, sample})
}

// AddConditionalPoise samples the state on each hit so extensions, early
// exits and hitlag use the exact same lifetime as the underlying ability.
func (h *Handler) AddConditionalPoise(actor int, key string, reduction float64, active func() bool) {
	h.AddPoiseMod(actor, key, func() float64 {
		if active() {
			return reduction
		}
		return 0
	})
}

func (h *Handler) RemovePoiseMod(actor int, key string) {
	h.poiseMods = slices.DeleteFunc(h.poiseMods, func(v poiseMod) bool { return v.actor == actor && v.key == key })
}
func (h *Handler) TracksPoise(actor int) bool {
	if _, ok := h.poise[actor]; ok {
		return true
	}
	for _, m := range h.poiseMods {
		if m.actor == actor {
			return true
		}
	}
	return false
}

func (h *Handler) PoiseFactor(actor int) float64 {
	if h.ResistsControl(actor) {
		return 0
	}
	factor := 1.0
	for _, m := range h.poiseMods {
		if m.actor == actor {
			v := m.sample()
			if !math.IsNaN(v) && !math.IsInf(v, 0) {
				factor *= max(0, 1-v)
			}
		}
	}
	return factor
}

func (h *Handler) poiseProfile(actor int) (limit, perSecond float64, reset int) {
	if actor < 0 || actor >= len(h.chars) {
		return 0, 0, 0
	}
	a := h.chars[actor]
	ranged := a.Weapon.Class == info.WeaponClassBow || a.Weapon.Class == info.WeaponClassCatalyst
	if a.PoiseClass == character.PoiseRanged || (a.PoiseClass == character.PoiseByWeapon && ranged) {
		return 50, 3, 180
	}
	return 100, 5, 120
}

func (h *Handler) MaxPoise(actor int) float64 {
	maximum, _, _ := h.poiseProfile(actor)
	return maximum
}
func (h *Handler) PoiseLeft(actor int) float64 {
	maximum, refill, _ := h.poiseProfile(actor)
	p, ok := h.poise[actor]
	if !ok {
		return maximum
	}
	if p.left <= 0 {
		if *h.F < p.brokenUntil {
			return 0
		}
		return maximum
	}
	return min(maximum, p.left+float64(max(0, *h.F-p.frame))*refill/60)
}

// An absorbed hit, a voluntary HP cost or a drain prevented by a loss check
// never reaches the gauge. A zero PoiseDMG keeps existing vulnerable windows.
func (h *Handler) applyPoise(d *info.DrainInfo) {
	d.PoiseLoss, d.PoiseBroken = 0, false
	if !d.External || !(d.Amount > 0) || !(d.PoiseDMG > 0) || math.IsInf(d.PoiseDMG, 0) {
		return
	}
	i := d.ActorIndex
	left := h.PoiseLeft(i)
	if left <= 0 {
		return
	}
	d.PoiseLoss = min(left, d.PoiseDMG*h.PoiseFactor(i))
	if !(d.PoiseLoss > 0) {
		return
	}
	if h.poise == nil {
		h.poise = map[int]poiseState{}
	}
	state := poiseState{left: left - d.PoiseLoss, frame: *h.F}
	if state.left <= 0 {
		_, _, reset := h.poiseProfile(i)
		state.brokenUntil = *h.F + reset
		d.PoiseBroken = true
	}
	h.poise[i] = state
}
