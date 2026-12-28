package blueprint

import (
	"fmt"
	"github.com/genshinsim/gcsim/internal/template/crystallize"
	"github.com/genshinsim/gcsim/internal/template/nightsoul"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/player/shield"
	"github.com/genshinsim/gcsim/pkg/enemy"
	"math"
	"sort"
	"strings"
)

// Object references stored by a graph are scoped to the creating bus. Keeping
// the actual object in a snapshot prevents a respawn from hijacking a grant.
type object struct {
	h *character.CharWrapper
	t info.Target
	u *constructRef
}

func (q object) id() float64 {
	if q.u != nil {
		return 4 + float64(q.u.serial)
	}
	if q.h != nil {
		return float64(q.h.Index() + 1)
	}
	if q.t != nil {
		return -1 - float64(q.t.Key())
	}
	return 0
}
func (b *signalBus) object(id float64) object {
	if id > 4 {
		for _, q := range b.structures() {
			if q.id() == id {
				return q
			}
		}
		return object{}
	}
	if id > 0 {
		return b.actor(int(id) - 1)
	}
	if id < 0 {
		if id == -1 && b.c.Combat.Player() != nil {
			return object{t: b.c.Combat.Player()}
		}
		for _, q := range b.c.Combat.Gadgets() {
			if q != nil && -1-float64(q.Key()) == id {
				return object{t: q}
			}
		}
		for _, q := range b.c.Combat.Enemies() {
			if q != nil && -1-float64(q.Key()) == id {
				return object{t: q}
			}
		}
	}
	return object{}
}
func (q object) empty() bool { return q.h == nil && q.t == nil && q.u == nil }
func (q object) alive() bool {
	return q.h != nil || q.t != nil && q.t.IsAlive() || q.u != nil && q.u.present()
}
func member(set []object, q object) bool {
	for _, v := range set {
		if v == q {
			return true
		}
	}
	return false
}
func (p *endpoint) position(q object) (info.Point, bool) {
	if q.u != nil {
		return q.u.unit.Pos(), q.u.present()
	}
	if q.t != nil {
		return q.t.Pos(), true
	}
	if q.h != nil && q.h.Index() == p.bus.c.Player.Active() {
		if u := p.bus.c.Combat.Player(); u != nil {
			return u.Pos(), true
		}
	}
	return info.Point{}, false
}

// Pulses belong to their host. A free cycle falls back to its creation
// position. Queries and hit probes must agree on the same anchor.
func (x *livingObject) sourcePosition() (info.Point, bool) {
	if x == nil {
		return info.Point{}, false
	}
	for x.cycle != nil && x.parent != nil {
		x = x.parent
	}
	if x.field != nil {
		return x.field.pos, true
	}
	return x.pos, true
}
func (p *endpoint) center(s *Objects) (info.Point, info.Point, bool) {
	c := p.bus.c
	var origin info.Point
	dir := info.Point{Y: 1}
	var base info.Target
	if c.Combat != nil {
		base = c.Combat.Player()
	}
	if base != nil {
		dir = base.Direction()
		if dir.MagnitudeSquared() == 0 {
			dir = info.Point{Y: 1}
		} else {
			dir = dir.Normalize()
		}
	}
	switch s.Origin {
	case "object", "towardObject":
		if p.ability == nil {
			return origin, dir, false
		}
		var ok bool
		origin, ok = p.ability.contextObject.sourcePosition()
		if !ok {
			return origin, dir, false
		}
		if s.Origin == "towardObject" {
			if base == nil {
				return origin, dir, false
			}
			dir = info.CalcDirection(base.Pos(), origin)
			origin = base.Pos()
		}
	case "impact":
		if p.msg == nil || !p.msg.hasImpact {
			return origin, dir, false
		}
		origin = p.msg.impact
	case "origin":
		if p.msg == nil {
			return origin, dir, false
		}
		origin = p.msg.pos
	case "fixed":
		dir = info.Point{Y: 1}
	case "primary":
		t := c.Combat.PrimaryTarget()
		if t == nil {
			return origin, dir, false
		}
		origin = t.Pos()
	case "current":
		var ok bool
		origin, ok = p.position(p.item)
		if !ok {
			return origin, dir, false
		}
	case "victim":
		if p.msg == nil {
			return origin, dir, false
		}
		var ok bool
		origin, ok = p.position(p.msg.target)
		if !ok {
			return origin, dir, false
		}
	default:
		if base == nil {
			return origin, dir, false
		}
		origin = base.Pos()
	}
	if a := s.Area; a != nil {
		origin = origin.Add(info.Point{X: a.OffsetX, Y: a.OffsetY}.Rotate(dir))
	}
	return origin, dir, true
}
func inside(a *HitArea, delta, dir info.Point) bool {
	dir = a.facing(dir)
	const eps = 1e-9
	if a.Shape == "box" {
		z := delta.Dot(dir)
		return z >= -eps && z <= a.Length+eps && math.Abs(delta.Cross(dir)) <= a.Width/2+eps
	}
	if delta.MagnitudeSquared() > a.Width*a.Width+eps {
		return false
	}
	return a.Shape != "fan" || delta.MagnitudeSquared() == 0 || delta.Dot(dir)+eps >= math.Cos(a.Angle*math.Pi/360)*delta.Magnitude()
}

