package blueprint

import (
	_ "embed"
	"encoding/json"
	"fmt"
	"math"
	"regexp"
	"strings"
)

// The desktop embeds this exact catalog. Native publishers have reserved IDs.
//
//go:embed signals.json
var signalCatalog []byte
var nativeSignals = func() map[string]Signal {
	m := map[string]Signal{}
	if err := json.Unmarshal(signalCatalog, &m); err != nil {
		panic(err)
	}
	for k, s := range m {
		s.ID = k
		s.Version = 1
		s.Scope = "team"
		m[k] = s
	}
	return m
}()

type Field struct {
	ID, Unit string
	Optional bool
}
type Signal struct {
	ID, Name, Scope string
	Version         int
	Fields          []Field
}
type Listener struct {
	Addr                origin `json:"-"`
	Signal              Signal
	Node, Who, Tag, Key string
	Priority            int
	Temporary           bool
}
type Operation struct {
	Inputs              nodeInputs `json:"inputs,omitempty"`
	Addr                origin     `json:"-"`
	Op, Node, Ref, Mode string
	Signal              *Signal
	Values              map[string]Expr
	Targets             *Objects
	Frames              int
	Min, Max            float64
	Weights             []float64
	Access              *Binding
}
type Source struct {
	Addr                 origin `json:"-"`
	Op, Ref, Field, Stat string
	Set                  *Objects
	Access               *Binding
	Index                int
	Table                []float64
	At                   *Expr
}
type Objects struct {
	View                                      *viewRequest `json:"view,omitempty"`
	Overlap                                   bool         `json:"overlap,omitempty"`
	WithStatus                                string       `json:"withStatus,omitempty"`
	WithoutStatus                             string       `json:"withoutStatus,omitempty"`
	Node                                      string       `json:"node,omitempty"`
	Inputs                                    nodeInputs   `json:"inputs,omitempty"`
	Addr                                      origin       `json:"-"`
	Group, Element, Tag, Order, Origin, Actor string
	Index, Limit                              int
	Area                                      *HitArea
	Ref                                       string
	Left, Right                               *Objects
}

// Exports are opt-in per mount. Consumer refers to a named endpoint, never
// to the first modifier in a list that happens to share a display name.
type Export struct {
	Key, Name, Client, Unit, Slot string
	Version                       int
	Write                         bool
	Disabled                      bool `json:"disabled,omitempty"`
}
type Binding struct {
	Host, Name, Unit string
	Version          int
	Slot             string
	Pick             string `json:"pick,omitempty"`
	Index            *Expr  `json:"index,omitempty"`
}

var mountID = regexp.MustCompile("^[a-zA-Z_][a-zA-Z0-9_.-]*$")
var simpleKey = regexp.MustCompile(`^[a-zA-Z_][a-zA-Z0-9_.-]{0,95}$`)

