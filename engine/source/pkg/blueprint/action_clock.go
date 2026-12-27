package blueprint

// Optional action-state tracks. The old timeline keeps its original scheduler
// when no state clips exist. Each cast owns its playback head and subscriptions.
import (
	"fmt"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/glog"
)

type StateClip struct {
	Lane, Policy, Next, Fallback, Input, Protection string
	Priority, Rate, Queue                           int
	Allow                                           []string
	Test                                            []VarCond
	Hooks                                           []StateHook
}

type StateHook struct {
	Phase, Group string
	Do           []CharAction
}

const maxActionFrames = 36000

func validateClip(e TimelineEventSpec, vars map[string]bool) error {
	p := e.Clip
	if e.ID == "" || e.Track == "" || e.Frame < 0 || e.Duration < 1 || e.Frame+e.Duration > maxActionFrames || e.Count > 3600 || e.Phase != "" || e.Window != "" || len(e.Actions) != 0 || len(p.Hooks) > 128 {
		return fmt.Errorf("区间或回调数量无效")
	}
	if !contains([]string{"action", "motion", "stance", "input", "guard", "status"}, p.Lane) ||
		!contains([]string{"fixed", "until", "either", "input"}, p.Policy) || p.Rate < 1 || p.Rate > 400 || p.Queue < 0 || p.Queue > e.Duration {
		return fmt.Errorf("轨道、结束方式、速率或排队帧无效")
	}
	if p.Lane != "action" && (p.Next != "" || p.Fallback != "" || p.Policy != "fixed" || p.Rate != 100 || e.Count > 0) {
		return fmt.Errorf("仅主动作可以控制播放")
	}
	if p.Policy == "input" && !contains([]string{"release", "repress", "either"}, p.Input) {
		return fmt.Errorf("缺少输入类型")
	}
	if p.Protection != "" && !contains([]string{"resist", "vulnerable"}, p.Protection) {
		return fmt.Errorf("防护无效")
	}
	if (p.Policy == "until" || p.Policy == "either") && len(p.Test) == 0 {
		return fmt.Errorf("缺少结束条件")
	}
	for _, c := range p.Test {
		if c.Predicate == nil && !vars[c.Var] {
			return fmt.Errorf("无效的条件变量 %q", c.Var)
		}
	}
	for _, a := range p.Allow {
		if action.StringToAction(a) == action.InvalidAction {
			return fmt.Errorf("动作权限无效 %s", a)
		}
	}
	for _, h := range p.Hooks {
		if h.Group == "" || !contains([]string{"enter", "update", "period", "input", "exit", "cancel"}, h.Phase) || h.Phase == "period" && e.Interval < 1 {
			return fmt.Errorf("回调阶段、节点组或周期间隔无效")
		}
		for _, a := range h.Do {
			if err := validateCharAction(a, vars, h.Group); err != nil {
				return err
			}
		}
	}
	return nil
}

