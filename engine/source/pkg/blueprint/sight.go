// RotationLab extension. Pure queries do not mutate cooldowns. Only a
// recordHit operation in the execution flow commits the eligible frame.
package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"math"
)

type viewRequest struct {
	Profile          string
	Frames, Ago, Cap int
	Angle, Radius    float64
	Swept            bool
}

func (s *Objects) checkView(depth int) error {
	v := s.View
	if v == nil || !contains([]string{"", "volley", "mark", "load"}, v.Profile) || v.Frames < 0 || v.Frames > 600 || v.Ago < 0 || v.Ago > 600 ||
		v.Cap < 0 || v.Cap > 64 || v.Angle <= 0 || v.Angle > 360 || v.Radius <= 0 || v.Radius > 120 {
		return fmt.Errorf("取景时段、半径、角度或上限无效")
	}
	if !s.Inputs.has("frames") && !s.Inputs.has("ago") && (v.Frames+v.Ago > 601 || v.Frames == 0 && v.Profile != "mark") {
		return fmt.Errorf("取景需覆盖至少一帧，最多向前读取 600 帧")
	}
	if s.Left != nil {
		return s.Left.check(depth + 1)
	}
	return nil
}

// Freeze only option values and an explicitly connected candidate list.
// Positions and the identities present at each frame come from the view tape.
func (p *endpoint) scan(s *Objects) (core.Scan, bool) {
	v, c := s.View, p.bus.c
	a := sampledInputs{p: p, node: s.Node, inputs: s.Inputs}
	minFrames := 1
	if v.Profile == "mark" {
		minFrames = 0
	}
	scan := core.Scan{
		Frames: a.integer("frames", v.Frames, minFrames, 600), Ago: a.integer("ago", v.Ago, 0, 600),
		Limit: a.integer("cap", v.Cap, 0, 64), Radius: a.get("radius", v.Radius, .1, 120, false), Angle: a.get("angle", v.Angle, .1, 360, false),
		Sweep: a.flag("swept", v.Swept),
	}
	if a.bad {
		return scan, false
	}
	switch v.Profile {
	case "mark":
		if c.Sight == nil || c.Sight.Mark == "" || scan.Frames == 0 {
			return scan, false
		}
		scan.Sweep, scan.Angle, scan.Radius = c.Sight.Mark == "swept", c.Sight.MarkAngle, c.Sight.MarkRadius
	case "volley", "load":
		x, enabled := c.VolleyScan()
		if !enabled {
			return scan, false
		}
		scan.Angle, scan.Radius = x.Angle, x.Radius
	}
	if !scan.Valid() {
		p.bus.fail("节点 %s 取景区间超出 600 帧历史", s.Node)
		return scan, false
	}
	if s.Left != nil && v.Profile != "volley" {
		scan.Candidates = map[info.TargetKey]info.Target{}
		for _, q := range p.selectObjects(s.Left) {
			if q.t != nil && q.t.IsAlive() {
				scan.Candidates[q.t.Key()] = q.t
			}
		}
	}
	return scan, true
}

func (p *endpoint) scanObjects(s *Objects) []object {
	scan, enabled := p.scan(s)
	if !enabled {
		if p.bus.c.GraphErr != nil {
			return nil
		}
		return p.selectObjects(s.Left)
	}
	values := p.bus.c.InView(scan)
	out := make([]object, 0, len(values))
	for _, t := range values {
		out = append(out, object{t: t})
	}
	return out
}
func (p *endpoint) readView(at float64, field string) float64 {
	if at < 0 || at > core.MaxLookback || math.Trunc(at) != at {
		p.bus.fail("朝向采样的回看帧数应为 0 至 600 的整数，收到 %v", at)
		return 0
	}
	v, valid := p.bus.c.ViewAt(int(at))
	if !valid {
		return 0
	}
	switch field {
	case "angle":
		return v.Angle
	case "x":
		return v.Origin.X
	case "y":
		return v.Origin.Y
	case "dx":
		return info.DegreesToDirection(v.Angle).X
	case "dy":
		return info.DegreesToDirection(v.Angle).Y
	case "valid":
		return 1
	}
	return 0
}

func (p *LaunchSpec) checkView(sampled bool) error {
	if p.ViewTargets == nil {
		return nil
	}
	v := p.ViewTargets
	if v.Group != "scan" || v.View == nil || v.View.Profile == "load" {
		return fmt.Errorf("取景名单应由读取扫过对象提供")
	}
	if !sampled {
		if err := v.check(0); err != nil {
			return err
		}
	}
	if p.Orbit != nil || p.NativeBeam || p.Targets != nil || p.SetOnly || p.Index != nil || p.Travel != "" ||
		!p.damaging() || p.Center != "owner" && (sampled || !p.Inputs.has("center")) ||
		p.Timing != "impact" && (sampled || !p.Inputs.has("timing")) ||
		p.Order != "native" && (sampled || !p.Inputs.has("order")) ||
		p.Area.Pick != "all" && (sampled || !p.Area.Inputs.has("rotate")) ||
		p.Limit != 0 && (sampled || !p.Inputs.has("limit")) || p.Area.Limit != 0 && (sampled || !p.Area.Inputs.has("limit")) {
		return fmt.Errorf("取景名单需选前台中心、命中时判定、默认全部、无其他集合，数量上限请在取景节点设置")
	}
	return nil
}

type hitStamp struct {
	q     object
	until int
}

func (p *endpoint) recordHit(o *Operation) bool {
	now := p.bus.c.F
	start := now
	if graph := p.program(); o.Mode == "contact" && graph != nil {
		if context := graph.strikeContext; context != nil && context.hit != nil {
			start = context.hit.contactFrame
		}
	}
	if p.stamps == nil {
		p.stamps = map[string]map[float64]hitStamp{}
	}
	g := p.stamps[o.Node]
	if g == nil {
		g = map[float64]hitStamp{}
		p.stamps[o.Node] = g
	}
	for k, v := range g {
		if now >= v.until || v.q.id() != k || !p.bus.currentTarget(v.q) {
			delete(g, k)
		}
	}
	targets := p.selectObjects(o.Targets)
	if p.bus.c.GraphErr != nil {
		return false
	}
	changed := false
	for _, q := range targets {
		if !q.alive() || !p.bus.currentTarget(q) {
			continue
		}
		g[q.id()] = hitStamp{q: q, until: start + o.Frames}
		changed = true
	}
	return changed
}

func (p *endpoint) selectGate(s *Objects) []object {
	var out []object
	for _, q := range p.selectObjects(s.Left) {
		v, exists := p.stamps[s.Ref][q.id()]
		blocked := exists && v.q == q && p.bus.c.F < v.until
		if q.alive() && blocked == (s.Tag == "blocked") {
			out = append(out, q)
		}
	}
	return out
}
