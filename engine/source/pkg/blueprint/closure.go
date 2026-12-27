package blueprint

import (
	"fmt"
	"maps"
	"reflect"
	"slices"
	"strings"
	"unicode"
	"unicode/utf8"

	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// Definitions are immutable. A live instance owns its clock and captured values.
// Channel IDs survive reordering in the editor.
type ClosureDef struct {
	Node         string     `json:"node,omitempty"`
	Inputs       nodeInputs `json:"inputs,omitempty"`
	Addr         origin     `json:"-"`
	IncludeEnd   bool
	FrameAligned bool `json:"frameAligned,omitempty"`
	RefreshOnAdd bool `json:"refreshOnAdd,omitempty"`
	// Exclusive identifies the replacement group, independently of the node's lookup key.
	Exclusive             string
	UniqueStatus          string `json:"uniqueStatus,omitempty"`
	ReplaceClaim          bool   `json:"replaceClaim,omitempty"`
	RefreshClaim          bool   `json:"refreshClaim,omitempty"`
	Extra                 bool   `json:"extra,omitempty"`
	BindLayer             bool
	MinPieces             int
	Params                map[string]Expr
	Hitlag                bool
	Key                   string
	Duration, Span, Limit int
	Policy                string
	Effects               []ClosureEffect
}
type ClosureEffect struct {
	Caption string `json:"caption,omitempty"`
	Addr    origin `json:"-"`
	ID      string
	Source  Mod
	Formula Expr
}
type BuffSelector struct {
	QueryNode   string     `json:"queryNode,omitempty"`
	QueryInputs nodeInputs `json:"queryInputs,omitempty"`
	Key, Pick   string
	Index       int
}
type BuffRead struct {
	BuffSelector
	Field string
}
type BuffChange struct {
	Node   string     `json:"node,omitempty"`
	Inputs nodeInputs `json:"inputs,omitempty"`
	BuffSelector
	Op, Slot string
	Value    *Expr
	Frames   int
	Restart  bool
}
type buffInstance struct {
	traceEnded                 bool
	traceID                    int
	quotas                     map[string]*rules.Quota
	inline                     *bindingSet
	dependents                 []*bindingSet
	host                       *instance
	exclusive                  string
	def                        *ClosureDef
	serial                     uint64
	born, start, until, origin int
	params                     map[string]float64
	dead                       bool
	initial, stored            []float64
	reading                    []bool
}

func (q BuffSelector) valid() bool {
	return q.Key != "" && q.Index >= 0 && contains([]string{"created", "latest", "oldest", "soonest", "index"}, q.Pick)
}
func validField(field string) bool {
	k, slot, has := strings.Cut(field, ".")
	if has {
		return slot != "" && contains([]string{"initial", "stored", "final", "remaining", "available", "spent", "lastHit", "lastTarget", "lastFrame"}, k)
	}
	return contains([]string{"exists", "count", "born", "age", "left", "duration", "progress"}, field)
}
func (r BuffRead) valid() bool { return r.BuffSelector.valid() && validField(r.Field) }

func validateClosureAction(a Action) error {
	if a.Type == "changeBuff" {
		m := a.Change
		if m == nil || !m.BuffSelector.valid() {
			return fmt.Errorf("invalid instance selector")
		}
		switch m.Op {
		case "write":
			if m.Slot == "" || m.Value == nil {
				return fmt.Errorf("missing effect value")
			}
			return validateExpr(*m.Value, 0)
		case "remove":
			return nil
		case "refresh", "extend":
			if m.Frames < 1 || m.Frames > 36000 {
				return fmt.Errorf("invalid duration")
			}
			return nil
		}
		return fmt.Errorf("unknown buff operation")
	}
	d := a.Spawn
	if d == nil || d.MinPieces < 0 || d.MinPieces > 5 || d.Key == "" || d.Duration < 0 || d.Duration > 36000 || d.Limit < 1 || d.Limit > 64 || d.Span < 0 || d.Span > 36000 ||
		!contains([]string{"ignore", "replace", "refresh"}, d.Policy) || len(d.Effects) > 16 {
		return fmt.Errorf("invalid buff definition")
	}
	if (d.ReplaceClaim || d.RefreshClaim) && d.UniqueStatus == "" {
		return fmt.Errorf("shared replacement or refresh requires a status name")
	}
	if d.RefreshClaim && (d.ReplaceClaim || d.Duration == 0 && !d.Inputs.has("duration")) {
		return fmt.Errorf("同名仅续时要求有限持续帧，不能同时启用同名替换")
	}
	if d.UniqueStatus != "" && (strings.TrimSpace(d.UniqueStatus) != d.UniqueStatus || utf8.RuneCountInString(d.UniqueStatus) > 128 || strings.IndexFunc(d.UniqueStatus, unicode.IsControl) >= 0) {
		return fmt.Errorf("invalid shared status name")
	}
	for id, param := range d.Params {
		if id == "" {
			return fmt.Errorf("empty capture id")
		}
		if err := validateExpr(param, 0); err != nil {
			return err
		}
	}
	if err := checkQuotas(d); err != nil {
		return err
	}
	slots := map[string]bool{}
	for i, c := range d.Effects {
		if c.ID == "" || slots[c.ID] {
			return fmt.Errorf("duplicate or empty effect id")
		}
		slots[c.ID] = true
		if err := validateMod("capture", i, c.Source); err != nil {
			return err
		}
	}
	for _, c := range d.Effects {
		if err := validateExprScope(c.Formula, 0, d); err != nil {
			return err
		}
	}
	return nil
}
func (d *ClosureDef) slot(id string) int {
	for i, c := range d.Effects {
		if c.ID == id {
			return i
		}
	}
	return -1
}
func (d *ClosureDef) localAllowed(field string) bool {
	kind, id, has := strings.Cut(field, ".")
	if has {
		if kind == "arg" {
			_, ok := d.Params[id]
			return ok
		}
		return (kind == "initial" || kind == "stored" || kind == "live") && d.slot(id) >= 0
	}
	switch field {
	case "progress":
		return d.Span > 0 || d.Duration > 0 || d.Inputs.has("span") || d.Inputs.has("duration")
	case "left":
		return d.Duration > 0 || d.Inputs.has("duration")
	case "age", "born", "duration":
		return true
	}
	return false
}

func (in *instance) clock(d *ClosureDef) int {
	if d.Hitlag {
		if d.IncludeEnd || d.FrameAligned {
			return in.owner.EndFrameClock()
		}
		return in.owner.TimePassed
	}
	return in.c.F
}

// until is the authored end frame (left=0). Old graphs exclude it.
// Native effects can opt in to a last valid hit on that exact frame.
func (x *buffInstance) expiry() int {
	if x.def.IncludeEnd && x.until >= 0 {
		return x.until + 1
	}
	return x.until
}
func (x *buffInstance) alive(in *instance) bool {
	return !x.dead && (x.until < 0 || in.clock(x.def) < x.expiry())
}

// Read the claim on the effect's own clock, including hitlag and refreshes.
func (x *buffInstance) LabRemaining() int {
	if !x.alive(x.host) {
		return 0
	}
	if x.until < 0 {
		return -1
	}
	return x.expiry() - x.host.clock(x.def)
}
func (x *buffInstance) LabRefresh(duration int) bool {
	if !x.def.RefreshClaim || duration <= 0 || x.until < 0 || !x.alive(x.host) {
		return false
	}
	in, old := x.host, x.until
	x.until = in.clock(x.def) + duration
	in.traceRefresh(x, old)
	in.attachBuff(x)
	in.notifyChange(x, "refresh")
	return true
}
func (x *buffInstance) LabSupersede() bool {
	if !x.def.ReplaceClaim {
		return false
	}
	x.host.dropBuff(x)
	return true
}
func (x *buffInstance) key(in *instance, i int) string {
	if i == 0 && x.exclusive != "" {
		return x.exclusive
	}
	return fmt.Sprintf("closure-%s-%d-%d", in.spec.ID, x.serial, i)
}
func (in *instance) dropBuff(x *buffInstance) {
	if x.dead {
		return
	}
	if in.tape() != nil {
		op := "remove"
		if !x.alive(in) {
			op = "expire"
		}
		in.traceDrop(x, op)
	}
	x.dead = true
	if x.def.UniqueStatus != "" {
		in.owner.ReleaseLabStatus(x.def.UniqueStatus, x)
	}
	defer in.notifyChange(x, "remove")
	if x.exclusive != "" && in.exclusive[x.exclusive] == x {
		delete(in.exclusive, x.exclusive)
	}
	x.inline.close("remove")
	closeBindings(x.dependents, "remove")
	x.dependents = nil
}
func (in *instance) attachBuff(x *buffInstance) {
	if x.inline != nil {
		// Refresh the native deadlines but never recreate a revoked slot or reset its quota.
		for _, v := range x.inline.slots {
			v.register()
		}
		return
	}
	s := &bindingSet{host: in, inline: x, state: x, addr: modAddress{owner: "buff", key: x.def.Key, generation: int(x.serial), target: object{h: in.owner}}, born: x.born, start: x.origin, until: -1}
	for i, c := range x.def.Effects {
		priority, ok := in.modPriority(c.Source)
		if !ok {
			bus(in.c).fail("状态 %s 的优先级无效", x.def.Key)
			return
		}
		s.add(c, x.initial[i], priority)
	}
	x.inline = s
	x.quotas = s.pools
	s.attach()
}
func (in *instance) finalValue(x *buffInstance, i int) float64 {
	defer in.port.selectingEffect(object{h: in.owner})()
	if !x.alive(in) || x.inline != nil && x.inline.slots[i].revoked {
		return 0
	}
	if x.reading[i] {
		bus(in.c).fail("修正存在循环依赖 · %s → %s.%s。请检查公开槽与闭包引用", in.spec.ID, x.def.Key, x.def.Effects[i].ID)
		return 0
	}
	x.reading[i] = true
	defer func() { x.reading[i] = false }()
	v := in.evaluate(x.def.Effects[i].Formula, x)
	if t := in.tape(); t != nil && t.Values() {
		in.traceEffect(x, i, "effect", nil, v, "")
	}
	return v
}
func (in *instance) local(x *buffInstance, field string) float64 {
	d := x.def
	switch field {
	case "born":
		return float64(x.born)
	case "duration":
		return float64(d.Duration)
	case "age":
		return float64(in.clock(d) - x.origin)
	case "left":
		return float64(max(0, x.until-in.clock(d)))
	case "progress":
		span := d.Span
		if span == 0 {
			span = d.Duration
		}
		if span == 0 {
			return 0
		}
		return min(1, max(0, float64(in.clock(d)-x.start)/float64(span)))
	}
	kind, id, _ := strings.Cut(field, ".")
	if kind == "arg" {
		return x.params[id]
	}
	i := d.slot(id)
	if i < 0 {
		return 0
	}
	switch kind {
	case "stored":
		return x.stored[i]
	case "initial":
		return x.initial[i]
	case "live":
		return in.eval(d.Effects[i].Source.Value)
	case "final":
		return in.finalValue(x, i)
	case "remaining", "available", "spent", "lastHit", "lastTarget", "lastFrame":
		if m := d.Effects[i].Source.Provide; m != nil {
			return x.quotas[m.Quota].Read(kind)
		}
	}
	return 0
}
func (in *instance) findBuff(q BuffSelector) (*buffInstance, int) {
	if len(q.QueryInputs) > 0 {
		v := sampledInputs{p: in.port, node: q.QueryNode, inputs: q.QueryInputs}
		q.Pick = v.choice("pick", q.Pick, "latest", "oldest", "soonest", "index")
		q.Index = v.integer("index", q.Index, 0, 63)
		if v.bad {
			return nil, 0
		}
	}
	var selected *buffInstance
	n := 0
	for _, x := range in.buffs[q.Key] {
		if !x.alive(in) {
			continue
		}
		switch q.Pick {
		case "created":
			if in.created[q.Key] == x {
				selected = x
			}
		case "index":
			if n == q.Index {
				selected = x
			}
		case "latest":
			selected = x
		case "oldest":
			if selected == nil {
				selected = x
			}
		case "soonest":
			if selected == nil || x.until >= 0 && (selected.until < 0 || selected.expiry() > x.expiry()) {
				selected = x
			}
		}
		n++
	}
	return selected, n
}
func (in *instance) readBuff(r BuffRead) float64 {
	x, n := in.findBuff(r.BuffSelector)
	if r.Field == "count" {
		return float64(n)
	}
	if x == nil {
		return 0
	}
	if r.Field == "exists" {
		return 1
	}
	return in.local(x, r.Field)
}
func (in *instance) executeBuff(a Action) bool {
	return in.executeBoundBuff(a, nil)
}
func (in *instance) executeBoundBuff(a Action, layer *layerRef) bool {
	if a.Spawn != nil && a.Type == "createBuff" {
		return in.spawnBoundBuff(a.Spawn, layer)
	}
	m := a.Change
	x, _ := in.findBuff(m.BuffSelector)
	if x == nil {
		return false
	}
	switch m.Op {
	case "remove":
		in.dropBuff(x)
	case "write":
		i := x.def.slot(m.Slot)
		if i < 0 || x.inline != nil && x.inline.slots[i].revoked {
			return false
		}
		old := x.stored[i]
		x.stored[i] = in.eval(*m.Value)
		if x.inline != nil {
			x.inline.slots[i].sampled = in.c.F
		}
		if in.tape() != nil {
			in.traceEffect(x, i, "store", &old, x.stored[i], "")
		}
	case "extend", "refresh":
		old := x.until
		if m.Op == "extend" {
			if x.until < 0 {
				return false
			}
			x.until += m.Frames
		} else {
			x.until = in.clock(x.def) + m.Frames
			if m.Restart {
				x.start = in.clock(x.def)
			}
		}
		in.traceRefresh(x, old)
		in.attachBuff(x)
		in.notifyChange(x, "refresh")
	}
	return true
}
func (in *instance) spawnBuff(d *ClosureDef) bool {
	return in.spawnBoundBuff(d, nil)
}
func (in *instance) spawnBoundBuff(d *ClosureDef, layer *layerRef) bool {
	defer in.port.selectingEffect(object{h: in.owner})()
	if !d.BindLayer {
		layer = nil
	}
	if layer != nil && layer.group.generation[layer.slot] != layer.version {
		delete(in.created, d.Key)
		return false
	}
	// Check before dropping an exclusive group or spending any instance slots.
	if d.UniqueStatus != "" && in.owner.StatusIsActive(d.UniqueStatus) &&
		(!d.ReplaceClaim || !in.owner.ReplaceSharedStatus(d.UniqueStatus)) {
		if d.RefreshClaim {
			in.owner.RefreshSharedStatus(d.UniqueStatus, d.Duration)
		}
		delete(in.created, d.Key)
		return false
	}
	// A layer can be replaced independently of other layers of the same group.
	var exclusive string
	if d.Exclusive != "" {
		suffix := ""
		if layer != nil {
			suffix = layer.suffix
		}
		exclusive = in.key(d.Exclusive, suffix)
		if in.exclusive == nil {
			in.exclusive = make(map[string]*buffInstance)
		}
		if old := in.exclusive[exclusive]; old != nil {
			in.dropBuff(old)
		}
	}
	if in.buffs == nil {
		in.buffs = map[string][]*buffInstance{}
	}
	if in.created == nil {
		in.created = map[string]*buffInstance{}
	}
	now := in.clock(d)
	old := in.buffs[d.Key]
	list := old[:0]
	for _, x := range old {
		if x.alive(in) {
			list = append(list, x)
		} else {
			in.dropBuff(x)
		}
	}
	clear(old[len(list):])
	in.buffs[d.Key] = list
	if len(list) >= d.Limit && d.Policy != "replace" {
		delete(in.created, d.Key)
		if d.Policy == "refresh" && d.Duration > 0 {
			for _, x := range list {
				old := x.until
				x.until = in.clock(x.def) + d.Duration
				in.traceRefresh(x, old)
				in.attachBuff(x)
				in.notifyChange(x, "refresh")
			}
		}
		return false
	}
	in.serial++
	x := &buffInstance{host: in, def: d, serial: in.serial, born: in.c.F, origin: now, start: now, until: -1, reading: make([]bool, len(d.Effects))}
	if d.Duration > 0 {
		x.until = now + d.Duration
	}
	for _, c := range d.Effects {
		x.initial = append(x.initial, in.eval(c.Source.Value))
	}
	if len(d.Params) > 0 {
		x.params = make(map[string]float64, len(d.Params))
		if in.tape() != nil {
			for _, id := range slices.Sorted(maps.Keys(d.Params)) {
				x.params[id] = in.eval(d.Params[id])
			}
		} else {
			for id, expr := range d.Params {
				x.params[id] = in.eval(expr)
			}
		}
	}
	x.stored = append([]float64(nil), x.initial...)
	for len(list) >= d.Limit {
		in.dropBuff(list[0])
		list = list[1:]
	}
	// On-add refresh is independent from the policy for a full stack.
	// Keep each layer's creation frame, stored values and spent charges.
	if d.RefreshOnAdd {
		for _, prev := range list {
			old := prev.until
			prev.until = -1
			if d.Duration > 0 {
				prev.until = in.clock(prev.def) + d.Duration
			}
			in.traceRefresh(prev, old)
			in.attachBuff(prev)
		}
	}
	in.buffs[d.Key] = append(list, x)
	in.created[d.Key] = x
	if d.UniqueStatus != "" {
		in.owner.ClaimLabStatus(d.UniqueStatus, x)
	}
	if exclusive != "" {
		x.exclusive = exclusive
		in.exclusive[exclusive] = x
	}
	if layer != nil {
		refs := layer.group.slots[layer.slot]
		layer.group.slots[layer.slot] = append(refs, x)
	}
	if in.tape() != nil {
		in.traceGrant(x)
	}
	in.attachBuff(x)
	if d.RefreshOnAdd {
		for _, prev := range slices.Clone(list) {
			if prev.alive(in) {
				in.notifyChange(prev, "refresh")
			}
		}
	}
	in.notifyChange(x, "apply")
	return true
}

// Snapshots may be loaded without going through the editor. Follow only
// final-value reads inside live expressions. Stored and captured reads terminate.
func validateClosureGraph(s any) error {
	if err := checkModGraph(s); err != nil {
		return err
	}
	type port struct{ key, slot string }
	edges := map[port][]port{}
	charged := map[port]bool{}
	var walkExpr func(Expr, func(Expr))
	walkExpr = func(e Expr, visit func(Expr)) {
		visit(e)
		for _, seq := range [][]Expr{e.Args, e.Add, e.Mul, e.Min, e.Max} {
			for _, v := range seq {
				walkExpr(v, visit)
			}
		}
		for _, child := range []*Expr{e.Sample, e.Then, e.Else} {
			if child != nil {
				walkExpr(*child, visit)
			}
		}
		if e.Source != nil && e.Source.At != nil {
			walkExpr(*e.Source.At, visit)
		}
	}
	// Both entry formats may hold effects inside callbacks or timeline groups.
	if err := inspectIR(reflect.ValueOf(s), func(v any) error {
		if a, ok := v.(Action); ok {
			if d := a.Spawn; a.Type == "createBuff" && d != nil {
				for _, c := range d.Effects {
					src := port{d.Key, c.ID}
					if m := c.Source.Provide; m != nil && m.Limit > 0 {
						charged[src] = true
					}
					walkExpr(c.Formula, func(e Expr) {
						slot, live := strings.CutPrefix(e.Local, "live.")
						if !live {
							return
						}
						i := d.slot(slot)
						if i < 0 {
							return
						}
						walkExpr(d.Effects[i].Source.Value, func(v Expr) {
							if r := v.Lookup; r != nil {
								if id, final := strings.CutPrefix(r.Field, "final."); final {
									edges[src] = append(edges[src], port{r.Key, id})
								}
							}
						})
					})
				}
			}
		}
		return nil
	}); err != nil {
		return err
	}
	// A charge lookup only makes sense on a counted effect. Check every
	// use site, including gates, free-use conditions and indexed sources.
	if err := inspectIR(reflect.ValueOf(s), func(v any) error {
		if q, ok := v.(BuffRead); ok {
			field, slot, _ := strings.Cut(q.Field, ".")
			switch field {
			case "remaining", "available", "spent", "lastHit", "lastTarget", "lastFrame":
				if !charged[port{q.Key, slot}] {
					return fmt.Errorf("读取 Buff %s · 效果 %s 未设置触发次数，不能读取 %s", q.Key, slot, field)
				}
			}
		}
		return nil
	}); err != nil {
		return err
	}
	state := map[port]int{}
	var visit func(port) error
	visit = func(p port) error {
		if state[p] == 1 {
			return fmt.Errorf("recursive buff value %s / %s", p.key, p.slot)
		}
		if state[p] == 2 {
			return nil
		}
		state[p] = 1
		for _, next := range edges[p] {
			if err := visit(next); err != nil {
				return err
			}
		}
		state[p] = 2
		return nil
	}
	for p := range edges {
		if err := visit(p); err != nil {
			return err
		}
	}
	return nil
}
