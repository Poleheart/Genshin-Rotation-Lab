package enemy

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/glog"
)

func (e *Enemy) ApplyHitlag(factor, dur float64) {
	// TODO: extend all hitlag affected buff expiry by dur * (1 - factor) i think
	newHitlag := int(math.Ceil(dur * (1 - factor)))

	// TODO: this is inaccurate for overlapping hitlags of different hitlag factors
	oldFrozen := e.frozenFrames
	e.frozenFrames = max(newHitlag, e.frozenFrames)
	ext := e.frozenFrames - oldFrozen

	var logs []string
	var evt glog.Event
	if e.Core.Flags.LogDebug {
		logs = make([]string, 0, len(e.mods))
		evt = e.Core.Log.NewEvent("enemy hitlag - extending mods", glog.LogHitlagEvent, -1).
			Write("target", e.Key()).
			Write("duration", dur).
			Write("factor", factor).
			Write("frozen_frames", e.frozenFrames).
			SetEnded(e.Core.F + int(math.Ceil(dur)))
	}

	// check resist mods
	for i, v := range e.mods {
		if v.AffectedByHitlag() && v.Expiry() != -1 && v.Expiry() > e.Core.F {
			mod := e.mods[i]
			mod.Extend(mod.Key(), e.Core.Log, -1, ext)
			if e.Core.Flags.LogDebug {
				logs = append(logs, fmt.Sprintf("%v: %v", v.Key(), v.Expiry()))
			}
		}
	}

	e.queue.Extend(ext)

	if e.Core.Flags.LogDebug {
		evt.Write("mods affected", logs)
	}
}

func (e *Enemy) QueueEnemyTask(f func(), delay int) {
	if delay == 0 {
		f()
		return
	}
	e.queue.Add(f, delay)
}

// TrackEnemyTask returns cancellation and the current due frame. The frame
// moves together with the enemy's pending tasks when hitlag is applied.
func (e *Enemy) TrackEnemyTask(f func(), delay int) (func() bool, func() int) {
	return e.queue.Track(f, delay)
}

func (e *Enemy) Tick() {
	// The owner advances the clock for dormant or returning devices.
	// Retired instances must not keep ticking an old aura, AI or hit queue.
	if e.lab != nil && e.lab.duck != nil && !e.IsAlive() {
		return
	}
	if s := e.phase; s != nil {
		if !e.IsAlive() {
			return
		}
		s.tick(e)
		if !e.IsAlive() {
			return
		}
	}
	if e.dummy != nil && e.Core.F >= 0 {
		defer e.refreshDummy()
	}
	if e.lab != nil {
		e.lab.tick(e)
	}
	if e.behavior != nil {
		e.behavior.tick(e)
	}
	if e.frozenFrames > 0 {
		// frozen for this frame
		e.frozenFrames--
		if e.Core.Flags.LogDebug {
			e.Core.Log.NewEvent("enemy skipping tick", glog.LogHitlagEvent, -1).
				Write("target", e.Key()).
				Write("frozen_for", e.frozenFrames)
		}
		e.queue.Run()
		return
	}

	e.queue.Run()
	e.Reactable.Tick()
}