func validateStateLinks(c *CharacterSpec) error {
	if c.StateVersion < 0 || c.StateVersion > 1 {
		return fmt.Errorf("动作状态版本无效 %d", c.StateVersion)
	}
	mains := map[string]bool{}
	ids := map[string]bool{}
	var states []*TimelineEventSpec
	for i := range c.Timeline {
		e := &c.Timeline[i]
		if e.Clip == nil {
			continue
		}
		if c.StateVersion != 1 {
			return fmt.Errorf("缺少动作状态版本")
		}
		if ids[e.ID] {
			return fmt.Errorf("动作区块编号重复 %s", e.ID)
		}
		ids[e.ID] = true
		if e.Clip.Lane == "action" {
			mains[e.ID] = true
			states = append(states, e)
		}
	}
	sort.SliceStable(states, func(i, j int) bool { return states[i].Frame < states[j].Frame })
	for i, e := range states {
		if i == 0 && e.Frame != 0 || i > 0 && states[i-1].Frame+states[i-1].Duration > e.Frame {
			return fmt.Errorf("主动作必须从第 0 帧开始且不能重叠 %s", e.ID)
		}
	}
	var check func([]CharAction, string, bool) error
	check = func(list []CharAction, parent string, member bool) error {
		for _, a := range list {
			if a.Type == "transition" && (len(states) == 0 || a.Op == "jump" && !mains[a.Key]) {
				return fmt.Errorf("节点 %s 未找到主动作 %s", a.Node, a.Key)
			}
			if (a.Type == "grant" || a.Effect != nil && a.Effect.Bind != nil && a.Effect.Bind.Owner == "member") && !member {
				return fmt.Errorf("节点 %s 的领域授予需要从成员进入、持续或周期执行", a.Node)
			}
			if a.Type == "spawn" && a.Spawn != nil {
				if err := check(a.Spawn.Created, a.Key, false); err != nil {
					return err
				}
				if p := a.Spawn.Companion; p != nil {
					if err := check(p.Order, a.Key, false); err != nil {
						return err
					}
					if err := check(p.Contact, a.Key, false); err != nil {
						return err
					}
					if err := check(p.Finish, a.Key, false); err != nil {
						return err
					}
				}
				f := a.Spawn.Field
				if f != nil {
					if (f.Bind || f.Anchor == "host") && (parent == "" || parent == a.Key) {
						return fmt.Errorf("节点 %s 的绑定领域需要另一个存续的父对象", a.Node)
					}
					if err := check(f.Enter, a.Key, true); err != nil {
						return err
					}
					if err := check(f.Stay, a.Key, true); err != nil {
						return err
					}
					if err := check(f.Leave, "", false); err != nil {
						return err
					}
				}
				if err := check(a.Then, a.Key, f != nil); err != nil {
					return err
				}
				if err := check(a.Else, "", false); err != nil {
					return err
				}
				continue
			}
			if a.Type == "eachMember" {
				if err := check(a.Then, a.Key, true); err != nil {
					return err
				}
				continue
			}
			host, inside := parent, member
			if a.Type == "requestSwap" || a.Type == "survive" || a.Type == "wait" && a.Op != "cast" {
				host, inside = "", false
			}
			for _, program := range a.programs() {
				if err := check(program, host, inside); err != nil {
					return err
				}
			}
		}
		return nil
	}
	if d := c.Realm; d != nil {
		if err := check(d.Start, d.Key, false); err != nil {
			return err
		}
		if err := check(d.End, "", false); err != nil {
			return err
		}
	}
	for _, r := range c.Rules {
		if err := check(r.Do, "", false); err != nil {
			return err
		}
	}
	for _, e := range c.Timeline {
		if err := check(e.Actions, "", false); err != nil {
			return err
		}
		if p := e.Clip; p != nil {
			for _, id := range []string{p.Next, p.Fallback} {
				if id != "" && !mains[id] {
					return fmt.Errorf("区块 %s 未找到目标 %s", e.ID, id)
				}
			}
			for _, h := range p.Hooks {
				if err := check(h.Do, "", false); err != nil {
					return err
				}
			}
		}
	}
	return nil
}

type actionClock struct {
	o                                   *abilityOverride
	src, created, limit                 int
	clips, active                       []*TimelineEventSpec
	main, context                       *TimelineEventSpec
	byID                                map[string]*TimelineEventSpec
	loops                               map[string]int
	pending                             *CharAction
	started, finished, inside, timeout  bool
	cursor, local, input, speed, credit int
	total, queue                        int
	open                                map[action.Action]bool
}

func (o *abilityOverride) prepareClock(m Move, params map[string]int) *actionClock {
	o.inputs = params
	o.consumed = nil
	o.waiting = nil
	o.clock = nil
	var s *actionClock
	for i := range o.spec.Timeline {
		e := &o.spec.Timeline[i]
		if e.Clip == nil {
			continue
		}
		if s == nil {
			s = &actionClock{o: o, src: o.src, created: o.c.F, limit: m.Frames, total: m.Frames, queue: m.Hit, byID: map[string]*TimelineEventSpec{}, loops: map[string]int{}, speed: 100}
		}
		s.clips = append(s.clips, e)
		if e.Clip.Lane == "action" {
			s.byID[e.ID] = e
			s.total = maxActionFrames
			s.limit = maxActionFrames
		}
	}
	if s != nil {
		sort.SliceStable(s.clips, func(i, j int) bool { return s.clips[i].Clip.Priority > s.clips[j].Clip.Priority })
	}
	o.clock = s
	return s
}

