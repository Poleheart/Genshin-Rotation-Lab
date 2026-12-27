package blueprint

import (
	"bytes"
	"encoding/json"
	"fmt"
	"math"
	"sort"

	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Wired values override the saved defaults only for the current operation.
// Never modify the compiled graph: other instances and samples reuse it.
type nodeInputs map[string]Expr

// Never let an unvalidated expression enter the shared input evaluator.
func (m *nodeInputs) UnmarshalJSON(data []byte) error {
	var input map[string]Expr
	dec := json.NewDecoder(bytes.NewReader(data))
	dec.DisallowUnknownFields()
	if err := dec.Decode(&input); err != nil {
		return err
	}
	if len(input) > 128 {
		return fmt.Errorf("单节点输入超过 128 项")
	}
	for id, expr := range input {
		if id == "" || len(id) > 128 {
			return fmt.Errorf("无效的参数端口")
		}
		if err := validateExpr(expr, 0); err != nil {
			return fmt.Errorf("参数 %s 无效: %w", id, err)
		}
	}
	*m = input
	return nil
}

type sampledInputs struct {
	p      *endpoint
	inputs nodeInputs
	node   string
	bad    bool
	reject func(node, port string, value float64)
}

func (s *sampledInputs) get(key string, fallback, lo, hi float64, whole bool) float64 {
	v, ok := s.inputs[key]
	if !ok || s.bad {
		return fallback
	}
	x := s.p.eval(v)
	if math.IsNaN(x) || math.IsInf(x, 0) || x < lo || x > hi || whole && math.Trunc(x) != x {
		if s.reject != nil {
			s.reject(s.node, key, x)
		} else {
			s.p.bus.fail("节点 %s 的输入 %s 超出范围或类型无效，收到 %v，范围 %g 至 %g", s.node, key, x, lo, hi)
		}
		s.bad = true
		return fallback
	}
	return x
}
func (s *sampledInputs) integer(key string, fallback, lo, hi int) int {
	return int(s.get(key, float64(fallback), float64(lo), float64(hi), true))
}
func (s *sampledInputs) flag(key string, fallback bool) bool {
	return s.get(key, num(fallback), 0, 1, true) != 0
}
func (s *sampledInputs) choice(key string, fallback string, options ...string) string {
	if _, ok := s.inputs[key]; !ok {
		return fallback
	}
	return options[s.integer(key, 0, 0, len(options)-1)]
}

func (p *endpoint) sampleArea(a HitArea) (HitArea, bool) { return p.resolveArea(a, nil) }
func (p *endpoint) resolveArea(a HitArea, reject func(string, string, float64)) (HitArea, bool) {
	if len(a.Inputs) == 0 {
		return a, true
	}
	v := sampledInputs{p: p, node: a.Node, inputs: a.Inputs, reject: reject}
	a.Shape = v.choice("shape", a.Shape, "circle", "box", "fan")
	a.Pick = v.choice("rotate", a.Pick, "all", "rotate")
	minimum := .01
	if a.Shape == "box" {
		minimum = 0
	}
	a.Width = v.get("width", a.Width, minimum, 120, false)
	if !v.bad && !a.validWidth() {
		if reject != nil {
			reject(a.Node, "width", a.Width)
		} else {
			p.bus.fail("节点 %s 只有矩形可以使用零宽度", a.Node)
		}
		return a, false
	}
	if a.Shape == "box" {
		a.Length = v.get("length", a.Length, .01, 120, false)
	}
	if a.Shape == "fan" {
		a.Angle = v.get("angle", a.Angle, 1, 360, false)
	}
	a.Rotation = v.get("rotation", a.Rotation, -360, 360, false)
	a.OffsetX = v.get("offsetX", a.OffsetX, -120, 120, false)
	a.OffsetY = v.get("offsetY", a.OffsetY, -120, 120, false)
	a.Limit = v.integer("limit", a.Limit, 0, 64)
	a.Inputs = nil
	return a, !v.bad
}
func (p *endpoint) limitByRange(q []object, origin info.Point, n int) []object {
	if n <= 0 || len(q) == 0 {
		return q
	}
	distance := func(v object) float64 {
		if pos, ok := p.position(v); ok {
			return pos.Distance(origin)
		}
		return math.Inf(1)
	}
	sort.SliceStable(q, func(i, j int) bool {
		di, dj := distance(q[i]), distance(q[j])
		if di == dj {
			return math.Abs(q[i].id()) < math.Abs(q[j].id())
		}
		return di < dj
	})
	return q[:min(len(q), n)]
}

func (o *abilityOverride) fieldParameters(f *FieldSpec, node string) *FieldSpec {
	if f == nil || len(f.Inputs) == 0 {
		return f
	}
	x := *f
	v := sampledInputs{p: o.port, inputs: f.Inputs, node: node}
	x.Anchor = v.choice("anchor", x.Anchor, "origin", "fixed", "player", "owner", "primary", "current", "host")
	x.Scan = v.integer("scan", x.Scan, 1, maxActionFrames)
	x.Grace = v.integer("grace", x.Grace, 0, maxActionFrames)
	x.Restore = v.flag("restore", x.Restore)
	x.Bind = v.flag("bind", x.Bind)
	if v.bad {
		return nil
	}
	return &x
}

var particleElements = []string{"cryo", "pyro", "hydro", "electro", "anemo", "geo", "dendro", "none"}
var attackElements = []string{"cryo", "pyro", "hydro", "electro", "anemo", "geo", "dendro", "physical"}
var shieldElements = []string{"none", "cryo", "pyro", "hydro", "electro", "anemo", "geo", "dendro"}
var attackKinds = []string{"charge", "normal", "skill", "burst", "plunge"}

func (o *abilityOverride) sampleHit(p *HitSpec) *HitSpec {
	if p == nil || len(p.Inputs) == 0 {
		return p
	}
	h := *p
	v := sampledInputs{p: o.port, node: p.Node, inputs: p.Inputs}
	h.Element = v.choice("element", h.Element, attackElements...)
	h.Tag = v.choice("tag", h.Tag, attackKinds...)
	h.Beam = v.flag("beam", h.Beam)
	h.Delay = v.integer("delay", h.Delay, 0, 3600)
	if v.bad {
		return nil
	}
	return &h
}
func (o *abilityOverride) sampleLaunch(p *LaunchSpec, node string) *LaunchSpec {
	if len(p.Inputs) == 0 && len(p.Damage.Inputs) == 0 {
		return p
	}
	q := *p
	h := o.sampleHit(&p.Damage)
	if h == nil {
		return nil
	}
	q.Damage = *h
	v := sampledInputs{p: o.port, node: node, inputs: p.Inputs}
	q.Center = v.choice("center", p.Center, "owner", "primary", "victim")
	q.ICD = v.choice("icd", p.ICD, "none", "normal", "skill", "burst", "sweep", "beam", "plunge", "charge")
	q.Units = v.get("units", p.Units, 0, 4, false)
	q.Snapshot = v.integer("snapshot", p.Snapshot, 0, 3600)
	q.Damage.Poise = v.get("poise", h.Poise, 0, 9999, false)
	q.AlternatePoise = v.get("alternatePoise", p.AlternatePoise, 0, 9999, false)
	q.Hitlag = v.get("hitlag", p.Hitlag, 0, 360, false)
	q.Factor = v.get("factor", p.Factor, 0, 1, false)
	q.Blunt = v.flag("blunt", p.Blunt)
	q.DefenseHalt = v.flag("defenseHalt", p.DefenseHalt)
	if v.bad {
		return nil
	}
	if q.Snapshot > q.Damage.Delay {
		o.port.bus.fail("节点 %s 的快照帧 %d 晚于命中帧 %d", node, q.Snapshot, q.Damage.Delay)
		return nil
	}
	return &q
}
func (o *abilityOverride) sampleSubmission(p *Submission) *Submission {
	if (p.Damage == nil || len(p.Damage.Inputs) == 0) && (p.Aura == nil || len(p.Aura.Inputs) == 0) && (p.Follow == nil || len(p.Follow.Inputs)+len(p.Follow.Damage.Inputs) == 0) {
		return p
	}
	q := *p
	if p.Damage != nil {
		q.Damage = o.sampleHit(p.Damage)
		if q.Damage == nil {
			return nil
		}
	}
	if p.Aura != nil {
		a := *p.Aura
		v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
		a.Element = v.choice("element", a.Element, attackElements[:7]...)
		a.Units = v.get("units", a.Units, .01, 4, false)
		a.Frames = v.integer("frames", a.Frames, 0, 36000)
		a.Every = v.integer("every", a.Every, 1, 1000)
		a.TimerOnly = v.flag("timerOnly", a.TimerOnly)
		if v.bad {
			return nil
		}
		if q.Damage != nil && a.Element != q.Damage.Element {
			o.port.bus.fail("节点 %s 的伤害与附着元素不一致", p.Probe)
			return nil
		}
		q.Aura = &a
	}
	if p.Follow != nil {
		f := *p.Follow
		v := sampledInputs{p: o.port, node: f.Counter, inputs: f.Inputs}
		f.Every = v.integer("every", f.Every, 1, 1000)
		f.Shared = v.flag("shared", f.Shared)
		h := o.sampleHit(&p.Follow.Damage)
		if h == nil || v.bad {
			return nil
		}
		f.Damage = *h
		q.Follow = &f
	}
	return &q
}

// A CharAction is copied by the dispatcher. Resolve per-execution values on
// that copy before enqueuing delayed work or accepting a resource request.
func (o *abilityOverride) sampleAction(a *CharAction) bool {
	v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
	switch a.Type {
	case "wait":
		minimum := 1
		if a.Op == "recast" {
			minimum = 0
		}
		a.Delay = v.integer("delay", a.Delay, minimum, maxActionFrames)
	case "finishCap", "release":
		a.Delay = v.integer("delay", a.Delay, 0, maxActionFrames)
	case "consume":
		a.Value = v.integer("cost", a.Value, 1, 100000000)
		a.Delay = v.integer("wait", a.Delay, 0, maxActionFrames)
	case "set", "timeline":
		a.Value = v.integer("value", a.Value, -100000000, 100000000)
	case "state":
		a.State = v.integer("state", a.State, 0, 10)
	case "window":
		a.Value = v.integer("duration", a.Value, 1, maxActionFrames)
		a.Op = v.choice("window", a.Op, "cancel", "resist", "vulnerable")
	case "hit":
		h := *a.Hit
		h.Element = v.choice("element", h.Element, attackElements...)
		h.Tag = v.choice("tag", h.Tag, attackKinds...)
		h.Beam = v.flag("beam", h.Beam)
		h.BoxW = v.get("width", h.BoxW, 0, 60, false)
		h.BoxL = v.get("length", h.BoxL, 0, 60, false)
		h.OffsetY = v.get("offsetY", h.OffsetY, -30, 30, false)
		a.Hit = &h
	case "command":
		cmd := *a.Command
		cmd.Who = v.choice("who", cmd.Who, "self", "team", "active")
		minimum := 0
		if cmd.Op == "polestar" || cmd.Op == "shield" {
			cmd.FollowActive = v.flag("followActive", cmd.FollowActive)
		}
		if cmd.Op == "shield" {
			cmd.ShieldElement = v.choice("shieldElement", cmd.ShieldElement, shieldElements...)
			cmd.CastShield = v.flag("castShield", cmd.CastShield)
		}
		if cmd.Op == "infuse" || cmd.Op == "healToDebt" || cmd.Op == "selfAura" || cmd.Op == "shield" || cmd.Op == "bountifulCore" || cmd.Op == "convertCore" || cmd.Op == "setCoreLife" || cmd.Op == "setShieldLife" || cmd.Op == "radianceTime" || cmd.Op == "polestar" {
			minimum = 1
		}
		cmd.Duration = v.integer("duration", cmd.Duration, minimum, maxActionFrames)
		cmd.ICD = v.integer("icd", cmd.ICD, 0, maxActionFrames)
		cmd.Hitlag = v.flag("hitlag", cmd.Hitlag)
		cmd.Extra = v.flag("extra", cmd.Extra)
		cmd.PublicKey = v.flag("publicKey", cmd.PublicKey)
		if cmd.Op == "extraHitChance" {
			cmd.Key = v.choice("reaction", cmd.Key, bonusReactions...)
		} else if cmd.Op == "actionLock" {
			cmd.Tag = v.choice("tag", cmd.Tag, lockActions...)
			cmd.WaitRecovery = v.flag("waitRecovery", cmd.WaitRecovery)
		} else if cmd.Op == "infuse" {
			cmd.Tag = v.choice("tag", cmd.Tag, infusionModes...)
		} else {
			cmd.Tag = v.choice("tag", cmd.Tag, commandFilters...)
		}
		elements := attackElements
		if cmd.Op == "infuse" {
			elements = attackElements[:7]
		} else if cmd.Op == "selfAura" || cmd.Op == "selfReact" {
			elements = selfElements
		} else if cmd.Op == "particle" {
			elements = particleElements
		}
		cmd.Element = v.choice("element", cmd.Element, elements...)
		a.Command = &cmd
	case "objects":
		a.Op = v.choice("kind", a.Op, "all", "summon", "field", "realm", "cycle")
	}
	return !v.bad
}

func (in nodeInputs) has(id string) bool { _, ok := in[id]; return ok }

func (in *instance) sampleBuff(d *ClosureDef) *ClosureDef {
	q := *d
	v := sampledInputs{p: in.port, node: d.Node, inputs: d.Inputs}
	q.Duration = v.integer("duration", d.Duration, 0, maxActionFrames)
	q.Span = v.integer("span", d.Span, 0, maxActionFrames)
	q.Limit = v.integer("limit", d.Limit, 1, 64)
	q.Policy = v.choice("policy", d.Policy, "replace", "ignore", "refresh")
	q.MinPieces = v.integer("minPieces", d.MinPieces, 0, 5)
	q.IncludeEnd = v.flag("includeEnd", d.IncludeEnd)
	q.FrameAligned = v.flag("frameAligned", d.FrameAligned)
	q.Extra = v.flag("extra", d.Extra)
	q.ReplaceClaim = v.flag("replaceClaim", d.ReplaceClaim)
	q.RefreshClaim = v.flag("refreshClaim", d.RefreshClaim)
	if (q.ReplaceClaim || q.RefreshClaim) && q.UniqueStatus == "" || q.RefreshClaim && (q.Duration == 0 || q.ReplaceClaim) {
		return nil
	}
	q.RefreshOnAdd = v.flag("refreshOnAdd", d.RefreshOnAdd)
	q.Hitlag = v.flag("hitlag", d.Hitlag)
	q.BindLayer = v.flag("bindLayer", d.BindLayer)
	if v.bad {
		return nil
	}
	// Avoid re-sampling when a recipient takes ownership. Stored effects and
	// their value closures keep the instance-specific duration and clock.
	q.Inputs = nil
	return &q
}

func (in *instance) sampleCondition(c *Condition) bool {
	v := sampledInputs{p: in.port, node: c.Node, inputs: c.Inputs}
	if c.StackAtLeast != nil {
		x := *c.StackAtLeast
		x.Value = v.integer("threshold", x.Value, 0, 64)
		c.StackAtLeast = &x
	}
	if c.StackBelow != nil {
		x := *c.StackBelow
		x.Value = v.integer("threshold", x.Value, 0, 64)
		c.StackBelow = &x
	}
	if c.SetCountAtLeast != nil {
		x := v.integer("threshold", *c.SetCountAtLeast, 0, 5)
		c.SetCountAtLeast = &x
	}
	return !v.bad
}

// A capacity change applies to the next stacking request. Old expiry jobs
// use generation counters, so vacated slots must not be truncated/reused
// without invalidating those generations first.
func (in *instance) sampleStack(g *groupState, def *Stack) bool {
	v := sampledInputs{p: in.port, node: def.Node, inputs: def.Inputs}
	def.Max = v.integer("max", def.Max, 1, 64)
	def.Duration = v.integer("duration", def.Duration, 0, maxActionFrames)
	def.ICD = v.integer("icd", def.ICD, 0, maxActionFrames)
	def.Hitlag = v.flag("hitlag", def.Hitlag)
	if def.Inputs.has("policy") {
		def.Policy = v.integer("policy", def.Policy, 0, 2)
		def.Rotate = def.Policy == 1
	}
	if v.bad {
		return false
	}
	if m := def.Max - len(g.until); m > 0 {
		g.until = append(g.until, make([]int, m)...)
		g.born = append(g.born, make([]uint64, m)...)
		g.generation = append(g.generation, make([]uint64, m)...)
		g.slots = append(g.slots, make([][]*buffInstance, m)...)
	}
	for s := def.Max; s < len(g.until); s++ {
		if g.until[s] != 0 {
			in.deleteSlot(g, s)
			g.until[s] = 0
		}
	}
	return true
}

// The unselected branches are not evaluated. This matters for queries with
// temporary object or event context as well as for the debugger's input list.
func menuValue(e Expr, read func(Expr) float64, b *signalBus) float64 {
	if len(e.Args) < 2 {
		b.fail("菜单节点 %s 缺少选项", e.Key)
		return 0
	}
	v := read(e.Args[0])
	if v < 0 || v >= float64(len(e.Args)-1) || math.Trunc(v) != v {
		b.fail("菜单节点 %s 的序号应为 0 至 %d 的整数，收到 %v", e.Key, len(e.Args)-2, v)
		return 0
	}
	return read(e.Args[1+int(v)])
}

func (p *endpoint) sampleOperation(original *Operation) *Operation {
	op := *original
	in := sampledInputs{p: p, inputs: op.Inputs, node: op.Node}
	switch op.Op {
	case "recordHit":
		op.Frames = in.integer("frames", op.Frames, 1, 36000)
		if in.flag("contact", op.Mode == "contact") {
			op.Mode = "contact"
		} else {
			op.Mode = "execute"
		}
	case "start":
		op.Frames = in.integer("frames", op.Frames, 0, maxActionFrames)
		if in.flag("cast", op.Mode == "cast") {
			if p.ability == nil {
				p.bus.fail("节点 %s 不能在装备图中按施放清理监听", op.Node)
				return nil
			}
			op.Mode = "cast"
		} else {
			op.Mode = "owner"
		}
	case "publish":
		if in.flag("each", op.Mode == "each") {
			op.Mode = "each"
		} else {
			op.Mode = "once"
		}
	case "snapshot":
		if in.flag("shuffle", op.Mode == "shuffle") {
			op.Mode = "shuffle"
		} else {
			op.Mode = ""
		}
	case "sample":
		integer := op.Mode == "int" || op.Mode == "combatInt" || op.Mode == "combatShuffle"
		if integer || op.Mode == "real" || op.Mode == "combatReal" || op.Mode == "combatDisk" {
			low, high := -1e9, 1e9
			if op.Mode == "combatDisk" {
				low, high = 0, 120
			}
			op.Min = in.get("min", op.Min, low, high, integer)
			op.Max = in.get("max", op.Max, low, high, integer)
			if !in.bad && op.Min > op.Max {
				p.bus.fail("节点 %s 的采样下限不能大于上限", op.Node)
				return nil
			}
		}
	}
	if in.bad || p.bus.c.GraphErr != nil {
		return nil
	}
	return &op
}
