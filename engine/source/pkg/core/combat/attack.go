package combat

import (
	"fmt"
	"slices"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// attack returns true if the attack lands
func (h *Handler) attack(t info.Target, a *info.AttackEvent, view *spatial.Attack) (float64, bool) {
	pattern := a.Pattern
	if pattern.Selected != nil {
		if pattern.Selected[t.Key()] != t {
			if view != nil && t.Type() != info.TargettableGadget {
				view.Record(h.Scene, t, "filtered")
			}
			return 0, false
		}
		if pattern.SelectionOnly {
			pattern.Shape = &info.SingleTarget{Target: t.Key()}
		}
	}
	willHit, reason := t.AttackWillLand(pattern)
	if willHit && !info.CanReach(t, &a.Info, true) {
		if view != nil {
			view.Record(h.Scene, t, "height")
		}
		return 0, false
	}
	if !willHit {
		if view != nil && t.Type() != info.TargettableGadget {
			state := "outside"
			switch reason {
			case "no self harm":
				state = "ignored"
			case "target":
				state = "other"
			case "target dead":
				state = "dead"
			case "intersect circle", "intersect rectangle":
			default:
				state = "rejected"
			}
			view.Record(h.Scene, t, state)
		}
		// Move target logs into the "Sim" event log to avoid cluttering main display for stuff like Guoba
		// And obvious things like "Fischl A4 is single target so it didn't hit targets 2-4"
		// TODO: Maybe want to add a separate set of log events for this?
		if h.Debug && t.Type() != info.TargettablePlayer {
			h.Log.NewEventBuildMsg(glog.LogDebugEvent, a.Info.ActorIndex, "skipped ", a.Info.Abil, " ", reason).
				Write("attack_tag", a.Info.AttackTag).
				Write("applied_ele", a.Info.Element).
				Write("dur", a.Info.Durability).
				Write("target", t.Key()).
				Write("info.Shape", a.Pattern.Shape.String())
		}
		return 0, false
	}
	// Capture the position before any before-hit graph moves the target.
	var check *spatial.Check
	if view != nil {
		check = view.Record(h.Scene, t, "hit")
	}
	// make a copy first
	cpy := *a
	// Gadgets receive a target copy too. A converted Pyro/Electro attack
	// must not trigger a core using its old element after hitting an enemy.
	if h.Elements != nil && t.Type() == info.TargettableGadget && !a.Info.SourceIsSim && !a.Info.FromEnemy {
		if route := h.Elements.Route(a.Info.ActorIndex+1, a.Info.Element.String(), int(a.Info.AttackTag), a.Info.Abil); route != nil {
			cpy.Info.Element = attributes.NoElement
			if route.Gauge > 0 {
				cpy.Info.Durability = info.Durability(route.Gauge * 25)
			}
		}
	}
	var submitted func()
	if cpy.Contact != nil && t.Type() == info.TargettableEnemy {
		open := cpy.Contact
		cpy.Contact, cpy.Order = nil, nil
		submitted = open(t, &cpy)
	}
	var previous *spatial.Check
	if h.Scene != nil {
		previous = h.Scene.Enter(check)
	}
	dmg := t.HandleAttack(&cpy)
	if h.Scene != nil {
		h.Scene.Leave(previous)
	}
	if submitted != nil {
		submitted()
	}
	return dmg, true
}

func (h *Handler) ApplyAttack(a *info.AttackEvent) float64 {
	return h.ApplyObserved(a, nil)
}

// ApplyObserved preserves the exact selection that was made by the launching
// graph. It never repeats a target query or alters the attack pattern.
func (h *Handler) ApplyObserved(a *info.AttackEvent, selection *spatial.Selection) float64 {
	h.Events.Emit(event.OnApplyAttack, a)
	return h.ApplyContacts(a, selection)
}

// ApplyContacts resolves one ordered set for an already launched attack.
// Only a new emission is allowed to emit OnApplyAttack.
func (h *Handler) ApplyContacts(a *info.AttackEvent, selection *spatial.Selection) float64 {
	view := h.Scene.Begin(a, selection, false)
	// died := false
	var total float64
	var landed bool
	// check player
	if !a.Pattern.SkipTargets[info.TargettablePlayer] {
		// TODO: we don't check for landed here since attack that hit player should never generate hitlag?
		h.attack(h.player, a, view)
	}
	// check enemies
	if !a.Pattern.SkipTargets[info.TargettableEnemy] {
		targets := h.enemies
		remaining := a.Pattern.TargetLimit
		if a.Order != nil {
			// The graph has already resolved a stable set of enemy instances.
			targets = a.Order
		} else if remaining > 0 || h.PhaseTargets {
			// A reserve activated by a hit cannot retroactively join that attack.
			targets = make([]info.Target, 0, len(h.enemies))
			for _, v := range h.enemies {
				if v != nil && v.IsAlive() {
					targets = append(targets, v)
				}
			}
			if remaining > 0 {
				origin := h.player.Pos()
				sort.SliceStable(targets, func(i, j int) bool {
					x, y := targets[i], targets[j]
					dx, dy := origin.Distance(x.Pos()), origin.Distance(y.Pos())
					if dx == dy {
						return x.Key() < y.Key()
					}
					return dx < dy
				})
			}
		}
		for i, v := range targets {
			if v == nil {
				continue
			}
			if !v.IsAlive() {
				continue
			}
			dmg, l := h.attack(v, a, view)
			total += dmg
			if l {
				if n := a.Normal; n != nil {
					n.Hit(*n.Clock, v.Key())
				}
				landed = true
				if remaining > 0 {
					remaining--
					if remaining == 0 {
						if view != nil {
							for _, other := range targets[i+1:] {
								if info.Undefeated(other) {
									view.Record(h.Scene, other, "limit")
								}
							}
						}
						break
					}
				}
			}
		}
	}
	if n := a.Normal; n != nil && !landed && !a.Pattern.SkipTargets[info.TargettableEnemy] {
		// A locked or filtered attack may have no candidates even though
		// another enemy is alive. Only the whole encounter can prove that
		// there was no target left when this swing was actually tested.
		n.Miss(*n.Clock, !slices.ContainsFunc(h.enemies, info.Undefeated))
	}
	if h.Debug && !landed && !a.Pattern.SkipTargets[info.TargettableEnemy] && a.Lab != nil {
		h.LabMisses = append(h.LabMisses, info.LabMiss{Request: a.Lab.Request, Actor: a.Info.ActorIndex, Ability: a.Info.Abil, Node: a.Lab.Node})
	}
	// check gadgets
	if !a.Pattern.SkipTargets[info.TargettableGadget] {
		for i := 0; i < len(h.gadgets); i++ {
			// sanity check here; possible gadgets died and have not been cleaned up yet
			if h.gadgets[i] == nil {
				continue
			}
			h.attack(h.gadgets[i], a, view)
		}
	}
	// add hitlag to actor but ignore if this is deployable
	if h.EnableHitlag && landed && !a.Info.IsDeployable {
		dur := a.Info.HitlagHaltFrames
		if h.DefHalt && a.Info.CanBeDefenseHalted {
			dur += 3.6 // 0.06
		}
		if dur > 0 {
			h.Team.ApplyHitlag(a.Info.ActorIndex, a.Info.HitlagFactor, dur)
			if h.Debug {
				h.Log.NewEvent(fmt.Sprintf("%v applying hitlag: %.3f", a.Info.Abil, dur), glog.LogHitlagEvent, a.Info.ActorIndex).
					Write("duration", dur).
					Write("factor", a.Info.HitlagFactor)
			}
		}
	}
	return total
}