func (s *actionClock) query(e Expr) float64 {
	switch e.Query {
	case "elapsed":
		return float64(s.o.c.F - s.created)
	case "cursor":
		return float64(s.cursor)
	case "input":
		return float64(s.input)
	case "timeout":
		if s.timeout {
			return 1
		}
	case "inState":
		for _, p := range s.active {
			if p.ID == e.Key {
				return 1
			}
		}
	case "local":
		if s.context != nil {
			return float64(s.local)
		}
		if s.main != nil {
			return float64(s.cursor - s.main.Frame)
		}
	case "loop":
		if s.main != nil {
			return float64(s.loops[s.main.ID])
		}
	}
	return 0
}
func (s *actionClock) frames(k action.Action) int {
	if !s.finished && s.open[k] {
		return s.queue
	}
	return s.total
}
func (s *actionClock) permissions() {
	if len(s.byID) == 0 {
		return
	}
	s.open = map[action.Action]bool{}
	s.queue = maxActionFrames
	for _, p := range s.active {
		if p.Clip.Lane != "action" && p.Clip.Lane != "input" {
			continue
		}
		if p.Clip.Queue > s.cursor-p.Frame {
			continue
		}
		s.queue = s.o.c.F - s.created
		for _, a := range p.Clip.Allow {
			s.open[action.StringToAction(a)] = true
		}
	}
	if s.started {
		s.o.c.Player.SetActionLength(s.total, s.queue)
	}
}
func (s *actionClock) stop(cancel bool) {
	if s.finished || s.o.src != s.src || s.o.finishing {
		return
	}
	s.total = max(1, s.o.c.F-s.created)
	s.queue = 0
	s.o.finish(cancel)
	if s.started {
		s.o.c.Player.SetActionLength(s.total, 0)
	}
}
func (s *actionClock) cleanup(cancel bool) {
	if s.finished {
		return
	}
	s.finished = true
	phase := "exit"
	if cancel {
		phase = "cancel"
	}
	for _, e := range s.active {
		s.call(e, phase)
	}
	s.active = nil
	s.open = nil
}
func (s *actionClock) trace(e *TimelineEventSpec, phase string) {
	if s.o.c.Log == nil {
		return
	}
	s.o.c.Log.NewEvent("动作状态 · "+e.Name+" · "+phase, glog.LogDebugEvent, s.o.owner.Index()).
		Write("event", e.ID).Write("track", e.Track).Write("cast", s.src).Write("cursor", s.cursor).Write("local", s.local).Write("input", s.input)
}
func (s *actionClock) call(e *TimelineEventSpec, phase string) {
	o := s.o
	if t := o.tape(); t != nil && (phase != "update" || len(e.Clip.Hooks) > 0) {
		line := o.at(e.Addr, "timeline", e.Name)
		line.State = phase
		line.Local = traceInt(s.cursor)
		line.Block = e.ID
		line.Track = e.Track
		line.Value = number(float64(s.cursor - e.Frame))
		line.Unit = "frame"
		line.Note = "区块内已持续帧数"
		for _, hook := range e.Clip.Hooks {
			if hook.Phase == phase {
				if line.Group != "" {
					line.Group = ""
					break
				}
				line.Group = hook.Group
			}
		}
		defer t.Push(line)()
	}
	prev, local := s.context, s.local
	s.context = e
	s.local = s.cursor - e.Frame
	defer func() { s.context = prev; s.local = local }()
	if phase != "update" && phase != "period" {
		s.trace(e, phase)
	}
	for _, h := range e.Clip.Hooks {
		if h.Phase != phase {
			continue
		}
		o.tl.trackID, o.tl.eventID, o.tl.groupID = e.Track, e.ID, h.Group
		o.actions(h.Do, s.src)
		if s.src != o.src {
			return
		}
	}
}

