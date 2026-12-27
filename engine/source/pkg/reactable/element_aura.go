package reactable

import (
	"math"
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

type extraAura struct {
	start, due, actor, hit int
	units, decay           float64
}

func (v extraAura) at(frame int) float64 {
	if frame >= v.due {
		return 0
	}
	u := v.units - float64(max(frame-v.start, 0))*v.decay
	if u <= 1e-10 {
		return 0
	}
	return u
}

type elementCooldown struct {
	id                string
	actor, group, tag int
}
type extraState struct {
	auras     map[string]extraAura
	cooldowns map[elementCooldown]int
}

func (r *Reactable) extraState() *extraState {
	if r.extra == nil {
		r.extra = &extraState{map[string]extraAura{}, map[elementCooldown]int{}}
	}
	return r.extra
}
func (r *Reactable) expireExtra() {
	if r.extra == nil || len(r.extra.auras) == 0 {
		return
	}
	f, s := r.core.F, r.core.Elements
	for _, e := range s.Source.Elements {
		v, ok := r.extra.auras[e.ID]
		if ok && v.at(f) == 0 {
			delete(r.extra.auras, e.ID)
			if s.Debug {
				s.Emit(rules.ElementRecord{Frame: f, Kind: "expire", SourceFrame: v.start, Hit: v.hit, Actor: v.actor, Target: int(r.self.Key()), Element: e.ID, Before: v.at(f - 1), Due: v.due})
			}
		}
	}
}
func (r *Reactable) appendExtra(out []string) []string {
	// ActiveAuraString uses native raw durability (25 per U) on the wire.
	for _, e := range r.core.Elements.Source.Elements {
		if n := r.extra.auras[e.ID].at(r.core.F); n > 0 {
			out = append(out, e.ID+": "+strconv.FormatFloat(n*25, 'f', 6, 64))
		}
	}
	return out
}

var neutralAuras = map[string]info.ReactionModKey{
	"pyro": info.ReactionModKeyPyro, "electro": info.ReactionModKeyElectro, "hydro": info.ReactionModKeyHydro,
	"cryo": info.ReactionModKeyCryo, "dendro": info.ReactionModKeyDendro,
}

// The owner of a native overlap is the strongest active application.
// Tie-break on party slot, matching the max of the engine's four slots.
// The returned slot is one-based; zero means no active aura.
func (r *Reactable) elementAura(id string) (float64, int) {
	if key, ok := neutralAuras[id]; ok {
		dur := r.GetAuraDurability(key)
		if dur > info.ZeroDur {
			for i, v := range r.Durability[key] {
				if v == dur {
					return float64(v) / 25, i + 1
				}
			}
		}
	} else if r.extra != nil {
		v := r.extra.auras[id]
		if u := v.at(r.core.F); u > 0 {
			return u, v.actor + 1
		}
	}
	return 0, 0
}

func (r *Reactable) consumeAura(id string, units float64) {
	if key, ok := neutralAuras[id]; ok {
		// Only the selected ordinary aura is consumed. Frozen, burning fuel,
		// quicken, shields and other special state remain owned by native logic.
		r.reduceMod(key, min(r.GetAuraDurability(key), info.Durability(units*25)))
		return
	}
	v := r.extra.auras[id]
	left := v.at(r.core.F) - units
	if left <= 1e-10 {
		delete(r.extra.auras, id)
		return
	}
	v.start = r.core.F
	v.units = left
	v.due = min(v.due, v.start+max(1, int(math.Ceil(left/v.decay-1e-10))))
	r.extra.auras[id] = v
}

func (r *Reactable) attachExtra(a *info.AttackEvent) bool {
	c, s, f := a.ElementRule, r.core.Elements, r.core.F
	if c.Attached || !c.Resolved || c.Blocked || c.Duration <= 0 || c.Amount <= 0 {
		return false
	}
	c.Attached = true
	pool := r.extraState().auras
	old := pool[c.Custom].at(f)
	// Refresh the stronger gauge, preserving the previous amount for a weak
	// refill. Duration, owner and slope are set by the new admitted hit.
	amount := max(old, c.Amount)
	pool[c.Custom] = extraAura{start: f, due: f + c.Duration, actor: c.Actor, hit: c.Hit, units: amount, decay: amount / float64(c.Duration)}
	if s.Debug {
		row := c.Row(f, "attach")
		row.Incoming, row.Before, row.After, row.Due, row.Applied = float64(a.Info.Durability)/25, old, amount, f+c.Duration, true
		row.Owner = c.Actor + 1
		s.Emit(row)
	}
	return true
}

func (r *Reactable) applicationInputs(a *info.AttackEvent, existing float64, cooldown int) map[string]float64 {
	h, c := a.Info, a.ElementRule
	level := a.Snapshot.CharLvl
	em := a.Snapshot.Stats[attributes.EM]
	if level <= 0 && h.ActorIndex >= 0 && h.ActorIndex < len(r.core.Player.Chars()) {
		level = r.core.Player.ByIndex(h.ActorIndex).Base.Level
	}
	in := r.core.ElementInputs(h, c.Target, level, em, c.ID())
	in["incoming"], in["existing"], in["cooldown"] = float64(h.Durability)/25, existing, float64(cooldown)
	in["auraCount"], in["hit"], in["sourceFrame"] = float64(r.AuraCount()), float64(c.Hit), float64(a.SourceFrame)
	in["icdGroup"], in["icdTag"] = float64(h.ICDGroup), float64(h.ICDTag)
	return in
}

// Native hit/ICD has already admitted this application. The graph can veto
// or adjust it, never recover a rejected native application or suppress damage.
func (r *Reactable) allowExtra(a *info.AttackEvent) bool {
	c, s, f := a.ElementRule, r.core.Elements, r.core.F
	e := s.Element(c.Custom)
	before, owner := r.elementAura(c.Custom)
	k := elementCooldown{c.Custom, c.Actor, int(a.Info.ICDGroup), int(a.Info.ICDTag)}
	cooldown := 0
	if next, ok := r.extraState().cooldowns[k]; ok {
		cooldown = max(0, next-f)
	}
	in := r.applicationInputs(a, before, cooldown)
	row := c.Row(f, "permit")
	row.Path, row.Owner, row.Before, row.After, row.Incoming = rules.ApplyElement, owner, before, before, in["incoming"]
	v := s.Compute(e.Program, in, &row)
	if !v.Allowed {
		row.Kind, row.Reason = "blocked", "gate"
		if cooldown > 0 {
			row.Reason = "cooldown"
			row.Due = f + cooldown
		}
		s.Emit(row)
		c.Blocked = true
		a.Info.Durability = 0
		return false
	}
	c.Amount, c.Duration = v.Value, int(v.Aux)
	row.Due = f + c.Duration
	if e.Cooldown > 0 {
		r.extra.cooldowns[k] = f + e.Cooldown
	}
	s.Emit(row)
	return true
}