// Enemy and active actor selectors share the strike intersection test. A
// position-only object and old plans keep the original point test.
func filterVolume(a *HitArea, origin, dir info.Point) func(info.Shape) bool {
	dir = a.facing(dir)
	if a.Shape == "box" {
		r := info.NewRectangle(origin, a.Width, a.Length, dir)
		return func(t info.Shape) bool { return t.IntersectRectangle(*r) }
	}
	angle := 0.
	if a.Shape == "fan" {
		angle = a.Angle
	}
	circle := info.NewCircle(origin, a.Width, dir, angle)
	return func(t info.Shape) bool { return t.IntersectCircle(*circle) }
}

// Actor IDs are exact tokens. Multiple IDs form an editable allow list.
func matchesActor(ids, key string) bool {
	if ids == key {
		return true
	}
	for item := range strings.SplitSeq(ids, ",") {
		if strings.TrimSpace(item) == key {
			return true
		}
	}
	return false
}

func (p *endpoint) selectObjects(s *Objects) []object {
	if p == nil || s == nil {
		return nil
	}
	if s.Group == "scan" {
		return p.scanObjects(s)
	}
	if s.Group == "gate" {
		return p.selectGate(s)
	}
	if len(s.Inputs) > 0 {
		v := sampledInputs{p: p, node: s.Node, inputs: s.Inputs}
		q := *s
		q.Index = v.integer("index", s.Index+1, 1, 4) - 1
		q.Limit = v.integer("limit", s.Limit, 0, 128)
		q.Overlap = v.flag("overlap", s.Overlap)
		if v.bad {
			return nil
		}
		s = &q
	}
	if s.Area != nil && len(s.Area.Inputs) > 0 {
		a, valid := p.sampleArea(*s.Area)
		if !valid {
			return nil
		}
		copy := *s
		copy.Area = &a
		s = &copy
	}
	c := p.bus.c
	values := make([]object, 0, 4)
	add := func(q object) {
		if !q.empty() && !member(values, q) {
			values = append(values, q)
		}
	}
	switch s.Group {
	case "team", "others":
		for _, h := range c.Player.Chars() {
			if s.Group == "team" || h != p.owner {
				add(object{h: h})
			}
		}
	case "self", "recipient":
		add(object{h: p.owner})
	case "member":
		add(p.bus.actor(s.Index))
	case "next", "previous":
		if count := len(c.Player.Chars()); count > 0 {
			offset := 1
			if s.Group == "previous" {
				offset = count - 1
			}
			add(p.bus.actor((p.owner.Index() + offset) % count))
		}
	case "active":
		add(p.bus.actor(c.Player.Active()))
	case "current":
		add(p.item)
	case "source", "target", "publisher", "owner":
		if m := p.msg; m != nil {
			if s.Group == "source" {
				add(m.source)
			} else if s.Group == "target" {
				add(m.target)
			} else if s.Group == "owner" {
				add(m.owner)
			} else {
				add(m.publisher())
			}
		} else if o := p.program(); o != nil && o.hook != nil && s.Group == "target" {
			add(object{t: o.hook.target})
		}
	case "gadgets", "enemyGadgets":
		for _, t := range c.Combat.Gadgets() {
			if t != nil && t.IsAlive() && (s.Group == "gadgets" || t.GadgetTyp().TargetableByAbilities()) {
				add(object{t: t})
			}
		}
	case "auraCarriers":
		// Query physical bodies, not the character's innate element. All
		// available elements and their priority remain up to the graph.
		carrier := func(t info.Target) {
			if _, ok := t.(info.TargetWithAura); ok {
				add(object{t: t})
			}
		}
		for _, t := range c.Combat.Enemies() {
			carrier(t)
		}
		for _, t := range c.Combat.Gadgets() {
			carrier(t)
		}
		carrier(c.Combat.Player())
	case "constructs":
		values = p.bus.structures()
	case "shards", "readyShards":
		for _, t := range c.Combat.Gadgets() {
			if shard, ok := t.(*crystallize.Shard); ok && shard.IsAlive() && (s.Group == "shards" || shard.Ready()) {
				add(object{t: t})
			}
		}
	case "vortices", "wanderingVortices":
		kind := info.GadgetTypStellarVortex
		if s.Group == "wanderingVortices" {
			kind = info.GadgetTypWanderingVortex
		}
		for _, t := range c.Combat.Gadgets() {
			if t != nil && t.IsAlive() && t.GadgetTyp() == kind {
				add(object{t: t})
			}
		}
	case "cores", "convertedCores", "ownCores", "bloomCores", "bountifulCores":
		for _, t := range c.Combat.Gadgets() {
			if t != nil && coreMatches(t, s.Group, p.owner) {
				add(object{t: t})
			}
		}
	case "primary":
		if t := c.Combat.PrimaryTarget(); t != nil {
			add(object{t: t})
		}
	case "travelContacts":
		if o := p.program(); o != nil && o.impact != nil && o.impact.path != nil {
			for _, t := range o.impact.path.Contacts {
				if t.IsAlive() {
					add(object{t: t})
				}
			}
		}
	case "enemies", "undefeated":
		for _, t := range c.Combat.Enemies() {
			if t != nil && (s.Group == "enemies" || info.Undefeated(t)) {
				add(object{t: t})
			}
		}
	case "zone":
		if o := p.program(); o != nil {
			if x := o.lookupObject(s.Ref); x.alive() && x.field != nil {
				for _, m := range x.field.members {
					if m.present {
						add(m.q)
					}
				}
			}
		}
	case "snapshot":
		for _, q := range p.sets[s.Ref] {
			add(q)
		}
	case "filter":
		values = p.selectObjects(s.Left)
	case "union", "intersect", "except":
		left, right := p.selectObjects(s.Left), p.selectObjects(s.Right)
		for _, q := range left {
			if s.Group == "union" || (s.Group == "intersect") == member(right, q) {
				add(q)
			}
		}
		if s.Group == "union" {
			for _, q := range right {
				add(q)
			}
		}
	}
	if len(values) == 0 {
		return values
	}
	origin, dir, ok := p.center(s)
	var overlaps func(info.Shape) bool
	if ok && s.Overlap && s.Area != nil {
		overlaps = filterVolume(s.Area, origin, dir)
	}
	selected := values[:0]
	for _, v := range values {
		if !p.bus.currentTarget(v) {
			if c.Trace != nil {
				p.watchSet(s, v, "对象失效")
			}
			continue
		}
		if s.Actor != "" && (v.h == nil || !matchesActor(s.Actor, v.h.Base.Key.String())) {
			if c.Trace != nil {
				p.watchSet(s, v, "角色不匹配")
			}
			continue
		}
		if s.WithStatus != "" || s.WithoutStatus != "" {
			has := func(key string) bool {
				if v.h != nil {
					return v.h.StatusIsActive(key)
				}
				t, ok := v.t.(info.Enemy)
				return ok && t.StatusIsActive(key)
			}
			if s.WithStatus != "" && !has(s.WithStatus) {
				if c.Trace != nil {
					p.watchSet(s, v, "缺少所需状态 "+s.WithStatus)
				}
				continue
			}
			if s.WithoutStatus != "" && has(s.WithoutStatus) {
				if c.Trace != nil {
					p.watchSet(s, v, "排除已有状态 "+s.WithoutStatus)
				}
				continue
			}
		}
		if s.Tag != "" && (v.t == nil || v.t.GetTag(s.Tag) == 0) {
			if c.Trace != nil {
				p.watchSet(s, v, "缺少标签")
			}
			continue
		}
		if s.Element != "" && s.Element != "any" {
			el := abilityElement(s.Element)
			if v.h != nil {
				if v.h.Base.Element != el {
					if c.Trace != nil {
						p.watchSet(s, v, "角色元素不匹配")
					}
					continue
				}
			} else if t, ok := v.t.(info.TargetWithAura); !ok || !t.AuraContains(el) {
				if c.Trace != nil {
					p.watchSet(s, v, "未附着所需元素")
				}
				continue
			}
		}
		if s.Area != nil {
			pos, found := p.position(v)
			hit := ok && found && inside(s.Area, pos.Sub(origin), dir)
			if overlaps != nil && found {
				body := v.t
				if v.h != nil && v.h.Index() == c.Player.Active() {
					body = c.Combat.Player()
				}
				if body != nil && body.Shape() != nil {
					hit = overlaps(body.Shape())
				}
			}
			if !hit {
				if c.Trace != nil {
					p.watchSet(s, v, "超出范围")
				}
				continue
			}
		}
		selected = append(selected, v)
	}
	if s.Area != nil && s.Area.Limit > 0 {
		selected = p.limitByRange(selected, origin, s.Area.Limit)
	}
	if s.Order != "" {
		metric := func(q object) float64 {
			switch s.Order {
			case "distance":
				if at, ok := p.position(q); ok {
					return at.Distance(origin)
				}
				return math.Inf(1)
			case "hp":
				return -p.property(q, "currentHP", "")
			case "low":
				return p.property(q, "currentHP", "")
			case "lowRatio":
				return p.property(q, "hpRatio", "")
			case "highRatio":
				return -p.property(q, "hpRatio", "")
			case "reverse":
				return -math.Abs(q.id())
			}
			return math.Abs(q.id())
		}
		sort.SliceStable(selected, func(i, j int) bool {
			a, b := selected[i], selected[j]
			x, y := metric(a), metric(b)
			if x == y {
				return math.Abs(a.id()) < math.Abs(b.id())
			}
			return x < y
		})
	}
	if s.Limit > 0 && s.Limit < len(selected) {
		if c.Trace != nil {
			for _, v := range selected[s.Limit:] {
				p.watchSet(s, v, "超过数量上限")
			}
		}
		selected = selected[:s.Limit]
	}
	if c.Trace != nil {
		for _, v := range selected {
			p.watchSet(s, v, "")
		}
	}
	return selected
}