// First transition wins within a playback step. Cancellation requests from a
// new input are handled before running the frame's ordinary updates.
func (o *abilityOverride) transition(a CharAction) {
	s := o.clock
	if s == nil || s.finished || s.src != o.src || o.finishing || s.pending != nil {
		return
	}
	s.pending = &a
}
func (s *actionClock) readInput() int {
	now := s.o.c.F - s.created
	p := s.o.inputs
	at := func(k string) bool { v, ok := p[k]; return ok && v == now }
	if at("interrupt") {
		return 3
	}
	if at("repress") {
		return 2
	}
	if at("release") || at("frames") {
		return 1
	}
	if hold, ok := p["hold"]; ok && hold == 0 && now == 0 {
		return 1
	}
	return 0
}
func (s *actionClock) tick() {
	o := s.o
	if s.finished || s.src != o.src {
		return
	}
	tl := o.tl
	if o.c.F-s.created >= s.limit {
		if s.limit == maxActionFrames && s.main != nil {
			s.trace(s.main, "超出时间预算")
		}
		s.stop(s.limit == maxActionFrames)
		return
	}
	s.input = s.readInput()
	if s.input == 3 {
		s.stop(true)
		return
	}
	tl.inEvent = true
	tl.lastTick = o.c.F
	if !tl.paused {
		if s.started {
			s.credit += s.speed
		} else {
			s.credit = 100
		}
		for s.credit >= 100 && !tl.paused && !s.finished {
			s.credit -= 100
			s.advance()
			s.input = 0
		}
	}
	// Slowed or paused playback still receives input exactly once.
	if s.input != 0 && !s.finished {
		s.onInput()
		if s.pending != nil {
			s.advance()
		}
	}
	tl.inEvent = false
	s.started = true
	if s.finished || s.src != o.src {
		return
	}
	o.c.Tasks.Add(s.tick, 1)
}

func (s *actionClock) onInput() {
	if s.input == 0 {
		return
	}
	for _, e := range s.active {
		s.call(e, "input")
	}
	e := s.main
	if e != nil && e.Clip.Policy == "input" && (e.Clip.Input == "either" || e.Clip.Input == "release" && s.input == 1 || e.Clip.Input == "repress" && s.input == 2) {
		s.next(e.Clip.Next)
	}
	s.input = 0
}