func (s Signal) check(pub bool) error {
	if strings.HasPrefix(s.ID, "core.") {
		v, ok := nativeSignals[s.ID]
		if !ok || pub {
			return fmt.Errorf("内置事件 %q 只允许订阅有效入口", s.ID)
		}
		// An older graph may omit optional fields. A subscriber must not
		// introduce additional fields that the native publisher never sends.
		seen := make(map[string]bool, len(s.Fields))
		for _, f := range s.Fields {
			found := false
			for _, x := range v.Fields {
				if x.ID == f.ID {
					found = true
					break
				}
			}
			if !found || seen[f.ID] {
				return fmt.Errorf("内置事件 %s 的字段 %s 重复或不存在", s.ID, f.ID)
			}
			seen[f.ID] = true
		}
		return matchSignal(v, s)
	}
	if !simpleKey.MatchString(s.ID) || s.Version < 1 || len(s.Fields) > 16 || !contains([]string{"group", "owner", "team"}, s.Scope) {
		return fmt.Errorf("无效的事件编号、版本、权限或字段数 %q", s.ID)
	}
	fields := map[string]bool{}
	for _, f := range s.Fields {
		if !simpleKey.MatchString(f.ID) || fields[f.ID] || !contains([]string{"number", "boolean", "integer", "percent", "object"}, f.Unit) {
			return fmt.Errorf("事件 %s 的字段 %q 重复或类型无效", s.ID, f.ID)
		}
		fields[f.ID] = true
	}
	return nil
}
func matchSignal(a, b Signal) error {
	if a.ID != b.ID || a.Version != b.Version || a.Scope != b.Scope {
		return fmt.Errorf("事件 %s 的版本或授权不一致，请重新绑定", a.ID)
	}
	for _, pair := range [][2]Signal{{a, b}, {b, a}} {
		for _, f := range pair[0].Fields {
			found := false
			for _, g := range pair[1].Fields {
				if f.ID != g.ID {
					continue
				}
				found = true
				if f.Unit != g.Unit || f.Optional != g.Optional {
					return fmt.Errorf("事件 %s 字段 %s 的单位或必填状态不兼容", a.ID, f.ID)
				}
			}
			if !found && !f.Optional {
				return fmt.Errorf("事件 %s 缺少字段 %s", a.ID, f.ID)
			}
		}
	}
	return nil
}
func (l Listener) check() error {
	if l.Node == "" || l.Priority < -1000 || l.Priority > 1000 || !contains([]string{"", "any", "self", "active", "background", "sourceActive", "sourceBack", "other", "recipient"}, l.Who) {
		return fmt.Errorf("监听 %s 的入口、优先级或来源无效", l.Node)
	}
	return l.Signal.check(false)
}
func validExportUnit(unit string) bool {
	return contains([]string{"number", "percent", "amount", "factor", "boolean"}, unit)
}
func (b *Binding) check(depth int) error {
	if b == nil || len(b.Host) > 1300 || !mountID.MatchString(b.Host) || !simpleKey.MatchString(b.Name) || b.Version < 1 || !validExportUnit(b.Unit) {
		return fmt.Errorf("缺少有效的授权端口和挂载编号")
	}
	if !contains([]string{"", "latest", "oldest", "soonest", "index"}, b.Pick) || (b.Pick == "index") != (b.Index != nil) {
		return fmt.Errorf("公开端口 %s 的实例选择方式或序号无效", b.Name)
	}
	if b.Index != nil {
		return validateExpr(*b.Index, depth+1)
	}
	return nil
}
func (o *Operation) check() error {
	if o == nil || o.Node == "" || o.Frames < 0 || o.Frames > 36000 {
		return fmt.Errorf("动作缺少节点编号或时间无效")
	}
	if o.Targets != nil {
		if err := o.Targets.check(0); err != nil {
			return err
		}
	}
	switch o.Op {
	case "publish":
		if o.Signal == nil {
			return fmt.Errorf("未绑定事件")
		}
		if err := o.Signal.check(true); err != nil {
			return err
		}
		if !contains([]string{"", "once", "each"}, o.Mode) {
			return fmt.Errorf("无效发布方式")
		}
		n := 0
		for _, f := range o.Signal.Fields {
			x, ok := o.Values[f.ID]
			if !ok {
				if !f.Optional {
					return fmt.Errorf("发布 %s 缺少 %s", o.Signal.ID, f.ID)
				}
				continue
			}
			if err := validateExpr(x, 0); err != nil {
				return err
			}
			n++
		}
		if n != len(o.Values) {
			return fmt.Errorf("发布 %s 存在未声明字段", o.Signal.ID)
		}
	case "start", "stop":
		if o.Ref == "" || !contains([]string{"", "cast", "owner"}, o.Mode) {
			return fmt.Errorf("缺少订阅引用或归属不合法")
		}
	case "store":
		if err := o.Access.check(0); err != nil {
			return err
		}
		v, ok := o.Values["value"]
		if !ok {
			return fmt.Errorf("请连接要写入的值")
		}
		return validateExpr(v, 0)
	case "sample":
		switch o.Mode {
		case "normal", "combatNormal":
		case "combatDisk":
			if !(0 <= o.Min && o.Min <= o.Max && o.Max <= 120) {
				return fmt.Errorf("采样圆环内外半径应在 0 至 120 米内并依次递增")
			}
		case "combatShuffle":
			if math.Abs(o.Min) > 1e9 || math.Abs(o.Max) > 1e9 || o.Min > o.Max || math.Trunc(o.Min) != o.Min || math.Trunc(o.Max) != o.Max {
				return fmt.Errorf("洗牌交换序号的上下限应为±十亿内的整数，且下限不大于上限")
			}
		case "int", "real", "combatReal", "combatInt":
			if o.Min > o.Max || math.Abs(o.Min) > 1e12 || math.Abs(o.Max) > 1e12 || (o.Mode == "int" || o.Mode == "combatInt") && (math.Trunc(o.Min) != o.Min || math.Trunc(o.Max) != o.Max) {
				return fmt.Errorf("采样上下限无效")
			}
		case "weight":
			sum := 0.
			for _, x := range o.Weights {
				if x < 0 || x > 1e12 {
					return fmt.Errorf("权重无效")
				}
				sum += x
			}
			if len(o.Weights) > 256 || sum <= 0 {
				return fmt.Errorf("权重须为非负数且至少有一项大于零")
			}
		default:
			return fmt.Errorf("未知采样方式 %s", o.Mode)
		}
	case "recordHit":
		if o.Targets == nil || o.Frames < 1 || o.Mode != "" && o.Mode != "contact" && o.Mode != "execute" {
			return fmt.Errorf("记录有效命中需要目标和至少 1 帧间隔")
		}
	case "snapshot", "foreach":
		if o.Op == "snapshot" && o.Mode != "" && o.Mode != "shuffle" {
			return fmt.Errorf("无效集合快照顺序 %q", o.Mode)
		}
		if o.Targets == nil {
			return fmt.Errorf("未连接遍历集合")
		}
	default:
		return fmt.Errorf("未知共享操作 %q", o.Op)
	}
	return nil
}
func (s *Objects) check(depth int) error {
	if s == nil || depth > 10 || s.Limit < 0 || s.Limit > 128 || !contains([]string{"", "distance", "reverse", "stable", "hp", "low", "lowRatio", "highRatio"}, s.Order) {
		return fmt.Errorf("无效对象查询或超过嵌套限制")
	}
	switch s.Group {
	case "scan":
		return s.checkView(depth)
	case "gate":
		if s.Ref == "" || s.Tag != "ready" && s.Tag != "blocked" {
			return fmt.Errorf("逐目标间隔需要连接记录节点并选择冷却状态")
		}
		return s.Left.check(depth + 1)
	case "union", "intersect", "except":
		if err := s.Left.check(depth + 1); err != nil {
			return err
		}
		return s.Right.check(depth + 1)
	case "filter":
		if err := s.Left.check(depth + 1); err != nil {
			return err
		}
	case "zone":
		if !objectKey(s.Ref) {
			return fmt.Errorf("无效领域槽")
		}
	case "next", "previous", "snapshot", "team", "self", "active", "member", "source", "publisher", "owner", "recipient", "target", "current", "primary", "enemies", "travelContacts", "undefeated", "others", "gadgets", "enemyGadgets", "auraCarriers", "cores", "convertedCores", "ownCores", "bloomCores", "bountifulCores", "vortices", "wanderingVortices", "shards", "readyShards", "constructs":
	default:
		return fmt.Errorf("未知集合 %q", s.Group)
	}
	if s.Group == "member" && (s.Index < 0 || s.Index >= 4) || s.Element != "" && s.Element != "any" && actorElements[s.Element] == 0 {
		return fmt.Errorf("无效角色槽位或元素类型")
	}
	if a := s.Area; a != nil {
		if !a.validWidth() || math.Abs(a.OffsetX) > 120 || math.Abs(a.Rotation) > 360 || math.Abs(a.OffsetY) > 120 || !contains([]string{"circle", "box", "fan"}, a.Shape) || a.Shape == "box" && (a.Length <= 0 || a.Length > 120) || a.Shape == "fan" && (a.Angle <= 0 || a.Angle > 360) || !contains([]string{"", "player", "primary", "victim", "origin", "fixed", "current", "object", "impact", "towardObject"}, s.Origin) {
			return fmt.Errorf("无效查询区域")
		}
	}
	return nil
}
func (v *Source) check(depth int) error {
	if v.Field == "partyTrait" && (v.Op == "field" || v.Set != nil && v.Op != "count") && !validPartyTrait(v.Stat) {
		return fmt.Errorf("队伍特性名无效")
	}
	if (v.Field == "memberMark" || v.Field == "memberMarkLeft") && (v.Op == "field" || v.Set != nil && v.Op != "count") && !validMemberMark(v.Stat) {
		return fmt.Errorf("缺少队员标记名或包含换行")
	}
	if v.Field == "enemyCount" && (v.Op == "field" || v.Set != nil && v.Op != "count") && v.Stat == "" {
		return fmt.Errorf("缺少敌人计数编号")
	}
	if v.Field == "characterKey" && (v.Op == "field" || v.Set != nil && v.Op != "count") && v.Stat == "" {
		return fmt.Errorf("缺少角色编号")
	}
	if v.Field == "region" && (v.Op == "field" || v.Set != nil && v.Op != "count") {
		if _, ok := regionZones[v.Stat]; !ok {
			return fmt.Errorf("地区无效 %q", v.Stat)
		}
	}
	if v.Set != nil {
		if err := v.Set.check(0); err != nil {
			return err
		}
	}
	switch v.Op {
	case "sampleFacing":
		if !contains([]string{"angle", "x", "y", "dx", "dy", "valid"}, v.Field) || v.Index < 0 || v.Index > 600 {
			return fmt.Errorf("朝向字段或回看帧数无效")
		}
	case "viewEnabled":
		if !contains([]string{"mark", "volley", "load", ""}, v.Field) {
			return fmt.Errorf("未知取景开关")
		}
	case "read":
		if v.Field == "isStat" && !validStat(v.Stat) {
			return fmt.Errorf("公开效果缺少有效属性 %q", v.Stat)
		}
		return v.Access.check(depth)
	case "loopIndex", "entryRef", "contains", "event", "sample", "sampleY", "ordinal", "index", "field", "sampleID", "subscription", "publishID", "granted":
	case "count", "sum", "mean", "min", "max", "item", "distinct":
		if v.Set == nil {
			return fmt.Errorf("未连接对象集合")
		}
	case "list":
		if len(v.Table) == 0 || len(v.Table) > 256 || !contains([]string{"index", "count", "sum", "min", "max", "mean", "curve", "distinct"}, v.Field) {
			return fmt.Errorf("无效数值列表")
		}
	default:
		return fmt.Errorf("未知查询 %s", v.Op)
	}
	if v.At != nil {
		return validateExpr(*v.At, depth+1)
	}
	return nil
}
