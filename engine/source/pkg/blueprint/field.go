package blueprint

import (
	"fmt"
	"math"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

// Slot placeholder emitted by the iterator. It is resolved to the snapshot's
// actual generation, never to whatever happened to reuse the slot later.
const eachSlot = "@each"

type fieldWorld struct {
	active            []*areaState
	serial            int
	refreshing, dirty bool
}
type areaState struct {
	observed        *spatial.Pose // last resolved anchor and volume, for the selected replay
	x               *livingObject
	spec            *FieldSpec
	anchor          object
	pos, dir        info.Point
	members         []*areaMember
	scan            int
	updating, dirty bool
}
type areaMember struct {
	bindings []*bindingSet
	q        object
	present  bool
	until    int
	grants   []*areaGrant
}

func (o *abilityOverride) prepareArea(spec *FieldSpec) *areaState {
	f := &areaState{spec: spec, dir: info.Point{Y: 1}, scan: o.c.F}
	c := o.c.Combat
	switch spec.Anchor {
	case "origin":
		var ok bool
		f.pos, f.dir, ok = o.port.center(&Objects{Origin: "player"})
		if !ok {
			return nil
		}
	case "primary":
		// A dead primary must not snap to the new default enemy.
		for _, v := range c.Enemies() {
			if v != nil && v.Key() == c.DefaultTarget {
				f.anchor = object{t: v}
				break
			}
		}
		if !f.anchor.alive() {
			return nil
		}
	case "current":
		f.anchor = o.port.item
		if !f.anchor.alive() {
			return nil
		}
	case "owner":
		f.anchor = object{h: o.owner}
	case "player":
		if c.Player() == nil {
			return nil
		}
	}
	return f
}
func (f *areaState) attach(x *livingObject) {
	x.field = f
	f.x = x
	o := x.graph
	w := &o.world().fields
	w.active = append(w.active, f)
	o.c.Combat.Fields = w
	o.c.Player.RefreshFields = w.Changed
}
func (f *areaState) stop() {
	o := f.x.graph
	w := &o.world().fields
	if i := slices.Index(w.active, f); i >= 0 {
		w.active = slices.Delete(w.active, i, i+1)
	}
	if len(w.active) == 0 {
		o.c.Combat.Fields = nil
		o.c.Player.RefreshFields = nil
	}
	remaining := f.members
	f.members = nil
	for i, m := range remaining {
		present := m.present
		m.present = false
		f.withdraw(m, "revoke")
		if present {
			f.call(m, i, "leave", f.spec.Leave)
		}
	}
}
func (w *fieldWorld) Changed() {
	if w.refreshing {
		w.dirty = true
		return
	}
	w.refreshing = true
	defer func() { w.refreshing = false }()
	for round := 0; len(w.active) > 0; round++ {
		if round >= 32 {
			bus(w.active[0].x.graph.c).fail("领域位置变化超过 32 轮，请检查进入和离开回调")
			return
		}
		w.dirty = false
		for _, f := range slices.Clone(w.active) {
			if f.x.reason == "" {
				f.update(false)
			}
		}
		if !w.dirty {
			return
		}
	}
}
func (f *areaState) due() int {
	due := f.scan
	for _, m := range f.members {
		if !m.present && m.until > 0 {
			due = min(due, m.until)
		}
	}
	return due
}
func (f *areaState) count(grants bool) int {
	result := 0
	for _, m := range f.members {
		if !m.q.alive() {
			continue
		}
		if !grants {
			if m.present {
				result++
			}
			continue
		}
		for _, g := range m.grants {
			if g.valid() {
				result++
			}
		}
	}
	return result
}
func (f *areaState) contains(q object) *areaMember {
	for _, m := range f.members {
		if m.q == q {
			return m
		}
	}
	return nil
}
func (f *areaState) sample() ([]object, bool) {
	o := f.x.graph
	p := o.port
	pos, dir := f.pos, f.dir
	f.observed = nil
	switch f.spec.Anchor {
	case "host":
		if !f.x.parent.alive() {
			return nil, false
		}
		pos = f.x.parent.pos
	case "player":
		var ok bool
		pos, dir, ok = p.center(&Objects{Origin: "player"})
		if !ok {
			return nil, false
		}
	case "primary", "current", "owner":
		if !f.anchor.alive() {
			return nil, false
		}
		var ok bool
		pos, ok = p.position(f.anchor)
		// A benched owner is out of the world but has not been destroyed.
		if !ok {
			return nil, true
		}
		if f.anchor.t != nil {
			dir = f.anchor.t.Direction()
		} else {
			_, dir, _ = p.center(&Objects{Origin: "player"})
		}
		if dir.MagnitudeSquared() == 0 {
			dir = info.Point{Y: 1}
		} else {
			dir = dir.Normalize()
		}
	}
	if o.c.Combat.Scene != nil {
		f.observed = &spatial.Pose{X: pos.X, Y: pos.Y, DX: dir.X, DY: dir.Y}
	}
	defer f.x.restore()()
	eligible := p.selectObjects(f.spec.Candidates)
	a := f.spec.Area
	if a == nil {
		return eligible, true
	}
	sampled, valid := p.sampleArea(*a)
	if !valid {
		return nil, false
	}
	a = &sampled
	if f.observed != nil {
		shape := spatial.Geometry(a.orientedPattern(pos, dir).Shape)
		// The scene, ruler and inspector all refer to the sampled shape,
		// including its rotated offset, just as they do for native fields.
		// Keep the unshifted anchor in f.pos for later membership scans.
		f.observed.X, f.observed.Y = shape.X, shape.Y
		f.observed.Area = &shape
	}
	center := pos.Add(info.Point{X: a.OffsetX, Y: a.OffsetY}.Rotate(dir))
	insideNow := eligible[:0]
	for _, q := range eligible {
		if at, known := p.position(q); known && inside(a, at.Sub(center), dir) {
			insideNow = append(insideNow, q)
		}
	}
	return p.limitByRange(insideNow, center, a.Limit), true
}
func (f *areaState) update(clock bool) {
	if f.updating {
		f.dirty = true
		return
	}
	f.updating = true
	defer func() { f.updating = false }()
	x := f.x
	due := f.due()
	for round := 0; x.reason == ""; round++ {
		if !x.alive() {
			x.close("expired")
			return
		}
		if round >= 32 {
			bus(x.graph.c).fail("领域 %s 的成员在同帧反复变化", x.node)
			return
		}
		f.dirty = false
		f.diff(clock)
		if !f.dirty {
			break
		}
		clock = false
	}
	if f.due() != due {
		x.arm()
	}
}
func (f *areaState) diff(clock bool) {
	x := f.x
	now := x.graph.c.F
	scan := clock && now >= f.scan
	if scan {
		f.scan = now + f.spec.Scan
	}
	selected, ok := f.sample()
	if !ok {
		x.close("lost")
		return
	}
	prev := slices.Clone(f.members)
	// Resolve dead, expired and departing recipients before new arrivals.
	for i, m := range prev {
		if !x.alive() {
			return
		}
		alive := m.q.alive()
		if !m.present {
			if m.until <= now || !alive {
				f.withdraw(m, "revoke")
			}
			continue
		}
		if alive && member(selected, m.q) {
			continue
		}
		m.present = false
		m.until = now
		if alive {
			m.until += f.spec.Grace
		}
		if m.until == now {
			f.withdraw(m, "revoke")
		}
		f.call(m, i, "leave", f.spec.Leave)
	}
	if !x.alive() {
		return
	}
	f.members = slices.DeleteFunc(f.members, func(m *areaMember) bool { return !m.present && (m.until <= now || !m.q.alive()) })
	var entered []*areaMember
	for i, q := range selected {
		if !x.alive() {
			return
		}
		if !q.alive() {
			continue
		}
		m := f.contains(q)
		if m != nil && m.present {
			continue
		}
		if m == nil {
			m = &areaMember{q: q}
			f.members = append(f.members, m)
		}
		m.present = true
		m.until = 0
		f.restoreGrants(m)
		entered = append(entered, m)
		f.call(m, i, "join", f.spec.Enter)
	}
	if !scan {
		return
	}
	for i, q := range selected {
		if !x.alive() {
			return
		}
		m := f.contains(q)
		if m == nil || !m.present || !q.alive() || slices.Contains(entered, m) {
			continue
		}
		if f.spec.Restore {
			f.restoreGrants(m)
		}
		if len(f.spec.Stay) > 0 {
			f.call(m, i, "stay", f.spec.Stay)
		}
	}
}
func (f *areaState) each(program []CharAction) {
	for i, m := range slices.Clone(f.members) {
		if !f.x.alive() {
			return
		}
		if m.present && m.q.alive() {
			f.call(m, i, "memberPulse", program)
		}
	}
}
func (f *areaState) call(m *areaMember, i int, state string, program []CharAction) {
	defer f.record(m, state, nil, 0, 0)()
	if len(program) == 0 {
		return
	}
	x := f.x
	x.enter(x.restore, func() {
		o := x.graph
		o.port.item, o.port.index = m.q, i
		o.actions(program, o.src)
	})
}
func (f *areaState) record(m *areaMember, state string, g *areaGrant, before, after float64) func() {
	x := f.x
	o := x.graph
	group, node, site := "", x.node, x.where
	if g != nil {
		group, node, site = g.spec.Group, g.node, g.where
	}
	if o.c.Flags.LogDebug && o.c.Log != nil && state != "stay" && state != "memberPulse" {
		o.c.Log.NewEvent(x.label, glog.LogCharacterEvent, x.slot.actor).
			Write("object_event", state).Write("object_instance", x.instance).
			Write("object_group", group).Write("object_member", int(m.q.id())).
			Write("object_value", after).Write("object_before", before).Write("object_unit", grantUnit(g)).Write("object_frames", max(0, m.until-o.c.F))
	}
	t := o.tape()
	if t == nil {
		return func() {}
	}
	v := o.at(site, "object", x.label)
	v.State, v.Key, v.Slot, v.Instance, v.Node = state, x.label, x.slot.key, x.instance, node
	v.Mount = x.mountPath()
	v.Provider = group
	v.Cast = o.castID(x.cast)
	v.Local = traceInt(o.c.F - x.born)
	v.Cause = x.originSeq
	if m.q.t != nil {
		v.Target = traceInt(int(m.q.t.Key()))
	} else {
		v.Recipient = traceInt(m.q.h.Index())
	}
	if g != nil {
		v.Ticket = g.id
		v.Before, v.After = number(before), number(after)
		v.Unit = g.spec.Kind
		g.annotate(&v)
	} else if state == "leave" {
		v.Value = number(float64(max(0, m.until-o.c.F)))
		v.Unit = "frames"
	}
	done := t.Push(v)
	if g != nil && (state == "grant" || state == "update" || state == "restore") {
		g.lastSeq = t.Current().Seq
	}
	return done
}

func (o *abilityOverride) fieldAction(a CharAction, src int) {
	success := false
	switch a.Type {
	case "eachMember":
		if x := o.lookupObject(a.Key); x.alive() && x.field != nil {
			if x.graph == o {
				x.field.each(a.Then)
			} else {
				bus(o.c).fail("节点 %s 需要在创建领域的蓝图中逐成员执行", a.Node)
			}
		}
		return
	case "objects":
		items, valid := o.selectLiving(a)
		if !valid {
			return
		}
		old := o.iteration
		defer func() { o.iteration = old }()
		for _, x := range items {
			if x.alive() {
				o.iteration = x
				o.actions(a.Then, src)
				success = true
			}
		}
		if !success {
			o.actions(a.Else, src)
		}
		return
	case "grant":
		if x := o.contextObject; x.alive() && x.field != nil {
			if m := x.field.contains(o.port.item); m != nil && m.present && m.q.alive() {
				success = x.field.grant(m, a)
			}
		}
	case "purge":
		if x := o.currentObject(a.Key); x != nil && x.field != nil && (o.contextObject == nil || o.contextObject.slot != x.slot || o.contextObject == x) {
			for _, q := range o.port.selectObjects(a.Targets) {
				if m := x.field.contains(q); m != nil && x.field.purge(m, a.Second) {
					success = true
				}
			}
		}
	case "move":
		pos := info.Point{X: o.eval(a.Position.X), Y: o.eval(a.Position.Y)}
		if !validBattlePoint(pos) {
			bus(o.c).fail("节点 %s 坐标超过允许范围", a.Node)
			return
		}
		combat := o.c.Combat
		var step float64
		if a.Op == "pull" {
			step = o.eval(a.Amount)
			if !(step >= 0 && step <= 10000) {
				bus(o.c).fail("节点 %s 单次牵引距离须在 0 至 10000 米之间", a.Node)
				return
			}
		}
		for _, q := range o.port.selectObjects(a.Targets) {
			if !q.alive() {
				continue
			}
			if a.Op == "pull" {
				if combat.PullToward(q.t, pos, step) {
					success = true
				}
				continue
			}
			if a.Op == "travel" {
				if q.h == nil || q.h.Index() != o.c.Player.Active() || combat.Player() == nil {
					continue
				}
				scale := q.h.MovementScale()
				origin := combat.Player().Pos()
				v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
				options := core.SkillTravel{
					Delta: pos.Scale(scale), Report: !info.HasMovementOverride(o.inputs),
					Frames: v.integer("travelFrames", 0, 0, maxActionFrames),
					Delay:  v.integer("travelDelay", 0, 0, maxActionFrames),
					Radius: v.get("travelRadius", 0, 0, 120, false),
					Angle:  v.get("travelAngle", 0, -180, 180, false),
					Stop:   v.flag("stopOnContact", false), TraceOnly: v.flag("traceOnly", false),
				}
				if v.bad {
					return
				}
				if !validBattlePoint(origin.Add(options.Offset())) {
					bus(o.c).fail("节点 %s 位移后坐标超过允许范围", a.Node)
					return
				}
				// Read the path in this cast only. The execution output runs
				// immediately, including when positions are held fixed.
				path := o.c.TravelBySkill(q.h.Index(), options)
				if o.impact != nil {
					o.impact.path = path
				}
				success = path != nil
				continue
			}
			if q.t != nil {
				for i, t := range combat.Enemies() {
					if q.t == t {
						if t.Pos() != pos {
							combat.SetEnemyPos(i, pos)
						}
						success = true
						break
					}
				}
			} else if q.h != nil && o.c.Player.Active() == q.h.Index() && combat.Player() != nil {
				v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
				face := v.flag("facePrimary", false)
				if v.bad {
					return
				}
				o.c.MovePlayerBySkill(pos, false)
				if face && !o.c.Flags.DisableSkillMovement {
					o.c.Player.FaceSkillTarget(combat)
				}
				success = true
			}
		}
	}
	if success {
		o.actions(a.Then, src)
	} else {
		if t := o.tape(); t != nil {
			v := o.at(a.Addr, "skip", fmt.Sprintf("领域操作未命中 · %s", a.Type))
			v.Node = a.Node
			t.Put(v)
		}
		o.actions(a.Else, src)
	}
}

func validBattlePoint(pos info.Point) bool {
	return math.Abs(pos.X) <= 10000 && math.Abs(pos.Y) <= 10000
}
