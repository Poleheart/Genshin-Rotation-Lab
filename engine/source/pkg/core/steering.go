// RotationLab extension. Local manual input, sampled before world contacts.
package core

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
)

type Steering struct {
	Counts            rotation.Counts
	profile           *rotation.Sweep
	windows           []*castWindow
	serial            int
	water             waterFlow
	angles            []float64
	c                 *Core
	schedule          map[int][]rotation.Gesture
	bound             map[string][]rotation.Gesture
	used              map[string]bool
	initial           int
	walk, aim         rotation.Gesture
	blocked           string
	lost, skip, dirty bool
	angle             float64
	prevPosition      info.Point
	prevAngle         float64
	turnedThisFrame   float64
	distance          float64
}

func (c *Core) EnableSteering(p *rotation.Program) error {
	s := &Steering{c: c, schedule: map[int][]rotation.Gesture{}, bound: map[string][]rotation.Gesture{}, used: map[string]bool{}}
	for i, t := range c.Combat.Enemies() {
		if t.Key() == c.Combat.DefaultTarget {
			s.initial = i + 1
		}
	}
	s.angle = heading(c.Combat.Player().Direction())
	s.prevAngle = s.angle
	s.profile = p.Sweep
	c.Sight = p.Sight
	if p.Sight != nil {
		c.WatchViews()
	}
	s.prevPosition = c.Combat.Player().Pos()
	if err := s.Append(p.Gestures); err != nil {
		return err
	}
	c.Steering = s
	c.Events.Subscribe(event.OnPlayerHPDrain, func(args ...any) {
		if len(args) == 0 || c.Steering != s {
			return
		}
		d, ok := args[0].(*info.DrainInfo)
		if !ok || d == nil || !d.External || d.Amount <= 0 || d.PoiseDMG <= 0 || !d.PoiseBroken || d.ActorIndex != c.Player.Active() || c.Player.ResistsControl(d.ActorIndex) {
			return
		}
		if c.Player.BreakCharge(d.ActorIndex) {
			s.Counts.Interrupted++
			s.Mark(rotation.Marker{Kind: "interrupted", Text: "受到攻击，韧性耗尽 · 中断重击", Value: d.PoiseLoss})
		}
	}, "rotation-poise-break")
	c.Player.CastHeading = func() bool {
		if s.aim.Kind == "" {
			return false
		}
		s.applyDirection()
		return true
	}
	return nil
}

func (s *Steering) Sweeps() bool { return s != nil && s.profile != nil }

func (s *Steering) Append(gs []rotation.Gesture) error {
	if len(s.used)+len(gs) > rotation.MaxEvents {
		return fmt.Errorf("移动与朝向输入过多")
	}
	batch := map[string]bool{}
	for _, g := range gs {
		if err := g.Check(s.c.F); err != nil {
			return err
		}
		if s.used[g.ID] || batch[g.ID] {
			return fmt.Errorf("重复的轨道编号 %q", g.ID)
		}
		batch[g.ID] = true
	}
	for _, g := range gs {
		s.used[g.ID] = true
		if g.Bind != "" {
			s.bound[g.Bind] = append(s.bound[g.Bind], g)
			continue
		}
		s.schedule[g.At] = append(s.schedule[g.At], g)
	}
	return nil
}

// Relative movement begins after the cast. Zero-offset aim affects this cast.
func (s *Steering) Bind(id string) {
	for _, g := range s.bound[id] {
		g.At = s.c.F + g.Offset
		if g.At == s.c.F && (g.Kind == "move" || g.Kind == "stop") {
			g.At++
		}
		if g.At == s.c.F {
			s.apply(g)
			s.aimFrame()
		} else {
			s.schedule[g.At] = append(s.schedule[g.At], g)
		}
	}
	delete(s.bound, id)
}
func (s *Steering) Blocks(k action.Action) bool {
	if !s.skip {
		return false
	}
	switch k {
	case action.ActionSkill, action.ActionBurst, action.ActionCharge, action.ActionAttack, action.ActionAim, action.ActionHighPlunge, action.ActionLowPlunge:
		return true
	}
	return false
}
func heading(p info.Point) float64          { return math.Atan2(p.X, p.Y) * 180 / math.Pi }
func nearestAngle(from, to float64) float64 { return from + math.Remainder(to-from, 360) }
func (s *Steering) Mark(m rotation.Marker) {
	if !s.c.Flags.LogDebug {
		return
	}
	m.Frame = s.c.F
	s.c.Log.NewEvent("lab.marker", glog.LogDebugEvent, s.c.Player.Active()).Write("marker", m)
}

func (s *Steering) BeginFrame() {
	f := s.c.F
	s.prevPosition = s.c.Combat.Player().Pos()
	s.prevAngle = s.angle
	s.turnedThisFrame = 0
	s.angles = s.angles[:0]
	if s.walk.Kind != "" && f >= s.walk.At+s.walk.Duration {
		s.stopWalk("行走结束")
	}
	for _, g := range s.schedule[f] {
		if s.dirty && g.Kind != "move" && g.Kind != "stop" {
			s.aimFrame()
			s.angles = append(s.angles, s.angle)
		}
		s.apply(g)
	}
	delete(s.schedule, f)
	if s.walk.Kind != "" {
		s.moveFrame()
	}
	s.aimFrame()
}