func (s *actionClock) next(id string) {
	if id != "" {
		s.o.transition(CharAction{Type: "transition", Op: "jump", Key: id})
		return
	}
	if e := s.main; e != nil {
		for _, p := range s.clips {
			if p.Clip.Lane == "action" && p.Frame == e.Frame+e.Duration {
				s.o.transition(CharAction{Type: "transition", Op: "jump", Key: p.ID})
				return
			}
		}
	}
	s.o.transition(CharAction{Type: "transition", Op: "end"})
}
func (s *actionClock) leave(force bool) {
	keep := s.active[:0]
	for _, e := range s.active {
		if force || s.cursor < e.Frame || s.cursor >= e.Frame+e.Duration {
			s.call(e, "exit")
			if e == s.main {
				s.main = nil
			}
		} else {
			keep = append(keep, e)
		}
	}
	s.active = keep
}
func (s *actionClock) enter() {
	tl := s.o.tl
	next := make([]*TimelineEventSpec, 0, len(s.active)+1)
	for _, p := range s.clips {
		if s.cursor >= p.Frame && s.cursor < p.Frame+p.Duration {
			next = append(next, p)
			if p.Clip.Lane == "action" {
				s.main = p
				s.speed = p.Clip.Rate
			}
			if p.Clip.Protection != "" {
				tl.windows[p.Clip.Protection] = true
			}
		}
	}
	prev := s.active
	s.active = next
	for _, p := range next {
		found := false
		for _, x := range prev {
			if x == p {
				found = true
				break
			}
		}
		if !found {
			s.call(p, "enter")
		}
		if s.finished {
			return
		}
	}
	s.permissions()
}
func (s *actionClock) dispatchPoints() {
	o := s.o
	tl := o.tl
	for i, e := range o.spec.Timeline {
		if e.Owner || e.World || e.Clip != nil || e.Phase == "cancel" {
			continue
		}
		if e.Phase == "period" {
			if tl.ended[i] || !periodDue(s.cursor, e) {
				continue
			}
			if e.Count > 0 && tl.counts[i] >= e.Count || len(e.Until) > 0 && o.conds(e.Until) {
				tl.ended[i] = true
				continue
			}
			tl.counts[i]++
		} else if e.Frame != s.cursor {
			continue
		}
		tl.trackID, tl.eventID, tl.groupID = e.Track, e.ID, e.Group
		o.timelineEvent(e, s.src, s.cursor)
		if s.finished || tl.redirected || s.pending != nil {
			return
		}
	}
}
func (s *actionClock) advance() {
	o := s.o
	tl := o.tl
	for steps := 0; steps <= 16; steps++ {
		if s.finished || s.src != o.src {
			return
		}
		if s.pending != nil {
			a := s.pending
			s.pending = nil
			if a.Op != "jump" {
				s.stop(a.Op == "cancel")
				return
			}
			target := s.byID[a.Key]
			if target == nil {
				s.stop(true)
				return
			}
			tl.cursor = target.Frame
			tl.redirected = true
		}
		if tl.redirected {
			tl.redirected = false
			s.leave(true)
			clear(tl.counts)
			clear(tl.ended)
			s.timeout = false
		} else if m := s.main; m != nil && tl.cursor >= m.Frame+m.Duration {
			if m.Clip.Policy == "until" && !o.conds(m.Clip.Test) {
				// Hold the final sample without firing its one-shot events again.
				s.onInput()
				if s.pending != nil {
					continue
				}
				return
			}
			if s.loops[m.ID] < m.Count {
				s.loops[m.ID]++
				s.next(m.ID)
				continue
			}
			s.timeout = (m.Clip.Policy == "input" || m.Clip.Policy == "either") && !(len(m.Clip.Test) > 0 && o.conds(m.Clip.Test))
			if s.timeout {
				s.trace(m, "等待超时")
				s.next(m.Clip.Fallback)
			} else {
				s.next(m.Clip.Next)
			}
			continue
		}
		s.cursor = tl.cursor
		s.leave(false)
		tl.resolveMode(o.spec.Timeline)
		if tl.windows == nil {
			tl.windows = map[string]bool{}
		}
		s.enter()
		if s.finished {
			return
		}
		if s.pending != nil || tl.redirected {
			continue
		}
		s.onInput()
		if s.pending != nil || tl.redirected {
			continue
		}
		if e := s.main; e != nil && (e.Clip.Policy == "until" || e.Clip.Policy == "either") && o.conds(e.Clip.Test) {
			s.next(e.Clip.Next)
			continue
		}
		for _, e := range s.active {
			s.call(e, "update")
			if e.Interval > 0 && (s.cursor-e.Frame)%e.Interval == 0 {
				s.call(e, "period")
			}
			if s.pending != nil || tl.redirected || s.finished {
				break
			}
		}
		if s.finished {
			return
		}
		if s.pending == nil && !tl.redirected {
			s.dispatchPoints()
		}
		if s.pending != nil || tl.redirected {
			continue
		}
		tl.cursor = s.cursor + 1
		return
	}
	if o.c.Log != nil {
		o.c.Log.NewEvent(fmt.Sprintf("动作状态同帧跳转超过 16 次，已中断（区块 %s，节点组 %s）", tl.eventID, tl.groupID), glog.LogDebugEvent, o.owner.Index())
	}
	s.stop(true)
}
