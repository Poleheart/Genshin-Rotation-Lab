// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// No per-zone listeners or dependence on the owner's Tick: the first member
// of a pair can be revived in its old slot while this field still exists.
type behaviorFieldState struct {
	source               *Enemy
	owner                *behaviorState
	id                   string
	cast                 behaviorCast
	area                 info.AttackPattern
	next, interval, left int
}

func (p *behaviorParty) bindFields(c *core.Core) {
	c.Events.Subscribe(event.OnTargetDied, func(args ...any) {
		if len(args) == 0 {
			return
		}
		e, ok := args[0].(*Enemy)
		if !ok || e.behavior == nil {
			return
		}
		b := e.behavior
		if b.party != p || b.fallen || b.profile.Defeat == nil {
			return
		}
		b.fallen = true
		b.plant(e, b.profile.Node, b.profile.Defeat, e.Pos(), true)
	}, "enemy-behavior-defeat")
	c.Events.Subscribe(event.OnTick, func(...any) {
		// Fix the iteration limit before dispatch: a hit listener can create
		// another zone. Appended entries must survive, not run recursively.
		n := len(p.fields)
		if n == 0 {
			return
		}
		kept := 0
		for i := 0; i < n; i++ {
			z := p.fields[i]
			z.tick(c)
			if z.left > 0 {
				p.fields[kept] = z
				kept++
			}
		}
		kept += copy(p.fields[kept:], p.fields[n:])
		clear(p.fields[kept:])
		p.fields = p.fields[:kept]
	}, "enemy-behavior-fields")
}

func (b *behaviorState) plant(e *Enemy, node string, d *BehaviorField, pos info.Point, immediate bool) {
	p, c := b.party, e.Core
	if len(p.fields) >= 256 {
		c.GraphErr = fmt.Errorf("敌人节点 %s 同时存在的危险区域超过 256 个，请减少出招频率或缩短持续时间", node)
		return
	}
	p.serial++
	m := &BehaviorMove{Node: node, Name: d.Name, Element: d.Element, Shape: "circle", Reach: d.Radius, Active: 1, Hits: 1, Power: d.Power, Aura: d.Aura, Reactive: d.Reactive, AuraICD: d.AuraICD, ReactionBase: d.ReactionBase, FreezeFrames: d.FreezeFrames, Undodgeable: d.Undodgeable}
	x := behaviorCast{m: m, detached: true, scale: e.EnemyATKMultiplier() * b.strength(e), start: c.F, origin: pos, aim: pos, part: 1}
	if !immediate && b.current != nil {
		x.focus = b.current.focus
	}
	z := &behaviorFieldState{source: e, owner: b, id: fmt.Sprintf("enemy-field:%d:%d", e.Key(), p.serial), cast: x, next: c.F + d.Interval, interval: d.Interval, left: d.Count,
		area: info.AttackPattern{Shape: info.NewCircle(pos, d.Radius, info.Point{Y: 1}, 360)}}
	if immediate {
		z.next = c.F
	}
	p.fields = append(p.fields, z)
	b.note(e, &x, "区域生成", "", nil)
}

func (z *behaviorFieldState) tick(c *core.Core) {
	f, b, e, x := c.F, z.owner, z.source, &z.cast
	if c.Combat.Scene != nil {
		shape := spatial.Geometry(z.area.Shape)
		c.Combat.Scene.Add(z.id, "danger", x.m.Name, -1, spatial.Pose{X: x.origin.X, Y: x.origin.Y, Area: &shape, Radius: x.m.Reach,
			Intent: &spatial.Intent{Focus: x.focus.name, Node: x.m.Node, Move: x.m.Name, State: "持续区域", Start: x.start, Strike: z.next, End: z.next + (z.left-1)*z.interval + 1, Part: x.part, X: x.origin.X, Y: x.origin.Y}})
	}
	if f < z.next {
		return
	}
	who := c.Player.Active()
	if who < 0 || c.Player.Fallen(who) {
		b.note(e, x, "落空", "无目标", nil)
	} else if ok, _ := c.Combat.Player().AttackWillLand(z.area); !ok {
		b.note(e, x, "落空", "已离开区域", nil)
	} else if reason := b.party.avoid(who, f); reason != "" && !x.m.Undodgeable {
		b.note(e, x, "规避", reason, nil)
	} else {
		b.impact(e, x, z.area)
	}
	z.left--
	if z.left == 0 {
		b.note(e, x, "区域结束", "", nil)
	} else {
		x.part++
		z.next = f + z.interval
	}
}
