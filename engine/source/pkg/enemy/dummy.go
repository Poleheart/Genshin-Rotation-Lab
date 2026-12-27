// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

type dummyAura struct {
	Element string
	Units   float64
	Fixed   bool
	element attributes.Element
	mod     info.ReactionModKey
	started bool
	floor   info.Durability
}

func (e *Enemy) ConfigureDummy(i int) {
	if e.lab != nil || i >= len(spec.DummyAuras) {
		return
	}
	cfg := spec.DummyAuras[i]
	if cfg.Units < 0.1 || cfg.Units > 4 {
		return
	}
	switch cfg.Element {
	case "pyro":
		cfg.element = attributes.Pyro
		cfg.mod = info.ReactionModKeyPyro
	case "hydro":
		cfg.element = attributes.Hydro
		cfg.mod = info.ReactionModKeyHydro
	case "cryo":
		cfg.element = attributes.Cryo
		cfg.mod = info.ReactionModKeyCryo
	case "electro":
		cfg.element = attributes.Electro
		cfg.mod = info.ReactionModKeyElectro
	case "dendro":
		cfg.element = attributes.Dendro
		cfg.mod = info.ReactionModKeyDendro
	default:
		return
	}
	e.dummy = &cfg
	e.refreshDummy()
}

// Apply a normal gauge without emitting a hit. A fixed aura restores its
// own floor after reactions, without changing player application ICD.
func (e *Enemy) refreshDummy() {
	cfg := e.dummy
	if e.Core.F < 0 || (cfg.started && !cfg.Fixed) {
		return
	}
	first := !cfg.started
	cfg.started = true
	dur := info.Durability(25 * cfg.Units)
	if !first && e.GetAuraDurability(cfg.mod) >= cfg.floor-info.ZeroDur {
		return
	}
	// Reactable stores gauges in four contribution slots. Use slot zero for the test fixture.
	if !e.AttachOrRefill(&info.AttackEvent{Info: info.AttackInfo{Element: cfg.element, Durability: dur, ActorIndex: 0}}) {
		if !cfg.Fixed {
			e.dummy = nil
		}
		return
	}
	if cfg.Fixed {
		// Derive the floor from the actual admission, including edited tax
		// and duration graphs. Do not top up an unchanged gauge every tick.
		cfg.floor = dur * .8
		if e.Core.Elements.Original() != nil {
			cfg.floor = e.GetAuraDurability(cfg.mod)
		}
		e.SetAuraDecayRate(cfg.mod, 0)
	}
	if e.Core.Flags.LogDebug {
		e.Core.Log.NewEvent("training target aura", glog.LogElementEvent, -1).Write("target", e.Key()).Write("first", first).Write("fixed", cfg.Fixed).Write("element", cfg.Element).Write("units", cfg.Units).Write("after", e.ActiveAuraString())
	}
	if !cfg.Fixed {
		e.dummy = nil
	}
}
