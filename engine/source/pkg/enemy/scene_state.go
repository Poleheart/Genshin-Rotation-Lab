package enemy

import (
	"fmt"
	"maps"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
)

// The encounter owns its clock, independent of the life of any one member.
// Each live instance has its own Reactable, modifiers, delayed tasks and Key.
type sceneState struct {
	c                                            *core.Core
	d                                            *phaseDefinition
	units                                        []*sceneBody
	slots                                        map[string]int
	links                                        map[string]*sceneLink
	clocks                                       []sceneTimer
	inputs                                       map[int][]SceneInput
	counters                                     map[string]float64
	label                                        string
	stage, entered, wave, depth, chargedAt, cost int
}
type sceneBody struct {
	shared                   *sceneBody
	scene                    *sceneState
	unit                     SceneUnit
	e                        *Enemy
	s                        *phaseState
	ward                     string
	rule                     *SceneWard
	source                   string
	res, atk, floor          float64
	shaved, feedback, healed float64
	wardLost, down           bool
	probe                    *sceneProbe
}
type sceneLink struct {
	SceneLink
	open        bool
	epoch, uses int
	keys        []int
}
type sceneTimer struct {
	id, key string
	body    *sceneBody
	at      int
}
type sceneFact struct {
	move                                    string
	body                                    *sceneBody
	before, lost, absorbed, applied, shaved float64
	frozen, reacted, manual                 bool
	link                                    string
}

func (e *Enemy) SceneIdentity() (int, int, string, float64) {
	if b := e.lab; b != nil && b.duck != nil {
		return b.idx + 1, b.duck.generation, b.Name, 0
	}
	if s := e.phase; s != nil {
		var h float64
		if s.body != nil {
			h = s.body.unit.Height
		}
		return s.index + 1, s.generation, s.name, h
	}
	return 0, 0, "", 0
}
func (d *phaseDefinition) bindScene(c *core.Core) error {
	if c.Flags.DamageMode || spec.Rule != "" || len(c.Combat.Enemies()) != len(d.Scene.Units) {
		return fmt.Errorf("遭遇蓝图与原生敌人或目标槽数量冲突")
	}
	c.Combat.PhaseTargets = true
	b := &sceneState{c: c, d: d, slots: map[string]int{}, links: map[string]*sceneLink{}, inputs: map[int][]SceneInput{}, counters: map[string]float64{}, label: "常态", stage: 1}
	for i, u := range d.Scene.Units {
		e := c.Combat.Enemy(i).(*Enemy)
		if e.dummy != nil {
			return fmt.Errorf("遭遇对象不能沿用木桩的常驻附着")
		}
		b.slots[u.ID] = i
		body := b.initBody(i, e, nil)
		if u.Reserve {
			e.Alive = false
			body.s.started = false
			body.s.hp = 0
			body.s.generation = 0
			body.s.label = "待命"
		}
		b.units = append(b.units, body)
	}
	for _, l := range d.Scene.Links {
		b.links[l.ID] = &sceneLink{SceneLink: l}
	}
	for _, m := range d.Scene.Inputs {
		b.inputs[m.At] = append(b.inputs[m.At], m)
	}
	c.EncounterFrame = b.tick
	b.watchReactions()
	c.Events.Subscribe(event.OnInitialize, func(...any) {
		for _, u := range b.units {
			if u.e.IsAlive() {
				u.note(u.unit.Node, "对象登场", u.s.hp)
			}
		}
		b.fire("begin", "", sceneFact{})
	}, "enemy-scene-entry")
	return nil
}

func (b *sceneState) initBody(i int, e *Enemy, old *sceneBody) *sceneBody {
	u := b.d.Scene.Units[i]
	s := &phaseState{def: b.d, index: i, name: u.Name, stage: b.stage, label: b.label, maxHP: u.HP, hp: u.HP, entered: b.c.F, started: true}
	s.generation = 1
	x := &sceneBody{scene: b, unit: u, e: e, s: s}
	if old != nil {
		s.generation = old.s.generation + 1
		s.total, s.blocked = old.s.total, old.s.blocked
		x.shaved, x.feedback, x.healed = old.shaved, old.feedback, old.healed
	}
	s.body = x
	e.phase = s
	return x
}

