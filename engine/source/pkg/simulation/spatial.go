// RotationLab extension. AGPL-3.0-or-later.
package simulation

import (
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
)

var gadgetNames = map[info.GadgetTyp]string{
	info.GadgetTypDendroCore:                  "草原核",
	info.GadgetTypLeaLotus:                    "草灯莲",
	info.GadgetTypBogglecatBox:                "惊奇猫猫盒",
	info.GadgetTypGuoba:                       "锅巴",
	info.GadgetTypYueguiThrowing:              "月桂·抛掷型",
	info.GadgetTypYueguiJumping:               "月桂·弹跳型",
	info.GadgetTypBaronBunny:                  "兔兔伯爵",
	info.GadgetTypGrinMalkinHat:               "怪笑猫猫帽",
	info.GadgetTypSourcewaterDropletHydroTrav: "源水之滴",
	info.GadgetTypSourcewaterDropletNeuv:      "源水之滴",
	info.GadgetTypSourcewaterDropletSigewinne: "源水之滴",
	info.GadgetTypCrystallizeShard:            "结晶晶片",
	info.GadgetTypYumemiSnack:                 "美梦名点",
	info.GadgetTypPolestarField:               "极星辉域",
	info.GadgetTypStellarVortex:               "星辉风旋",
	info.GadgetTypWanderingVortex:             "流荡风旋",
	info.GadgetTypAbilityTarget:               "可选取物件",
}
var constructNames = map[construct.GeoConstructType]string{
	construct.GeoConstructNingSkill:        "璇玑屏",
	construct.GeoConstructZhongliSkill:     "岩脊",
	construct.GeoConstructTravellerSkill:   "荒星",
	construct.GeoConstructTravellerBurst:   "岩嶂",
	construct.GeoConstructAlbedoSkill:      "阳华",
	construct.GeoConstructIttoSkill:        "阿丑",
	construct.GeoConstructLunarCrystallize: "月笼",
	construct.GeoConstructCustom:           "岩元素创造物",
	construct.GeoConstructKachinaSkill:     "冲天转转",
}

// Some spatial objects have a search area larger than their collider.
// Keep that area on the same object and never inflate the collider radius.
func observeReach(v any, p *spatial.Pose, owner int) int {
	if obj, ok := v.(interface{ LabReach() (int, float64) }); ok {
		who, radius := obj.LabReach()
		if radius > 0 {
			p.Area = &spatial.Shape{Kind: "circle", X: p.X, Y: p.Y, Radius: radius}
		}
		return who
	}
	return owner
}

func (s *Simulation) observeSpace(t *spatial.Tape) {
	c := s.C
	h := c.Combat
	if v := h.Player(); v != nil {
		p := spatial.Body(v)
		if aim, age := c.Player.Aiming(); aim != nil {
			if r := aim.Reach(age); r > 0 {
				p.Area = &spatial.Shape{Kind: "fan", X: p.X, Y: p.Y, DX: p.DX, DY: p.DY, Angle: aim.Angle, Radius: r}
			}
		}
		t.Add(spatial.TargetID(v.Key()), "player", "", -1, p)
	}
	for _, v := range h.Enemies() {
		if v == nil || !v.IsAlive() {
			continue
		}
		p := spatial.Body(v)
		p.Primary = v.Key() == h.DefaultTarget
		t.AddEnemy(v, p)
	}
	// Graph-owned collision bodies also appear among the native gadgets.
	// Record their names/owners once, before generic fallback handling.
	if b, ok := c.Blueprint.(interface{ LabSpatial(*spatial.Tape) }); ok {
		b.LabSpatial(t)
	}
	for _, v := range h.Gadgets() {
		if v == nil || !v.IsAlive() {
			continue
		}
		id := spatial.TargetID(v.Key())
		if t.Seen(id) {
			continue
		}
		kind, name, owner := "gadget", gadgetNames[v.GadgetTyp()], -1
		switch v.GadgetTyp() {
		case info.GadgetTypDendroCore:
			kind = "core"
		case info.GadgetTypSourcewaterDropletHydroTrav, info.GadgetTypSourcewaterDropletNeuv, info.GadgetTypSourcewaterDropletSigewinne, info.GadgetTypCrystallizeShard, info.GadgetTypYumemiSnack:
			kind = "pickup"
		}
		if obj, ok := v.(interface{ LabGadget() (string, int) }); ok {
			name, owner = obj.LabGadget()
		}
		// Some summoned units are physical gadgets. Label their existing
		// track without changing the hitbox or adding a second object.
		if obj, ok := v.(interface{ LabSummon() (string, int) }); ok {
			kind = "summon"
			name, owner = obj.LabSummon()
		}
		p := spatial.Body(v)
		if field, ok := v.(interface{ LabFieldShape() info.Shape }); ok {
			a := spatial.Geometry(field.LabFieldShape())
			p.Area = &a
			kind = "field"
		}
		owner = observeReach(v, &p, owner)
		t.Add(id, kind, name, owner, p)
	}
	if c.Constructs != nil {
		c.Constructs.Visit(func(v construct.Construct) {
			id := t.ConstructID(v)
			if t.Seen(id) {
				return
			}
			pos, d := v.Pos(), v.Direction()
			p := spatial.Pose{X: pos.X, Y: pos.Y, DX: d.X, DY: d.Y}
			owner := observeReach(v, &p, -1)
			t.Add(id, "construct", constructNames[v.Type()], owner, p)
		})
	}
}
