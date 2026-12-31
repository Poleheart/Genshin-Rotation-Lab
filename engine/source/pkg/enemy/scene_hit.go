package enemy

import (
	"fmt"
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (e *Enemy) InReach(a *info.AttackInfo, report bool) bool {
	if e.phase == nil || e.phase.body == nil || e.phase.body.unit.Height <= 0 {
		return true
	}
	u := e.phase.body
	kind := "other"
	switch a.AttackTag {
	case attacks.AttackTagNormal:
		kind = "normal"
	case attacks.AttackTagExtra:
		kind = "charged"
	case attacks.AttackTagPlunge:
		kind = "plunge"
	case attacks.AttackTagElementalArt, attacks.AttackTagElementalArtHold:
		kind = "skill"
	case attacks.AttackTagElementalBurst:
		kind = "burst"
	case attacks.AttackTagSandroneBeam:
		kind = "ranged"
	}
	if a.StrikeType == attacks.StrikeTypePierce || a.ICDTag == attacks.ICDTagSandroneExtraAttackLaser || a.ICDTag == attacks.ICDTagSandroneExtraAttackSweepingFire {
		kind = "ranged"
	}
	height, ok := u.scene.d.Scene.Reach[kind]
	if !ok {
		height = 1.5
	}
	if u.unit.Height <= height {
		return true
	}
	if report {
		msg := fmt.Sprintf("高度不足 · 触达 %g 米，目标 %g 米", height, u.unit.Height)
		u.marker("height", u.unit.Node, msg, height)
		u.s.note(e, u.unit.Node, msg, height)
	}
	return false
}

type sceneProbe struct {
	u                               *sceneBody
	a                               *info.AttackEvent
	prev                            *sceneProbe
	applied                         float64
	frozen, valid, stellar, shatter bool
	restore                         func()
}

func (b *sceneState) watchReactions() {
	for _, kind := range []event.Event{event.OnMelt, event.OnCrystallizeCryo, event.OnSwirlCryo, event.OnSuperconduct, event.OnStellarConduct, event.OnStellarSwirl, event.OnShatter} {
		b.c.Events.Subscribe(kind, func(args ...any) {
			if len(args) < 2 {
				return
			}
			e, _ := args[0].(*Enemy)
			if e == nil || e.phase == nil || e.phase.body == nil {
				return
			}
			p := e.phase.body.probe
			if p == nil || p.a != args[1] {
				return
			}
			p.valid = true
			if kind == event.OnShatter {
				p.shatter = true
			}
			if kind == event.OnStellarConduct || kind == event.OnStellarSwirl {
				p.stellar = true
			}
		}, "scene-reaction")
	}
}

func (u *sceneBody) protector() *sceneBody {
	if t := u.shared; t != nil && t.e.IsAlive() && t.s.shield > 0 {
		return t
	}
	return u
}
func (u *sceneBody) detach() {
	u.shared = nil
	for _, other := range u.scene.units {
		if other.shared == u {
			other.shared = nil
		}
	}
}
func (u *sceneBody) observe(a *info.AttackEvent) *sceneProbe {
	p := &sceneProbe{u: u, a: a, prev: u.probe, frozen: u.e.GetAuraDurability(info.ReactionModKeyFrozen) > info.ZeroDur}
	u.probe = p
	owner := u.protector()
	// A frozen breakable element shell exposes its frozen layer. Adding a
	// second, synthetic hydro aura here would turn an ice swirl into a water swirl.
	if owner.rule != nil && owner.s.shield > 0 && !(p.frozen && owner.rule.BreakFrozen && owner.ward == "hydro") {
		mod := info.ReactionModKey(slices.Index(info.ModifierString, owner.ward))
		if r, ok := u.e.Reactable.(interface {
			LendWardAura(info.ReactionModKey, info.Durability) func()
		}); ok {
			p.restore = r.LendWardAura(mod, info.Durability(25*math.Min(4, owner.s.shield)))
		}
	}
	return p
}
func (p *sceneProbe) close() {
	p.u.probe = p.prev
	if p.restore != nil {
		p.restore()
	}
}

func wardName(key string) string {
	switch key {
	case "hp":
		return "吸收盾"
	case "hydro":
		return "水元素盾"
	case "pyro":
		return "火元素盾"
	case "cryo":
		return "冰元素盾"
	case "electro":
		return "雷元素盾"
	case "dendro":
		return "草元素盾"
	default:
		return "护盾"
	}
}

func (u *sceneBody) setWard(kind string, v float64, node string, rule *SceneWard) {
	u.detach()
	if v == 0 {
		kind = ""
		rule = nil
	}
	u.ward = kind
	u.rule = rule
	u.s.shield = v
	u.source = node
	if v > 0 {
		u.wardLost = false
	}
}

func (u *sceneBody) breakWard(f sceneFact) {
	if u.ward == "" || u.wardLost || !u.e.IsAlive() {
		return
	}
	u.detach()
	u.wardLost = true
	f.body = u
	msg := "击破" + wardName(u.ward)
	if u.rule != nil && u.rule.Armor {
		msg = "击破装甲"
	}
	u.ward = ""
	u.rule = nil
	u.s.shield = 0
	u.note(u.source, msg, f.shaved)
	u.scene.fire("wardBreak", "", f)
}

func (u *sceneBody) resolve(raw float64, p *sceneProbe) phaseHit {
	s, b := u.s, u.scene
	h := phaseHit{before: s.hp, arkhe: p.a.Info.Arkhe}
	if s.retired || !u.e.IsAlive() || b.units[s.index] != u {
		return h
	}
	f := sceneFact{body: u, before: s.hp, applied: p.applied, frozen: p.frozen, reacted: p.a.Reacted || p.valid}
	raw = max(0, raw)
	holder := u.protector()
	start := holder.s.shield
	// In a manual rehearsal the body still receives elements and reactions.
	// Shield depletion, including a shatter shortcut, belongs to the selected input only.
	if start > 0 {
		if holder.rule == nil {
			if !b.d.Scene.Manual {
				h.absorbed = min(start, raw)
				holder.s.shield -= h.absorbed
				holder.s.blocked += h.absorbed
				raw -= h.absorbed
			} else {
				raw = 0
			}
			if h.absorbed > 0 {
				u.note(holder.source, "护盾吸收", h.absorbed)
			}
		} else {
			if !holder.rule.Armor {
				raw = 0
			}
			ele := p.a.Info.Element
			if !b.d.Scene.Manual {
				switch {
				case holder.rule.BreakFrozen && p.frozen && (p.shatter || p.valid && p.applied > 0):
					f.shaved = start
					u.note(holder.source, "冻结后触发破坏", start)
				case p.applied > 0:
					rate := holder.rule.Rates[ele.String()]
					if holder.rule.Stellar > 0 && (p.stellar || p.a.Info.AttackTag.IsStellar()) && (ele == attributes.Electro || ele == attributes.Cryo || ele == attributes.Anemo) {
						rate = holder.rule.Stellar
					}
					f.shaved = min(p.applied*rate, start)
				}
				holder.s.shield = max(0, start-f.shaved)
				if holder.s.shield < 1e-8 {
					holder.s.shield = 0
					f.shaved = start
				}
				holder.shaved += f.shaved
				if f.shaved > 0 {
					u.note(holder.source, fmt.Sprintf("削盾 %g → %g", roundedGauge(start), roundedGauge(holder.s.shield)), f.shaved)
				} else if b.c.Flags.LogDebug {
					msg := "本次命中未发生有效附着"
					if p.applied > 0 {
						msg = "本次附着没有削减护盾"
					}
					u.marker("ward", holder.source, msg, 0)
				}
			}
		}
	}
	h.lost = max(0, min(s.hp-u.floor, raw))
	s.hp -= h.lost
	s.total += h.lost
	f.lost = h.lost
	f.absorbed = h.absorbed
	// A lethal hit on an armored enemy takes priority over re-arm timers.
	if s.hp <= 0 {
		u.end(u.unit.Node, true)
		if h.lost > 0 {
			u.dropParticles()
		}
		return h
	}
	broke := start > 0 && holder.s.shield == 0
	if broke {
		holder.breakWard(f)
	}
	if u.e.IsAlive() {
		b.fire("impact", "", f)
	}
	return h
}
func roundedGauge(v float64) float64 { return math.Round(v*10000) / 10000 }
