package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Wire menus use append-only indices. No object name or source character is
// consulted when registering a construct. The slot is scoped to the actor and mount.
var constructKinds = []string{"lunar_crystallize", "ningguang", "zhongli", "traveler_skill", "traveler_burst", "albedo", "itto", "custom", "kachina"}

type constructLink struct {
	owner          *livingObject
	kind           construct.GeoConstructType
	pos, direction info.Point
	count          int
	limited        bool
}

func (c *constructLink) Key() int                         { return -16777216 - c.owner.instance }
func (c *constructLink) Type() construct.GeoConstructType { return c.kind }
func (c *constructLink) Count() int                       { return c.count }
func (c *constructLink) IsLimited() bool                  { return c.limited }
func (c *constructLink) Pos() info.Point                  { return c.pos }
func (c *constructLink) Direction() info.Point            { return c.direction }
func (c *constructLink) Expiry() int                      { return c.owner.until }
func (c *constructLink) OnDestruct() {
	x := c.owner
	if x.construct != c {
		return
	}
	x.construct = nil
	why := "replaced"
	if x.graph.c.F >= x.until {
		why = "expired"
	}
	x.close(why)
}

func validateLink(a CharAction) error {
	if a.Node == "" || !objectKey(a.Key) || a.Delay != 0 {
		return fmt.Errorf("需要有效对象槽与节点编号")
	}
	inputs := map[string]strikeBound{"instance": {0, 2147483647, true}}
	switch a.Type {
	case "relocateHost":
		if a.Op != "" {
			return fmt.Errorf("移动召唤物不需要另选来源")
		}
		inputs["absolute"] = strikeBound{0, 1, true}
		inputs["offsetX"] = strikeBound{-120, 120, false}
		inputs["offsetY"] = strikeBound{-120, 120, false}
	case "storePanel":
		if a.Op == "" {
			return fmt.Errorf("选择要写入的已保存面板")
		}
	case "loadPanel":
		if a.Op != "" {
			return fmt.Errorf("读取面板无需另选来源")
		}
	case "registerConstruct":
		if !contains(constructKinds, a.Op) {
			return fmt.Errorf("岩造物类型无效")
		}
		inputs["kind"] = strikeBound{0, float64(len(constructKinds) - 1), true}
		inputs["count"] = strikeBound{1, 32, true}
		inputs["limited"] = strikeBound{0, 1, true}
		inputs["refresh"] = strikeBound{0, 1, true}
		inputs["offsetX"] = strikeBound{-120, 120, false}
		inputs["offsetY"] = strikeBound{-120, 120, false}
	}
	return checkStrikeInputs(a.Inputs, inputs)
}

func (o *abilityOverride) linkObject(a CharAction, src int) {
	x := o.currentObject(a.Key)
	v := sampledInputs{p: o.port, node: a.Node, inputs: a.Inputs}
	id := v.integer("instance", 0, 0, 2147483647)
	if v.bad {
		return
	}
	if !x.alive() || a.Inputs.has("instance") && x.instance != id ||
		o.contextObject != nil && o.contextObject.slot == x.slot && o.contextObject != x {
		o.actions(a.Else, src)
		return
	}
	switch a.Type {
	case "relocateHost":
		// Retain the instance, its remaining lifetime, orders, parent clocks and
		// construct registration. A borrowed pickup is never ours to relocate.
		if x.finishing() || x.field != nil || x.cycle != nil || x.releaseGate != nil || x.group != "" || x.borrowedPickup() {
			o.actions(a.Else, src)
			return
		}
		pos := info.Point{X: v.get("offsetX", 0, -120, 120, false), Y: v.get("offsetY", 0, -120, 120, false)}
		if !v.flag("absolute", false) {
			if o.c.Combat == nil || o.c.Combat.Player() == nil {
				o.actions(a.Else, src)
				return
			}
			player := o.c.Combat.Player()
			dir := player.Direction()
			if dir == (info.Point{}) {
				dir = info.DefaultDirection()
			}
			pos = info.CalcOffsetPoint(player.Pos(), pos, dir)
		}
		if v.bad {
			return
		}
		if !validBattlePoint(pos) {
			bus(o.c).fail("节点 %s 坐标超过允许范围", a.Node)
			return
		}
		x.moveTo(pos)
	case "storePanel":
		panel, exists := o.port.lookupPanel(a.Op)
		if !exists || x.finishing() {
			o.actions(a.Else, src)
			return
		}
		x.panel = &panel
	case "loadPanel":
		if x.panel == nil {
			o.actions(a.Else, src)
			return
		}
		// Retain a value copy for delayed attacks even if this execution path
		// dismisses the object or replaces the stored panel before impact.
		previous := o.port.savedPanel
		o.port.savedPanel = &savedPanel{key: a.Node, value: *x.panel, outer: previous}
		defer func() { o.port.savedPanel = previous }()
	case "registerConstruct":
		if x.construct != nil || x.finishing() || o.c.Constructs == nil {
			o.actions(a.Else, src)
			return
		}
		key := v.choice("kind", a.Op, constructKinds...)
		c := &constructLink{owner: x, kind: construct.ConstructNameToKey[key], count: v.integer("count", 1, 1, 32), limited: v.flag("limited", true)}
		offset := info.Point{X: v.get("offsetX", 0, -120, 120, false), Y: v.get("offsetY", 0, -120, 120, false)}
		refresh := v.flag("refresh", false)
		if v.bad {
			return
		}
		c.direction = info.Point{Y: 1}
		if o.c.Combat != nil && o.c.Combat.Player() != nil {
			c.direction = o.c.Combat.Player().Direction()
		}
		c.pos = info.CalcOffsetPoint(x.pos, offset, c.direction)
		x.construct = c
		if c.limited {
			o.c.Constructs.New(c, refresh)
		} else {
			o.c.Constructs.NewNoLimitCons(c, refresh)
		}
		if x.construct != c || !x.alive() {
			o.actions(a.Else, src)
			return
		}
	}
	o.actions(a.Then, src)
}