func (b *sceneState) appear(old *sceneBody, node string, pct float64) {
	if old.e.IsAlive() || b.units[old.s.index] != old {
		return
	}
	empty := !slices.ContainsFunc(b.units, func(x *sceneBody) bool { return x.e.IsAlive() })
	i := old.s.index
	e := New(b.c, old.e.prof)
	u := b.initBody(i, e, old)
	if ai := old.e.behavior; ai != nil {
		e.behavior = ai.fresh()
	}
	u.s.hp = u.s.maxHP * pct / 100
	if !b.c.Combat.ReplaceEnemy(i, old.e, e) {
		b.fail(node, "不能复用在场对象")
		return
	}
	b.units[i] = u
	// After a gap the last primary can be a retired target in another
	// slot. Only future queries should see the arrival. Existing missiles
	// keep their original keys, and manual aim retains its direction.
	if empty {
		b.c.Combat.DefaultTarget = e.Key()
		if b.c.Steering == nil {
			b.c.Combat.Player().SetDirection(e.Pos())
		}
	}
	b.c.Combat.SetEnemyPos(i, e.Pos())
	u.note(node, "重新登场", u.s.hp)
	b.fire("arrivalScene", "", sceneFact{body: u, before: u.s.hp})
}

// The world owns the pickup, not the retired enemy. The source remains
// that exact instance even if a replacement has appeared in the same slot.
func (u *sceneBody) dropParticles() {
	n := u.unit.DefeatParticles
	if n == 0 {
		return
	}
	u.marker("encounter", "defeat_drop", "击破产球", float64(n))
	u.scene.c.Tasks.Add(func() {
		u.scene.c.Player.DistributeParticle(character.Particle{
			Source: "击破产球·" + u.unit.Name, Num: float64(n), Ele: attributes.NoElement,
		})
		u.marker("encounter", "defeat_pickup", "拾取无元素微粒", float64(n))
	}, 100)
}

func (u *sceneBody) end(node string, defeated bool) {
	b, s := u.scene, u.s
	if s.retired || !u.e.IsAlive() || b.units[s.index] != u {
		return
	}
	s.retired = true
	s.shield = 0
	u.ward = ""
	u.rule = nil
	s.label = "撤回"
	if defeated {
		s.label = "已击破"
		s.hp = 0
		u.down = true
	}
	u.e.killTarget()
	b.c.Combat.RefreshFields()
	u.note(node, s.label, 0)
	for _, l := range b.d.Scene.Links {
		if slices.Contains(l.Members, u.unit.ID) {
			b.links[l.ID].open = false
		}
	}
	b.clocks = slices.DeleteFunc(b.clocks, func(t sceneTimer) bool { return t.body == u })
	if defeated {
		b.fire("down", "", sceneFact{body: u})
	}
}

func (u *sceneBody) note(node, msg string, value float64) {
	u.s.note(u.e, node, msg, value)
	u.marker("encounter", node, msg, value)
}

func (u *sceneBody) marker(kind, id, text string, value float64) {
	c := u.e.Core
	if !c.Flags.LogDebug {
		return
	}
	m := rotation.Marker{Frame: c.F, Kind: kind, ID: id, Slot: u.s.index + 1, Instance: int(u.e.Key()), Text: u.unit.Name + " · " + text, Value: value}
	c.Log.NewEvent("lab.marker", glog.LogDebugEvent, -1).Write("marker", m)
}

