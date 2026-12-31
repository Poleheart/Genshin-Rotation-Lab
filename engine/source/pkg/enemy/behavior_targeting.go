// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

func (p *BehaviorProfile) usesTargeting() bool {
	return p.SightMargin > 0 || p.MoveMargin > 0 || p.ReacquireFrames > 0 || p.TargetLeader > 0
}

func (p *BehaviorProfile) validateTargeting(profiles []BehaviorProfile, limit int) error {
	if !phaseBound(p.SightMargin, 0, 100) || !phaseBound(p.MoveMargin, 0, 100) ||
		p.ReacquireFrames < 0 || p.ReacquireFrames > 10800 {
		return fmt.Errorf("敌人行为 %s 的脱战余量和移动余量应在 0 到 100 米，重新索敌应在 0 到 10800 帧", p.Node)
	}
	if p.TargetLeader == 0 {
		return nil
	}
	if p.Slot > 0 && p.TargetLeader != p.Slot && p.TargetLeader > 0 && p.TargetLeader <= limit {
		for i := range profiles {
			if profiles[i].Slot == p.TargetLeader && profiles[i].TargetLeader == 0 {
				return nil
			}
		}
	}
	return fmt.Errorf("敌人行为 %s 的协同索敌需要两个不同的明确成员编号，指挥者须独立索敌", p.Node)
}

// Only explicitly enabled actors allocate tracking history. This history
// describes the next decision. A committed cast owns its own aim and lock.
type targetTrack struct {
	focus               behaviorFocus
	actor, leader       int // actor -1 for a lure; leader is a 1-based slot or zero
	since, ready        int
	seen, ever, changed bool
	reason              string
}

// The only data shared between members is a short-lived identity, never a
// coordinate, cooldown or cast. Both tick orders consume frame f-1. Publishing
// on a new body cannot bring back either order from the previous generation.
type targetOrder struct {
	frame int
	actor int
	name  string
	key   int
}

func (b *behaviorState) initTargeting() {
	if b.party == nil || b.party.settings == nil || b.party.settings.Mode != "auto" {
		return
	}
	if b.profile.usesTargeting() {
		b.tracking = &targetTrack{}
	}
	for i := range b.party.settings.Profiles {
		if b.party.settings.Profiles[i].TargetLeader == b.slot+1 {
			b.orders = &[2]targetOrder{{frame: -1}, {frame: -1}}
			break
		}
	}
}

func (b *behaviorState) command(e *Enemy) (behaviorFocus, bool) {
	f, slot := e.Core.F, b.profile.TargetLeader-1
	if b.tracking == nil || f <= 0 || slot < 0 || slot >= e.Core.Combat.EnemyCount() {
		return behaviorFocus{}, false
	}
	leader, ok := e.Core.Combat.Enemy(slot).(*Enemy)
	if !ok || leader.behavior == nil || leader.behavior.party != b.party || leader.behavior.orders == nil ||
		leader.behavior.disabled(leader) != "" {
		return behaviorFocus{}, false
	}
	order := leader.behavior.orders[(f-1)&1]
	if order.frame != f-1 || order.name == "" && order.actor != e.Core.Player.Active() {
		return behaviorFocus{}, false
	}
	return behaviorFocus{name: order.name, key: order.key}, true
}

func (v behaviorFocus) actor(active int) int {
	if v.name != "" {
		return -1
	}
	return active
}

// Margins affect retention only. Neither a new target nor an attack gets
// extra range. The actor's own leash is always a hard movement boundary.
func (b *behaviorState) sees(e *Enemy, v behaviorFocus) bool {
	p := b.profile
	if p.Speed > 0 && p.Leash > 0 && e.Pos().Distance(b.home) > p.Leash+walkTolerance {
		return false
	}
	target := v.point(e.Core.Combat.Player().Pos())
	dist, homeDist := e.Pos().Distance(target), b.home.Distance(target)
	margin := 0.
	t := b.tracking
	if t != nil && t.seen && t.focus.same(v) && t.actor == v.actor(e.Core.Player.Active()) {
		margin = p.SightMargin
	}
	return p.inTrackingRange(dist, homeDist, margin)
}

func (t *targetTrack) confirmed(f int) bool {
	return t != nil && t.seen && f >= t.ready
}

func (t *targetTrack) status(f int) string {
	switch {
	case !t.ever:
		return "未发现"
	case !t.seen:
		return "已丢失"
	case f < t.ready:
		return "确认中"
	default:
		return "跟踪中"
	}
}

// A new player slot is a new target even at the exact same position. An
// active lure, in contrast, survives party swaps until its own expiry.
func (b *behaviorState) observeTarget(e *Enemy, commanded bool) {
	t := b.tracking
	if t == nil && b.orders == nil {
		return
	}
	f, v := e.Core.F, b.focus
	seen := b.sees(e, v)
	actor := v.actor(e.Core.Player.Active())
	if t != nil {
		leader := 0
		if commanded && seen {
			leader = b.profile.TargetLeader
		}
		t.changed = false
		switch {
		case !seen:
			if t.seen || t.reason == "" {
				t.since, t.ready, t.changed = f, 0, true
				t.reason = "尚未发现目标"
				if t.ever {
					t.reason = "失去目标"
				}
			}
		case !t.seen || !t.focus.same(v) || actor != t.actor:
			t.since, t.ready, t.changed = f, f, true
			switch {
			case !t.ever:
				t.reason = "首次发现目标"
			case !t.seen:
				t.reason = "重新发现目标"
			case v.name != "":
				t.reason = "转向诱敌物"
			case t.focus.name != "":
				t.reason = "结束诱敌"
			default:
				t.reason = "前台角色更换"
			}
			if t.ever {
				t.ready += b.profile.ReacquireFrames
			}
			t.ever = true
		case f == t.ready && t.ready > t.since:
			t.changed, t.reason = true, "目标确认完成"
		case leader != t.leader:
			t.changed, t.reason = true, "改为独立索敌"
			if leader > 0 {
				t.reason = "收到成员指令"
			}
		}
		t.focus, t.actor, t.seen, t.leader = v, actor, seen, leader
	}
	if b.orders != nil && seen && (t == nil || t.confirmed(f)) {
		b.orders[f&1] = targetOrder{frame: f, actor: actor, name: v.name, key: v.key}
	}
}

func (b *behaviorState) canPursue(e *Enemy, dist, homeDist float64) bool {
	if b.tracking != nil {
		return b.tracking.seen
	}
	p := b.profile
	return p.inPursuitRange(dist, homeDist) && !(p.Speed > 0 && p.Leash > 0 && e.Pos().Distance(b.home) > p.Leash+walkTolerance)
}

// A lost target leaves the last *raw* aim point, not an offset leap landing
// point. This avoids applying offsets twice. Once locked, advance never calls
// this function until an explicitly re-aimed part.
func (b *behaviorState) sampleAim(e *Enemy, x *behaviorCast) info.Point {
	player := e.Core.Combat.Player().Pos()
	t := b.tracking
	if t == nil {
		if x.m.Retarget || b.focus.same(x.focus) {
			x.focus = b.focus
		}
		return x.focus.point(player)
	}
	if t.confirmed(e.Core.F) && (x.m.Retarget || x.newAim || x.focus.same(t.focus) && x.aimSlot == t.actor+1) {
		x.focus, x.aimSlot, x.newAim = t.focus, t.actor+1, false
		x.rawAim = t.focus.point(player)
	}
	return x.rawAim
}
