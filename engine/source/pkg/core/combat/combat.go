// Package combat handles all combat related functionalities including
//   - target tracking
//   - target selection
//   - hitbox collision checking
//   - attack queueing
package combat

import (
	"math/rand"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
	"github.com/genshinsim/gcsim/pkg/core/task"
)

type CharHandler interface {
	CombatByIndex(int) Character
	ApplyHitlag(char int, factor, dur float64)
}

type Character interface {
	ApplyAttackMods(a *info.AttackEvent, t info.Target) []any
}

type Handler struct {
	Lures     LureRegistry // active only for encounters that can switch aggro
	LabMisses []info.LabMiss
	Scene     *spatial.Tape // optional, selected sample only
	Fields    FieldEffects
	Opt
	// PhaseTargets allows enemies to enter and leave during a timed battle.
	PhaseTargets bool
	enemies      []info.Target
	gadgets      []info.Gadget
	player       info.Target
	TotalDamage  float64
	gccount      int
	keycount     info.TargetKey
}

type Opt struct {
	Elements      *rules.ElementSession
	Events        *event.Handler
	Tasks         task.Tasker
	Team          CharHandler
	Rand          *rand.Rand
	Debug         bool
	Log           glog.Logger
	DamageMode    bool
	DefHalt       bool
	EnableHitlag  bool
	DefaultTarget info.TargetKey // index for default target
}

func New(opt Opt) *Handler {
	h := &Handler{
		Opt:      opt,
		keycount: 1,
	}
	h.enemies = make([]info.Target, 0, 5)
	h.gadgets = make([]info.Gadget, 0, 10)

	return h
}

// RecordScene installs the same observer for live rehearsals and report samples.
// It only snapshots the current target and pose, without triggering aim updates.
func (h *Handler) RecordScene(seed uint64, f *int) *spatial.Tape {
	scene := spatial.New(seed, f)
	scene.Observer = func() *spatial.Observer {
		if player := h.Player(); player != nil {
			return &spatial.Observer{Pose: spatial.Body(player), PrimaryKey: h.DefaultTarget}
		}
		return nil
	}
	h.Scene = scene
	return scene
}

func (h *Handler) nextkey() info.TargetKey {
	h.keycount++
	return h.keycount - 1
}

func (h *Handler) Tick() {
	// collision check happens before each object ticks (as collision may remove the object)
	// enemy and player does not check for collision
	// gadgets check against player and enemy
	for i := 0; i < len(h.gadgets); i++ {
		if h.gadgets[i] != nil && h.gadgets[i].CollidableWith(info.TargettablePlayer) {
			if h.gadgets[i].WillCollide(h.player.Shape()) {
				h.gadgets[i].CollidedWith(h.player)
			}
		}
		// sanity check in case gadget is gone
		if h.gadgets[i] != nil && h.gadgets[i].CollidableWith(info.TargettableEnemy) {
			for j := 0; j < len(h.enemies) && h.gadgets[i] != nil; j++ {
				if (!h.PhaseTargets || h.enemies[j].IsAlive()) && h.gadgets[i].WillCollide(h.enemies[j].Shape()) {
					h.gadgets[i].CollidedWith(h.enemies[j])
				}
			}
		}
	}
	h.player.Tick()
	for _, v := range h.enemies {
		v.Tick()
	}
	for _, v := range h.gadgets {
		if v != nil {
			v.Tick()
		}
	}
	// TODO: clean up every 100 tick reasonable?
	h.gccount++
	if h.gccount > 100 {
		n := 0
		for i, v := range h.gadgets {
			if v != nil {
				h.gadgets[n] = h.gadgets[i]
				n++
			}
		}
		h.gadgets = h.gadgets[:n]
		h.gccount = 0
	}
}