func (u *sceneBody) frame(row []any) []any {
	b := u.scene
	if u.s.generation == 0 {
		row[1] = []string{}
	}
	m := map[string]any{"slot": u.s.index + 1, "generation": u.s.generation, "id": u.unit.ID, "height": u.unit.Height, "defeated": u.down, "broken": u.wardLost, "ward": u.ward, "armor": u.rule != nil && u.rule.Armor, "resist": u.res, "attackUp": u.atk, "shaved": u.shaved, "feedback": u.feedback, "healed": u.healed, "wave": b.wave}
	if owner := u.protector(); owner != u {
		m["shared"] = owner.s.index + 1
		m["sharedShield"] = owner.s.shield
	}
	if u.s.index == 0 {
		m["scene"] = b.d.ID
		m["state"] = b.label
		m["stage"] = b.stage
		m["since"] = b.entered
		m["counters"] = maps.Clone(b.counters)
		links := map[string]any{}
		for _, l := range b.d.Scene.Links {
			a := b.links[l.ID]
			links[l.ID] = map[string]any{"name": l.Name, "open": a.open, "generation": a.epoch, "uses": a.uses, "action": l.Action, "members": l.Members}
		}
		m["links"] = links
		timers := map[string]int{}
		for _, t := range b.clocks {
			timers[t.id] = max(0, t.at-b.c.F)
		}
		m["clocks"] = timers
	}
	return append(row, m)
}

func (b *sceneState) tick() {
	// Iterate the clocks which existed at the frame boundary in insertion
	// order. A preceding callback may cancel or supersede one due this frame.
	if b.c.F < 1 {
		return
	}
	for i := 0; i < len(b.clocks); {
		t := b.clocks[i]
		if t.at > b.c.F {
			i++
			continue
		}
		b.clocks = slices.Delete(b.clocks, i, i+1)
		if t.body == nil || t.body.e.IsAlive() {
			b.fire("due", t.key, sceneFact{body: t.body})
		}
		if b.c.GraphErr != nil {
			return
		}
		i = 0
	}
	for _, m := range b.inputs[b.c.F] {
		b.use(m)
	}
}

func (b *sceneState) use(m SceneInput) {
	u := b.units[0]
	if i, ok := b.slots[m.Ref]; ok {
		u = b.units[i]
	}
	reject := func(reason string) {
		u.s.note(u.e, m.ID, "人工指定未执行 · "+reason, 0)
		u.marker("refused", m.ID, "人工指定未执行 · "+reason, 0)
	}
	if m.Action == "break" {
		switch {
		case !b.d.Scene.Manual:
			reject("当前按实际命中削盾")
		case !u.e.IsAlive():
			reject("目标不在场")
		case m.Generation != 0 && m.Generation != u.s.generation || m.Instance != 0 && m.Instance != int(u.e.Key()):
			reject("目标已换代")
		case u.protector() != u:
			reject("请指定共享护盾的持有者")
		case u.s.shield <= 0:
			reject("没有可破除的护盾")
		default:
			v := u.s.shield
			u.s.shield = 0
			if u.ward == "hp" {
				u.s.blocked += v
			} else {
				u.shaved += v
			}
			u.note(m.ID, "人工指定 · 破盾", v)
			u.breakWard(sceneFact{body: u, before: u.s.hp, manual: true, shaved: v})
		}
		return
	}
	l := b.links[m.Ref]
	if l == nil || !l.open || l.Action != m.Action {
		reject("关系未开启或已处理")
		return
	}
	if m.Generation != 0 && m.Generation != l.epoch {
		reject("关系已换代")
		return
	}
	for i, id := range l.Members {
		other := b.units[b.slots[id]]
		if !other.e.IsAlive() || int(other.e.Key()) != l.keys[i] {
			reject("成员已离场或换代")
			return
		}
	}
	l.open = false
	l.uses++
	u.note(m.ID, "人工指定 · "+l.Name, float64(l.uses))
	if l.Action == "use" {
		for _, id := range l.Members {
			member := b.units[b.slots[id]].e
			if ai := member.behavior; ai != nil && ai.profile.Interrupt > 0 {
				ai.stagger(member, ai.profile.Interrupt, "局部打断")
			}
		}
	}
	b.fire("use", "", sceneFact{link: l.ID, manual: true})
}
func (b *sceneState) fail(node, reason string) {
	if b.c.GraphErr == nil {
		b.c.GraphErr = fmt.Errorf("遭遇节点 %s 在 F%d %s", node, b.c.F, reason)
	}
}