func (s *Steering) apply(g rotation.Gesture) {
	switch g.Kind {
	case "stop":
		s.stopWalk("松开移动")
	case "move":
		if s.walk.Kind != "" {
			s.stopWalk("改变移动方向")
		}
		s.blocked = ""
		s.walk = g
		s.distance = 0
		s.Mark(rotation.Marker{Kind: "move", ID: g.ID, Text: "开始移动", X: g.X, Y: g.Y, Value: g.Speed})
	default:
		s.aim = g
		s.lost = false
		s.skip = false
		s.dirty = true
	}
}

func (s *Steering) stopWalk(why string) {
	if s.walk.Kind == "" {
		return
	}
	p := s.c.Combat.Player().Pos()
	s.Mark(rotation.Marker{ID: s.walk.ID, Kind: "stop", Text: why, X: p.X, Y: p.Y, Value: s.distance})
	s.walk = rotation.Gesture{}
}

func (s *Steering) walkReason() string {
	p := s.c.Player
	if p.Fallen(p.Active()) {
		return "角色已退场"
	}
	if p.Swapping() {
		return "切换角色中"
	}
	if p.ControlRemaining(p.Active()) > 0 {
		return "角色受控"
	}
	if p.ActiveChar().FramePausedOnHitlag() {
		return "命中停顿"
	}
	switch p.CurrentState() {
	case action.DashState:
		if s.walk.Mode == "dash" {
			return ""
		}
	case action.Idle:
		if s.walk.Mode == "dash" {
			return "冲刺未生效"
		}
		return ""
	case action.WalkState:
		return "正在执行步行或回位动作"
	case action.ChargeAttackState:
		// This does not add any automatic displacement to a charged attack.
		k := p.ActiveChar().EffectKey().String()
		mobile, ok := p.ActiveChar().Character.(interface{ MobileChannel() bool })
		if (k == "neuvillette" || k == "sandrone" || ok && mobile.MobileChannel()) && s.walk.Mode != "dash" {
			return ""
		}
	}
	if s.walk.Mode == "dash" {
		return "冲刺未生效"
	}
	if !p.IsAnimationLocked(action.ActionWalk) && !p.HasSkillTravel() {
		return ""
	}
	return "技能动作限制移动"
}
func (s *Steering) moveFrame() {
	why := s.walkReason()
	g := s.walk
	if why != s.blocked {
		kind, label := "blocked", why
		if why == "" {
			kind = "resume"
			label = "恢复移动"
		}
		s.Mark(rotation.Marker{Kind: kind, ID: g.ID, Text: label})
		s.blocked = why
	}
	if why != "" {
		return
	}
	c := s.c
	speed := g.Speed
	if speed == 0 {
		speed = 5
		if g.Mode == "dash" {
			speed = 10
		}
	}
	step := speed * c.Player.ActiveChar().MovementScale() / 60
	if step <= 0 {
		return
	}
	from := c.Combat.Player().Pos()
	delta := info.Point{X: g.X, Y: g.Y}
	to := from.Add(delta.Normalize().Scale(step))
	s.distance += from.Distance(to)
	c.Combat.SetPlayerPos(to)
	c.Events.Emit(event.OnMovement, from.Distance(to))
	if s.aim.Kind == "" {
		s.dirty = true
	}
}

func (s *Steering) target(slot, key int) info.Target {
	t := s.c.Combat.Enemy(slot - 1)
	if t == nil || !t.IsAlive() || key != 0 && int(t.Key()) != key {
		return nil
	}
	return t
}
func (s *Steering) nearest() info.Target {
	best := math.Inf(1)
	var result info.Target
	for _, t := range s.c.Combat.Enemies() {
		if t == nil || !t.IsAlive() {
			continue
		}
		d := t.Pos().Sub(s.c.Combat.Player().Pos()).MagnitudeSquared()
		if d < best || d == best && (result == nil || t.Key() < result.Key()) {
			best = d
			result = t
		}
	}
	return result
}

// NewAimWindow captures the actual facing after a cast-bound turn. The
// reference is fixed throughout this cast, including turns across north.
func (c *Core) NewAimWindow(a action.AimWindow) *action.AimWindow {
	a.Origin = heading(c.Combat.Player().Direction())
	if c.Steering != nil {
		a.Origin = nearestAngle(c.Steering.angle, a.Origin)
	}
	return &a
}

