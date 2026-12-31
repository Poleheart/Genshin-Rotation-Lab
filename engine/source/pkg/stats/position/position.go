package position

import (
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/stats"
)

func init() {
	stats.Register(stats.Config{
		Name: "position",
		New:  NewStat,
	})
}

type buffer struct {
	targetOverlap bool
}

func NewStat(core *core.Core) (stats.Collector, error) {
	out := buffer{
		targetOverlap: overlaps(core.Combat.Enemies(), core.Combat.PhaseTargets),
	}

	core.Events.Subscribe(event.OnTargetMoved, func(args ...any) {
		target := args[0].(info.Target)
		if core.Combat.PhaseTargets && !target.IsAlive() {
			return
		}

		for _, enemy := range core.Combat.Enemies() {
			if enemy.Key() == target.Key() || core.Combat.PhaseTargets && !enemy.IsAlive() {
				continue
			}
			if target.WillCollide(enemy.Shape()) {
				out.targetOverlap = true
			}
		}
	}, "stats-target-overlap")

	return &out, nil
}

// Scene slots reserve space in the statistics array, never in the arena.
func overlaps(targets []info.Target, phased bool) bool {
	for i := range targets {
		if phased && !targets[i].IsAlive() {
			continue
		}
		for j := i + 1; j < len(targets); j++ {
			if phased && !targets[j].IsAlive() {
				continue
			}
			if targets[i].WillCollide(targets[j].Shape()) {
				return true
			}
		}
	}
	return false
}

func (b buffer) Flush(core *core.Core, result *stats.Result) {
	result.TargetOverlap = b.targetOverlap
}
