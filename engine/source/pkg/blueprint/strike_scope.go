package blueprint

import (
	"fmt"
	"strings"
)

// A callback can refer to enclosing attacks through typed wires. Its own
// inputs belong to the caller. A later task has no implicit hit context.
type readScope struct {
	node, stage string
	parent      *readScope
	panels      *panelScope
}
type panelScope struct {
	node  string
	outer *panelScope
}

func (s *readScope) hasPanel(key string) bool {
	if s == nil {
		return false
	}
	for x := s.panels; x != nil; x = x.outer {
		if x.node == key {
			return true
		}
	}
	return false
}

func (s *readScope) child(a *CharAction, field string) *readScope {
	var saved *panelScope
	if s != nil {
		saved = s.panels
	}
	if (a.Type == "captureStats" || a.Type == "loadPanel") && field == "Then" {
		var local readScope
		if s != nil {
			local = *s
		}
		local.panels = &panelScope{node: a.Node, outer: saved}
		return &local
	}
	if a.Type == "launch" && a.Launch != nil && a.Launch.Version == 2 {
		switch field {
		case "Launch":
			return &readScope{a.Node, "config", s, saved}
		case "Then":
			return &readScope{a.Node, "then", s, saved}
		}
	}
	if field == "Spawn" || (field == "Then" || field == "Else") &&
		(a.Type == "spawn" || a.Type == "wait" || a.Type == "effect" && a.Effect != nil && a.Effect.Type == "schedule") {
		// Deferred programs keep explicit panels but lose their current hit.
		if saved != nil {
			return &readScope{panels: saved}
		}
		return nil
	}
	return s
}
func (s *readScope) perTarget() bool {
	return s != nil && (s.stage == "before" || s.stage == "contact" || s.stage == "applied" || s.stage == "submitted")
}
func (s *readScope) validateRead(e Expr) error {
	key := strings.TrimPrefix(e.Query, "attack.")
	if e.ResultIndex == nil && (key == "byCast" || key == "byTarget" || key == "cursor") {
		if e.ObjectKind == "" || key == "byTarget" && !s.perTarget() {
			return fmt.Errorf("读取命中计数 %s 缺少计数编号或当前命中", e.ObjectKind)
		}
		return nil
	}
	for s != nil && e.Key != "" && s.node != e.Key {
		s = s.parent
	}
	if s == nil || s.stage == "" {
		return fmt.Errorf("读取 %s 需要对应攻击 %s 的回调", e.Query, e.Key)
	}
	indexed := e.ResultIndex != nil
	if indexed {
		if s.stage != "complete" {
			return fmt.Errorf("节点 %s 按序读取结算需要全部结算完成", s.node)
		}
		if err := validateExpr(*e.ResultIndex, 1); err != nil {
			return err
		}
		if v := literal(e.ResultIndex); v != nil && (*v < 1 || *v > 1e6 || float64(int(*v)) != *v) {
			return fmt.Errorf("节点 %s 目标序号须为从 1 开始的整数", s.node)
		}
	}
	ok := false
	switch key {
	case "exists":
		ok = indexed
	case "code":
		ok = !indexed && s.stage == "rejected"
	case "count", "total", "applications":
		ok = !indexed && s.stage == "complete"
	case "damage", "absorbed", "critical", "hpKnown", "lost":
		ok = indexed || s.stage == "contact"
	case "hit", "target", "ordinal", "valid", "attempted", "applied", "reacted", "blocked", "settled":
		ok = indexed || s.perTarget()
	case "atk", "hp", "def", "em", "cr", "cd", "elementId", "snapshot":
		ok = !indexed && s.stage != "prepare" && s.stage != "then" && s.stage != "rejected"
	case "attacker", "payload", "id", "due", "locked", "rotating", "follow", "frozen", "hasDamage", "hasTarget":
		ok = !indexed && s.stage != "rejected"
	case "stage", "frame", "owner", "cast", "parent", "generation":
		ok = !indexed
	default:
		return fmt.Errorf("未知的攻击读取字段 %s", e.Query)
	}
	if !ok {
		return fmt.Errorf("节点 %s 不能在「%s」读取 %s", s.node, stageNames[s.stage], key)
	}
	return nil
}
func literal(e *Expr) *float64 {
	if e == nil || e.Query != "" || e.Op != "" || e.Source != nil || e.Const == nil {
		return nil
	}
	return e.Const
}