// Constrain the requested bearing first. A per-frame slew rate, when set,
// still limits how far the player can travel towards that bearing this tick.
func (s *Steering) aimGoal(want float64) float64 {
	w, age := s.c.Player.Aiming()
	if w == nil || w.Turn <= 0 || w.Turn >= 180 {
		return want
	}
	g := s.aim
	if g.Kind == "manual" && g.Duration > 0 {
		// Align a multi-turn ramp once, rather than wrapping its endpoint
		// to the opposite side of the sight every time it crosses 180°.
		start := g.Angle + g.Turn*float64(min(g.Duration, max(0, s.c.F-age-g.At)))/float64(g.Duration)
		want += nearestAngle(w.Origin, start) - start
	} else {
		// Absolute headings and locks use the cast centre. Choosing the
		// previous clamped bearing here can trap the sight on the wrong
		// side when the next gesture jumps from +60 to -120 degrees.
		want = nearestAngle(w.Origin, want)
	}
	goal := w.Origin + max(-w.Turn, min(w.Turn, want-w.Origin))
	if g.Kind == "manual" && s.c.F >= g.At+g.Duration && w.Release == age {
		// A completed gesture cannot store excess deflection for the
		// first frame after release. Further commands may still take over.
		s.aim.Angle, s.aim.Turn, s.aim.Duration = goal, 0, 0
	}
	return goal
}

func (s *Steering) autoAim() {
	c := s.c
	t := s.target(s.initial, 0)
	if t == nil {
		t = s.nearest()
	}
	if t != nil {
		c.Combat.DefaultTarget = t.Key()
		delta := t.Pos().Sub(c.Combat.Player().Pos())
		if delta.MagnitudeSquared() > 1e-12 {
			s.angle = s.aimGoal(nearestAngle(s.angle, heading(delta)))
		}
		s.applyDirection()
	}
}
func (s *Steering) applyDirection() {
	p := s.c.Combat.Player()
	d := info.DegreesToDirection(s.angle)
	if d.Sub(p.Direction()).MagnitudeSquared() > 1e-20 {
		p.SetDirection(p.Pos().Add(d))
	}
}
func (s *Steering) aimFrame() {
	// Scheduled and cast-bound aims can run more than once in a frame.
	// Charge the travelled arc, even when successive inputs reverse direction.
	before := s.angle
	defer func() { s.turnedThisFrame += math.Abs(s.angle - before) }()
	g, c := s.aim, s.c
	if g.Kind == "" || g.Kind == "auto" {
		if s.dirty || g.Kind == "auto" {
			s.autoAim()
			if g.Kind == "auto" {
				s.Mark(rotation.Marker{Kind: "aim", ID: g.ID, Text: "自动索敌", Angle: s.angle})
			}
		} else {
			s.angle = nearestAngle(s.angle, heading(c.Combat.Player().Direction()))
		}
		s.dirty = false
		s.aim = rotation.Gesture{}
		return
	}
	want := g.Angle
	if g.Duration > 0 {
		want += g.Turn * float64(min(g.Duration, c.F-g.At)) / float64(g.Duration)
	}
	label := "手动方向"
	instance, slot := 0, g.Target
	if g.Kind == "target" || g.Kind == "relative" {
		t := s.target(g.Target, g.Instance)
		if t == nil {
			if !s.lost {
				s.Counts.Lose(g.Loss)
				why := "目标已退场或尚未登场"
				if g.Instance != 0 && s.target(g.Target, 0) != nil {
					why = "目标已换代"
				}
				kind := "lost"
				switch g.Loss {
				case "nearest":
					why += "，改选最近目标"
				case "hold":
					why += "，保持方向"
				case "skip":
					why += "，放弃施放"
				default:
					kind = "pause"
					why += "，请重新选中"
				}
				s.Mark(rotation.Marker{Kind: kind, ID: g.ID, Slot: g.Target, Instance: g.Instance, Text: why})
				s.lost = true
			}
			s.skip = g.Loss != "hold"
			if g.Loss == "nearest" {
				t = s.nearest()
			}
			if t == nil {
				s.applyDirection()
				return
			}
		}
		if int(t.Key()) != int(c.Combat.DefaultTarget) || s.lost && t == s.target(g.Target, g.Instance) {
			s.dirty = true
		}
		s.skip = false
		s.lost = t != s.target(g.Target, g.Instance)
		instance = int(t.Key())
		c.Combat.DefaultTarget = t.Key()
		if s.lost {
			for i, n := range c.Combat.Enemies() {
				if n == t {
					slot = i + 1
					break
				}
			}
		}
		label = fmt.Sprintf("锁定目标 %d", slot)
		delta := t.Pos().Sub(c.Combat.Player().Pos())
		if delta.MagnitudeSquared() > 1e-12 {
			base := heading(delta)
			if g.Kind == "relative" {
				want += nearestAngle(s.angle-want, base)
				label = "相对目标转向"
			} else {
				want = nearestAngle(s.angle, base)
			}
		} else {
			want = s.angle
		}
	} else if s.aim.Kind == "manual" && s.c.Combat.Enemy(s.initial-1) != nil {
		// An unselected, free direction must not redirect independent seekers.
		if t := s.target(s.initial, 0); t != nil {
			c.Combat.DefaultTarget = t.Key()
		}
	}
	want = s.aimGoal(want)
	if g.Limit > 0 {
		remaining := max(0, g.Limit-s.turnedThisFrame)
		want = s.angle + max(-remaining, min(remaining, want-s.angle))
	}
	s.angle = want
	s.applyDirection()
	if s.dirty {
		s.Mark(rotation.Marker{Kind: "aim", ID: g.ID, Text: label, Slot: slot, Instance: instance, Angle: want})
		s.dirty = false
	}
}