var regionZones = map[string]info.ZoneType{
	"mondstadt": info.ZoneMondstadt, "liyue": info.ZoneLiyue, "inazuma": info.ZoneInazuma, "sumeru": info.ZoneSumeru,
	"fontaine": info.ZoneFontaine, "natlan": info.ZoneNatlan, "nodkrai": info.ZoneNodKrai, "snezhnaya": info.ZoneSnezhnaya,
}

// Abilities of the same owner can share a member mark. Equipment instances
// use their own scope. Include the recipient for the shared expiry queue.
func (p *endpoint) memberMarkKey(target int, name string) string {
	mount := ""
	if p.gear != nil {
		mount = p.id
	}
	return fmt.Sprintf("blueprint.member.%d.%d.%d:%s:%s", p.owner.Index(), target, len(mount), mount, name)
}
func validMemberMark(name string) bool {
	return strings.TrimSpace(name) != "" && !strings.ContainsAny(name, "\r\n")
}
func enemyCountKey(owner int, name string) string {
	return fmt.Sprintf("blueprint.counter.%d.%s", owner, name)
}

func (p *endpoint) property(q object, k, stat string) float64 {
	if k == "attackElement" {
		// Object property numbers keep their native enum. Only the typed menu
		// output maps to the damage node's stable option order.
		if q.h != nil {
			for i, key := range attackElements {
				if q.h.Base.Element == abilityElement(key) {
					return float64(i)
				}
			}
		}
		return -1
	}
	if k == "constructDistance" {
		kind, ok := construct.ConstructNameToKey[stat]
		pos, located := p.position(q)
		if !ok || !located || p.bus.c.Constructs == nil {
			return -1
		}
		closest := -1.
		found, _ := p.bus.c.Constructs.ConstructsByType(kind)
		for _, unit := range found {
			if dist := pos.Distance(unit.Pos()); closest < 0 || dist < closest {
				closest = dist
			}
		}
		return closest
	}
	switch k {
	case "playerDistance":
		if c := p.bus.c; c.Combat != nil && c.Combat.Player() != nil {
			if pos, ok := p.position(q); ok {
				return pos.Distance(c.Combat.Player().Pos())
			}
		}
		return -1
	case "shardWait":
		if shard, ok := q.t.(*crystallize.Shard); ok && shard.IsAlive() && p.bus.c.F < shard.Expiry() {
			return float64(max(0, shard.EarliestPickup-p.bus.c.F))
		}
		return -1
	}
	if q.empty() {
		return 0
	}
	switch k {
	case "id":
		return q.id()
	case "alive":
		return num(p.bus.currentTarget(q))
	case "canEnter", "gateCount", "gateLeft", "gateSource":
		if q.h == nil {
			return 0
		}
		status := p.bus.c.Player.EntryStatus(q.h.Index())
		switch k {
		case "canEnter":
			return num(status.Count == 0)
		case "gateCount":
			return float64(status.Count)
		case "gateLeft":
			return float64(status.Left)
		default:
			return float64(status.Source + 1)
		}
	case "characterKey":
		return num(q.h != nil && stat != "" && (q.h.Base.Key.String() == stat || q.h.EffectKey().String() == stat))
	case "region":
		zone, ok := regionZones[stat]
		if !ok || q.h == nil {
			return 0
		}
		z := q.h.CharZone
		return num(z == zone || z == info.ZoneNodKraiZibai && (zone == info.ZoneLiyue || zone == info.ZoneNodKrai))
	case "isActive":
		return num(q.h != nil && p.bus.c.Player.Active() == q.h.Index())
	case "isSelf":
		return num(q.h == p.owner)
	case "isEnemy":
		return num(q.t != nil)
	case "isConstruct":
		return num(q.u != nil)
	case "constructUnits":
		if q.u != nil {
			return float64(q.u.unit.Count())
		}
		return 0
	case "constructKind":
		if q.u != nil {
			kind, ok := construct.ConstructNameToKey[stat]
			return num(ok && q.u.unit.Type() == kind)
		}
		return 0
	case "hitRadius":
		t := q.t
		if q.h != nil && q.h.Index() == p.bus.c.Player.Active() && p.bus.c.Combat != nil {
			t = p.bus.c.Combat.Player()
		}
		if t != nil {
			if circle, ok := t.Shape().(*info.Circle); ok {
				return circle.Radius()
			}
		}
		return 0
	case "dx", "dy":
		if q.u != nil {
			if k == "dx" {
				return q.u.unit.Direction().X
			}
			return q.u.unit.Direction().Y
		}
		t := q.t
		if t == nil && q.h != nil && q.h.Index() == p.bus.c.Player.Active() {
			t = p.bus.c.Combat.Player()
		}
		if t == nil {
			return 0
		}
		if k == "dx" {
			return t.Direction().X
		}
		return t.Direction().Y
	case "vortexWeight":
		return float64(combat.VortexWeight(q.t))
	case "pullWeight":
		return float64(combat.PullWeight(q.t))
	case "x", "y":
		pos, ok := p.position(q)
		if !ok {
			return 0
		}
		if k == "x" {
			return pos.X
		}
		return pos.Y
	}
	if q.t != nil {
		if k == "enemyCount" && stat != "" && p.owner != nil {
			return float64(q.t.GetTag(enemyCountKey(p.owner.Index(), stat)))
		}
		if (k == "gameStatus" || k == "gameStatusLeft") && stat != "" {
			if t, ok := q.t.(info.Enemy); ok {
				if k == "gameStatusLeft" {
					return float64(max(0, t.StatusExpiry(stat)-p.bus.c.F))
				}
				return num(t.StatusIsActive(stat))
			}
		}
		if k == "aura" || k == "frozen" {
			if t, ok := q.t.(info.TargetWithAura); ok {
				if k == "frozen" {
					return num(t.AuraContains(attributes.Frozen))
				}
				return num(t.AuraContains(abilityElement(stat)))
			}
		}
		if e, ok := q.t.(*enemy.Enemy); ok {
			switch k {
			case "currentHP":
				return e.HP()
			case "burning":
				return num(e.IsBurning())
			case "slime":
				return num(e.IsSlime())
			case "healthPool":
				return num(e.HasHealthPool())
			case "maxHP":
				return e.MaxHP()
			case "hpRatio":
				if e.MaxHP() > 0 {
					return e.HP() / e.MaxHP()
				}
				// Timed practice targets have no health pool. They never cross
				// a low-health threshold just because the counter is absent.
				return 1
			case "petrifyLeft":
				return float64(e.PetrifyRemaining())
			case "enemyAtkMultiplier":
				return e.EnemyATKMultiplier()
			case "resist":
				return e.GraphResistance(abilityElement(stat))
			}
		}
		return 0
	}
	h := q.h
	if h == nil {
		return 0
	}
	switch k {
	case "resist":
		if key := attributes.ResistanceStat(abilityElement(stat)); key != attributes.NoStat {
			return h.Stat(key)
		}
		return 0
	case "aura":
		return num(selfUnits(p.bus.c.Combat.Player(), h.Index(), stat) > 0)
	case "currentHP":
		return h.CurrentHP()
	case "hpDebt":
		return h.CurrentHPDebt()
	case "maxHP":
		return h.MaxHP()
	case "hpRatio":
		return h.CurrentHPRatio()
	case "energy":
		return h.Energy
	case "maxEnergy":
		return h.EnergyMax
	case "stamina":
		return p.bus.c.Player.Stam
	case "level":
		return float64(h.Base.Level)
	case "rarity":
		return float64(h.Base.Rarity)
	case "asc":
		return float64(h.Base.Ascension)
	case "cons":
		return float64(h.Base.Cons)
	case "element":
		return float64(h.Base.Element)
	case "sameElement":
		return num(p.owner != nil && h.Base.Element == p.owner.Base.Element)
	case "moonsign":
		return float64(h.Moonsign)
	case "partyTrait":
		return num(h.BlueprintTraits[stat])
	case "hexerei":
		return num(h.IsHexerei)
	case "weapon":
		return float64(h.Weapon.Class)
	case "weaponLevel":
		return float64(h.Weapon.Level)
	case "refine":
		return float64(h.Weapon.Refine)
	case "normal":
		return float64(h.TalentLvlAttack())
	case "skill":
		return float64(h.TalentLvlSkill())
	case "burst":
		return float64(h.TalentLvlBurst())
	case "skillCD":
		return float64(h.Cooldown(action.ActionSkill))
	case "burstCD":
		return float64(h.Cooldown(action.ActionBurst))
	case "burstCharges":
		return float64(h.Charges(action.ActionBurst))
	case "charges":
		return float64(h.Charges(action.ActionSkill))
	case "atk":
		return h.TotalAtk()
	case "baseAtk":
		return h.NonExtraStat(attributes.BaseATK)
	case "def":
		return h.TotalDef(false)
	case "em":
		return h.Stat(attributes.EM)
	case "sinceEntry":
		return float64(p.bus.c.Player.FramesSinceEntry(h.Index()))
	case "hasWeaponParam", "weaponParam":
		v, ok := h.Weapon.Params[stat]
		if k == "hasWeaponParam" {
			return num(ok)
		}
		return float64(v)
	case "poiseFactor":
		return p.bus.c.Player.PoiseFactor(h.Index())
	case "poiseLeft":
		return p.bus.c.Player.PoiseLeft(h.Index())
	case "maxPoise":
		return p.bus.c.Player.MaxPoise(h.Index())
	case "motionState":
		if p.bus.c.Player.Active() != h.Index() {
			return -1
		}
		return float64(p.bus.c.Player.CurrentState())
	case "motionFrames":
		if p.bus.c.Player.Active() != h.Index() {
			return -1
		}
		return float64(max(0, p.bus.c.F-p.bus.c.Player.CurrentStateStart()))
	case "normalCursor":
		return float64(h.NormalCounter)
	case "supportA":
		return float64(h.AnimationStartDelay(info.AnimationXingqiuN0StartDelay))
	case "supportB":
		return float64(h.AnimationStartDelay(info.AnimationYelanN0StartDelay))
	case "supportOnce":
		return num(p.bus.c.Player.Active() == h.Index() && p.bus.c.Player.SupportOnce())
	case "normalState":
		return num(p.bus.c.Player.Active() == h.Index() && p.bus.c.Player.CurrentState() == action.NormalAttackState)
	case "hasArkhe":
		return num(h.HasArkhe)
	case "shielded":
		return num(p.bus.c.Player.Shields.CharacterIsShielded(h.Index(), p.bus.c.Player.Active()))
	case "crystalLeft":
		if sh := p.bus.c.Player.Shields.Get(shield.Crystallize); sh != nil {
			return float64(max(0, sh.Expiry()-p.bus.c.F))
		}
		return 0
	case "memberMark", "memberMarkLeft":
		if p.owner == nil || !validMemberMark(stat) {
			return 0
		}
		key := p.memberMarkKey(h.Index(), stat)
		if k == "memberMark" {
			return num(h.StatusIsActive(key))
		}
		return float64(max(0, h.StatusDuration(key)))
	case "gameStatusLeft":
		return float64(h.StatusDuration(stat))
	case "jumpAssist":
		return num(p.bus.c.Player.CanHighJump(h, p.bus.c.Status))
	case "gameStatus":
		if stat == player.XianyunAirborneBuff {
			return num(player.HasHighJump(h))
		}
		return num(stat != "" && h.StatusIsActive(stat))
	case "nightPoints", "nightLimit":
		return readNightsoul(h, k)
	case "nightsoul":
		return num(h.StatusIsActive(nightsoul.NightsoulBlessingStatus))
	case "stat", "base", "nonExtra":
		key := statFor(stat)
		if key >= 0 && int(key) < len(h.BaseStats) {
			if k == "base" {
				return h.BaseStats[key]
			}
			if k == "nonExtra" {
				return h.NonExtraStat(key)
			}
			return h.Stat(key)
		}
	}
	return 0
}
func reduce(values []float64, mode string, at float64) float64 {
	if mode == "distinct" {
		seen := map[float64]struct{}{}
		for _, v := range values {
			seen[v] = struct{}{}
		}
		return float64(len(seen))
	}
	if mode == "count" {
		return float64(len(values))
	}
	if len(values) == 0 {
		return 0
	}
	if mode == "item" || mode == "index" {
		if at < 0 || at >= float64(len(values)) {
			return 0
		}
		return values[int(at)]
	}
	if mode == "curve" {
		f := min(1, max(0, at)) * float64(len(values)-1)
		i := int(f)
		return values[i] + (values[min(i+1, len(values)-1)]-values[i])*(f-float64(i))
	}
	v := values[0]
	for _, x := range values[1:] {
		switch mode {
		case "min":
			v = min(v, x)
		case "max":
			v = max(v, x)
		default:
			v += x
		}
	}
	if mode == "mean" {
		v /= float64(len(values))
	}
	return v
}

