// Package enemy implements an enemey target
package enemy

import (
	"strings"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/task"
	"github.com/genshinsim/gcsim/pkg/modifier"
	"github.com/genshinsim/gcsim/pkg/reactable"
	"github.com/genshinsim/gcsim/pkg/target"
)

type Enemy struct {
	behavior *behaviorState
	phase    *phaseState
	dummy    *dummyAura
	lab      *encounter // RotationLab: independent state per enemy and iteration.
	*target.Target
	info.Reactable

	Level   int
	resists map[attributes.Element]float64
	prof    info.EnemyProfile
	hp      float64
	maxhp   float64

	damageTaken       float64
	lastParticleDrop  int
	particleDropIndex int // for custom HP drops

	// mods
	mods []modifier.Mod

	// hitlag stuff
	frozenFrames int
	queue        *task.Handler
}

func New(core *core.Core, p info.EnemyProfile) *Enemy {
	e := &Enemy{lab: newEncounter()}
	if spec.PolestarPulseFrames > 0 && spec.PolestarPulseFrames <= 10800 {
		core.Flags.Custom[reactable.PolestarIntervalKey] = float64(spec.PolestarPulseFrames)
	}
	if spec.PolestarFrames > 0 && spec.PolestarFrames <= 10800 {
		core.Flags.Custom[reactable.PolestarDurationKey] = float64(spec.PolestarFrames)
	}
	e.queue = task.New(&core.F)
	e.Level = p.Level
	// TODO: do we need to clone this map isntead?
	e.resists = p.Resist
	// TODO: this is kinda redundant to keep both profile and lvl/resist
	e.prof = p
	e.Target = target.New(core, info.Point{X: p.Pos.X, Y: p.Pos.Y}, p.Pos.R)
	// TODO: should pass in a info.Reactable instead
	e.Reactable = hacks.NewReactable(e, core)
	e.SetFreezeResist(e.prof.FreezeResist)
	e.mods = make([]modifier.Mod, 0, 10)
	if core.Combat.DamageMode {
		e.hp = p.HP
		e.maxhp = p.HP
	}
	return e
}

func (e *Enemy) Type() info.TargettableType { return info.TargettableEnemy }

func (e *Enemy) PullWeight() int { return e.prof.PullWeight }

// Petrification takes effect before the impact checks Shatter. Its clock
// belongs to this target and is independent of the attacker's modifiers.
const petrifyKey = "core.petrified"

func (e *Enemy) Petrify(frames int, hitlag bool) {
	if frames <= 0 {
		e.DeleteStatus(petrifyKey)
		return
	}
	if e.prof.PetrifyImmune || !e.IsAlive() {
		return
	}
	e.AddStatus(petrifyKey, frames, hitlag)
	if x, ok := e.Reactable.(interface{ ClearFrozen() }); ok {
		x.ClearFrozen()
	}
}
func (e *Enemy) Petrified() bool {
	return e.PetrifyRemaining() > 0
}
func (e *Enemy) PetrifyRemaining() int {
	if expiry := e.StatusExpiry(petrifyKey); expiry > 0 {
		return max(0, expiry-e.Core.F)
	}
	return 0
}

// IsSlime uses the catalog key or the local legend rule. Enemy names
// displayed by a user are not a classification and may be freely edited.
func (e *Enemy) IsSlime() bool {
	return (e.lab != nil && e.lab.Rule == "prism") || strings.HasSuffix(e.prof.MonsterName, "slime")
}

// HasHealthPool is target-local. Finite encounters can run on the timed
// simulator clock alongside objects without a health bar.
func (e *Enemy) HasHealthPool() bool { return e.MaxHP() > 0 }

func (e *Enemy) MaxHP() float64 {
	if e.phase != nil {
		return e.phase.maxHP
	}
	if e.lab != nil {
		return e.lab.HP
	}
	return e.maxhp
}
func (e *Enemy) HP() float64 {
	if e.phase != nil {
		return e.phase.hp
	}
	if e.lab != nil {
		return e.lab.hp
	}
	return e.hp
}
func (e *Enemy) Kill() {
	if s := e.phase; s != nil {
		s.hp = 0
		s.end(e, "", true)
		return
	}
	e.killTarget()
}
func (e *Enemy) killTarget() {
	e.Alive = false
	if e.behavior != nil {
		e.behavior.cancel(e, "已退场")
	}
	if e.Key() == e.Core.Combat.DefaultTarget {
		player := e.Core.Combat.Player()
		// try setting default target to closest enemy to player if target died
		enemy := e.Core.Combat.ClosestEnemy(player.Pos())
		if enemy == nil {
			// all enemies dead, do nothing for now
			return
		}
		e.Core.Combat.DefaultTarget = enemy.Key()
		e.Core.Combat.Log.NewEvent("default target changed on enemy death", glog.LogWarnings, -1)
		player.SetDirection(enemy.Pos())
	}
}

func (e *Enemy) Direction() info.Point {
	if b := e.behavior; b != nil && b.ready {
		return b.dir
	}
	return e.Target.Direction()
}
func (e *Enemy) SetDirection(trg info.Point) {
	if b := e.behavior; b != nil && trg != e.Pos() {
		b.dir = info.CalcDirection(e.Pos(), trg)
	}
}
func (e *Enemy) SetDirectionToClosestEnemy() {}
func (e *Enemy) CalcTempDirection(trg info.Point) info.Point {
	if e.behavior != nil && trg != e.Pos() {
		return info.CalcDirection(e.Pos(), trg)
	}
	return info.DefaultDirection()
}