// Receivers share the author's endpoint (parameters, state, and events).
// Keep the modified object distinct from the event listener and loop cursor.
// Restore it even when a derived stat requests another modifier recursively.
func (p *endpoint) selectingEffect(q object) func() {
	if p == nil || p.effectTarget == q {
		return func() {}
	}
	prev := p.effectTarget
	p.effectTarget = q
	return func() { p.effectTarget = prev }
}
func (p *endpoint) read(v *Source) float64 {
	if p == nil || v == nil {
		return 0
	}
	at := float64(v.Index)
	if v.At != nil {
		at = p.eval(*v.At)
	}
	switch v.Op {
	case "sampleFacing":
		return p.readView(at, v.Field)
	case "viewEnabled":
		sight := p.bus.c.Sight
		switch v.Field {
		case "mark":
			return num(sight != nil && sight.Mark != "")
		case "volley", "load":
			return num(sight != nil && sight.Volley)
		}
		return 1
	case "loopIndex":
		for item := p.loop; item != nil; item = item.parent {
			if item.id == v.Ref {
				return float64(item.index)
			}
		}
		return 0
	case "entryRef":
		if p.gate != nil && p.gate.slot.key == v.Ref {
			return float64(p.gate.instance)
		}
		return 0
	case "sampleY":
		return p.values["y."+v.Ref]
	case "sample":
		return p.values[v.Ref]
	case "ordinal":
		return p.values["n."+v.Ref]
	case "publishID":
		return p.values["event."+v.Ref]
	case "sampleID":
		return float64(p.bus.c.Seed & ((1 << 53) - 1))
	case "subscription":
		if s := p.subscriptions[v.Ref]; s != nil {
			return num(s.valid())
		}
	case "index":
		return float64(p.index)
	case "list":
		return reduce(v.Table, v.Field, at)
	case "read":
		if v.Field == "isStat" {
			k := statFor(v.Stat)
			if k >= 0 && p.access(v.Access, "attribute", false, 0) == float64(k)+1 {
				return 1
			}
			return 0
		}
		return p.access(v.Access, v.Field, false, 0)
	case "granted":
		return p.granted(v)
	case "contains":
		return num(member(p.selectObjects(v.Set), p.bus.object(at)) && at != 0)
	case "event":
		if v.Field == "effectTarget" {
			return p.effectTarget.id()
		}
		if v.Field == "recipient" {
			return object{h: p.owner}.id()
		}
		if v.Field == "current" {
			return p.item.id()
		}
		m := p.msg
		if m == nil {
			return 0
		}
		switch v.Field {
		case "event":
			return float64(m.id)
		case "parent":
			return float64(m.parent)
		case "frame":
			return float64(m.frame)
		case "cast":
			return float64(m.cast)
		case "target":
			return m.target.id()
		case "publisher":
			return m.publisher().id()
		case "owner":
			return m.owner.id()
		case "source":
			return m.source.id()
		case "skillType":
			if m.attack != nil {
				return float64(m.attack.Info.AttackTag)
			}
		case "element":
			if m.attack != nil {
				return float64(m.attack.Info.Element)
			}
		case "damageSource":
			if m.attack != nil {
				return float64(m.attack.Info.DamageSrc)
			}
		case "key":
			return num(m.key == v.Ref)
		case "isElement":
			return num(m.attack != nil && m.attack.Info.Element.String() == v.Ref)
		case "weakPoint":
			return num(m.attack != nil && m.attack.Info.HitWeakPoint)
		case "travelFrames":
			if m.attack != nil {
				return float64(max(0, m.frame-m.attack.Snapshot.SourceFrame))
			}
		case "heldSkill":
			return num(m.attack != nil && m.attack.Info.AttackTag == attacks.AttackTagElementalArtHold)
		case "tag":
			return num(m.attack != nil && acceptsTag(v.Ref, m.attack.Info))
		default:
			// Ordinary predicates use Ref as the expected tag, element or key.
			// Only payload ports on a swap node refer to the issuing node.
			if strings.HasPrefix(v.Field, "field.") && v.Ref != "" && (m.node != v.Ref || !strings.HasPrefix(m.name, "swap.")) {
				return 0
			}
			return m.args[strings.TrimPrefix(v.Field, "field.")]
		}
	case "field":
		return p.property(p.bus.object(at), v.Field, v.Stat)
	default:
		set := p.selectObjects(v.Set)
		if v.Op == "count" {
			return float64(len(set))
		}
		values := make([]float64, 0, len(set))
		for _, q := range set {
			values = append(values, p.property(q, v.Field, v.Stat))
		}
		return reduce(values, v.Op, at)
	}
	return 0
}
