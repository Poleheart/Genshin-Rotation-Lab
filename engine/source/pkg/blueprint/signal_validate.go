package blueprint

import (
	"fmt"
	"reflect"
	"strings"
)

// Walk typed IR once at load time, including timelines, clips, captures,
// formula trees, nested callbacks and the usually inactive constellation graphs.
func inspectIR(v reflect.Value, visit func(any) error) error {
	return walkProgram(v, nil, func(a any, _ *readScope) error { return visit(a) })
}
func walkProgram(v reflect.Value, scope *readScope, visit func(any, *readScope) error) error {
	if !v.IsValid() {
		return nil
	}
	switch v.Kind() {
	case reflect.Pointer:
		if !v.IsNil() {
			return walkProgram(v.Elem(), scope, visit)
		}
	case reflect.Struct:
		value := v.Interface()
		if err := visit(value, scope); err != nil {
			return err
		}
		step, action := value.(CharAction)
		for i := 0; i < v.NumField(); i++ {
			if v.Field(i).CanInterface() {
				child := scope
				if action {
					child = scope.child(&step, v.Type().Field(i).Name)
				}
				if _, ok := value.(StrikeCallbacks); ok && scope != nil {
					child = &readScope{node: scope.node, stage: strings.ToLower(v.Type().Field(i).Name), parent: scope.parent, panels: scope.panels}
				}
				if _, ok := value.(LaunchSpec); ok && scope != nil && scope.stage == "config" && v.Type().Field(i).Name != "Callbacks" {
					child = scope.parent
				}
				if err := walkProgram(v.Field(i), child, visit); err != nil {
					return err
				}
			}
		}
	case reflect.Slice:
		if v.Type().Elem().Kind() <= reflect.Float64 {
			return nil
		}
		for i := 0; i < v.Len(); i++ {
			if err := walkProgram(v.Index(i), scope, visit); err != nil {
				return err
			}
		}
	case reflect.Map:
		it := v.MapRange()
		for it.Next() {
			if err := walkProgram(it.Value(), scope, visit); err != nil {
				return err
			}
		}
	}
	return nil
}

type mountKey struct{ actor, id string }

func validateSignals(doc *Document) error {
	defs := map[string]Signal{}
	mounts := map[mountKey]*Spec{}
	register := func(who string, s *Spec) error {
		id := s.endpointID()
		key := mountKey{who, id}
		// Old anonymous graphs may have non-identifier display IDs. They
		// cannot export a port but are still valid standalone graphs.
		if len(id) > 1300 || !mountID.MatchString(id) {
			if s.Mount == "" && len(s.Exports) == 0 {
				return nil
			}
			return fmt.Errorf("%s 的挂载编号 %q 无效，请在节点组面板重新指定", who, id)
		}
		if mounts[key] != nil {
			return fmt.Errorf("%s 的挂载编号 %q 重复，请在节点组面板重新指定", who, id)
		}
		mounts[key] = s
		seen := map[string]bool{}
		for _, x := range s.Exports {
			if seen[x.Name] || x.Slot == "" || !simpleKey.MatchString(x.Name) || len(x.Client) > 1300 || !mountID.MatchString(x.Client) || x.Key == "" || x.Version < 1 || !validExportUnit(x.Unit) {
				return fmt.Errorf("%s 的授权 %s 不完整或重复", id, x.Name)
			}
			seen[x.Name] = true
		}
		return nil
	}
	skill := func(who, slot string, c *CharacterSpec) error {
		if c == nil {
			return nil
		}
		return register(who, &Spec{Mount: "skill." + slot, Exports: c.Exports, Character: c})
	}
	for i := range doc.Items {
		item := &doc.Items[i]
		if item.Spec.Character != nil {
			if err := skill(item.Who, item.Ability, item.Spec.Character); err != nil {
				return err
			}
		} else if err := register(item.Who, &item.Spec); err != nil {
			return err
		}
	}
	for _, a := range doc.Avatars {
		for _, slot := range a.slots() {
			if err := skill(a.ID, slot, a.Moves[slot].Graph); err != nil {
				return err
			}
		}
		for _, slot := range a.traitKeys() {
			if err := skill(a.ID, slot, a.Traits[slot]); err != nil {
				return err
			}
		}
	}
	edges := map[string][]string{}
	parents := map[string]string{}
	endpointID := 0
	check := func(actor, host string, tree any) error {
		endpointID++
		// Only an endpoint that could receive the publication may be part
		// of an unconditional cycle. Distinct mounts can reuse group topics.
		scoped := func(s Signal) string {
			switch s.Scope {
			case "group":
				return fmt.Sprintf("%s[%s/%s#%d]", s.ID, actor, host, endpointID)
			case "owner":
				return fmt.Sprintf("%s[%s]", s.ID, actor)
			}
			return s.ID
		}
		var calls []struct{ ref, node string }
		listeners := map[string]bool{}
		keys := map[string]*ClosureDef{}
		var exports []Export
		access := func(q *Binding, write bool) error {
			if err := q.check(0); err != nil {
				return err
			}
			target := mounts[mountKey{actor, q.Host}]
			if target == nil {
				return fmt.Errorf("未装备挂载 %s，检查启用状态或重新绑定", q.Host)
			}
			for _, e := range target.Exports {
				if e.Name == q.Name && e.Slot == q.Slot && e.Version == q.Version && host == e.Client && e.Unit == q.Unit && (!write || e.Write) {
					// Keep the exact interface shape during a reversible editor
					// mute. It grants no access and needs no live closure.
					if e.Disabled {
						return nil
					}
					valid := false
					_ = inspectIR(reflect.ValueOf(target), func(x any) error {
						if d, ok := x.(ClosureDef); ok && d.Key == e.Key && d.slot(q.Slot) >= 0 {
							valid = true
						}
						return nil
					})
					if !valid {
						return fmt.Errorf("端口 %s.%s 缺少效果 %s", q.Host, q.Name, q.Slot)
					}
					return nil
				}
			}
			return fmt.Errorf("端口 %s.%s 未授权给挂载 %s，检查读写权限、单位与版本", q.Host, q.Name, host)
		}
		edge := func(l *Listener, o *Operation) {
			if l != nil && !l.Temporary && (l.Who == "" || l.Who == "any") && l.Tag == "" && l.Key == "" && o != nil && o.Op == "publish" && o.Signal != nil && o.Targets == nil {
				from, to := scoped(l.Signal), scoped(*o.Signal)
				edges[from] = append(edges[from], to)
				parents[from] = l.Node + " → " + o.Node
			}
		}
		err := inspectIR(reflect.ValueOf(tree), func(value any) error {
			switch x := value.(type) {
			case Expr:
				if field, ok := strings.CutPrefix(x.Query, "object."); ok {
					if x.ObjectKind != "" && !contains([]string{"cycle", "summon", "field", "realm", "gate"}, x.ObjectKind) || !objectKey(x.Key) || !contains([]string{"hp", "maxHP", "depleted", "memory", "payload", "touchElement", "touchSource", "touchUnits", "touchBloom", "touchBurning", "touchQuicken", "objectClass", "x", "y", "distance", "interval", "actionEnd", "completed", "limit", "alive", "born", "elapsed", "remaining", "duration", "ticks", "id", "owner", "expired", "replaced", "dismissed", "members", "grants", "next", "lost", "kind"}, field) {
						return fmt.Errorf("无效的召唤物或领域读取 %q · %s", x.Key, field)
					}
				}
			case Signal:
				if prev, ok := defs[x.ID]; ok {
					if err := matchSignal(prev, x); err != nil {
						return err
					}
					for _, f := range x.Fields {
						found := false
						for _, g := range prev.Fields {
							if f.ID == g.ID {
								found = true
								break
							}
						}
						if !found {
							prev.Fields = append(prev.Fields, f)
						}
					}
					defs[x.ID] = prev
				} else {
					defs[x.ID] = x
				}
			case Spec:
				exports = x.Exports
			case CharacterSpec:
				exports = x.Exports
			case ClosureDef:
				keys[x.Key] = &x
			case Listener:
				if listeners[x.Node] {
					return fmt.Errorf("监听入口 %s 编号重复", x.Node)
				}
				listeners[x.Node] = x.Temporary
			case Rule:
				if len(x.When) == 0 {
					for _, a := range x.Do {
						if a.Type == "guard" {
							break
						}
						edge(x.Listen, a.Operation)
						for _, step := range a.Behavior {
							if len(step.When) == 0 {
								edge(x.Listen, step.Operation)
							}
						}
					}
				}
			case CharRule:
				if len(x.While) == 0 {
					for _, a := range x.Do {
						if len(a.When) == 0 {
							edge(x.Listen, a.Operation)
						}
					}
				}
			case Operation:
				if x.Op == "start" || x.Op == "stop" {
					calls = append(calls, struct{ ref, node string }{x.Ref, x.Node})
				}
				if x.Op == "store" {
					if err := access(x.Access, true); err != nil {
						return fmt.Errorf("节点 %s: %w", x.Node, err)
					}
				}
			case Source:
				if x.Op == "read" {
					if err := access(x.Access, false); err != nil {
						return err
					}
				}
			}
			return nil
		})
		if err != nil {
			return err
		}
		for _, v := range calls {
			if !listeners[v.ref] {
				return fmt.Errorf("节点 %s 引用的临时监听 %s 不存在或是自动监听", v.node, v.ref)
			}
		}
		for _, e := range exports {
			if !e.Disabled && keys[e.Key] == nil {
				return fmt.Errorf("%s 的授权端口 %s 引用了不存在的 Buff %s", host, e.Name, e.Key)
			}
		}
		return nil
	}
	for _, item := range doc.Items {
		host := item.Spec.endpointID()
		if item.Spec.Character != nil {
			host = "skill." + item.Ability
		}
		if err := check(item.Who, host, &item.Spec); err != nil {
			return fmt.Errorf("蓝图 %s: %w", item.Spec.Name, err)
		}
	}
	for _, a := range doc.Avatars {
		for k, m := range a.Moves {
			if m.Graph != nil {
				if err := check(a.ID, "skill."+k, m.Graph); err != nil {
					return fmt.Errorf("%s/%s: %w", a.Name, k, err)
				}
			}
		}
		for k, g := range a.Traits {
			if g != nil {
				if err := check(a.ID, "skill."+k, g); err != nil {
					return fmt.Errorf("%s/%s: %w", a.Name, k, err)
				}
			}
		}
	}
	visited := map[string]int{}
	var dfs func(string, []string) error
	dfs = func(k string, path []string) error {
		if visited[k] == 2 {
			return nil
		}
		if visited[k] == 1 {
			return fmt.Errorf("同帧事件循环 %s → %s（%s）", strings.Join(path, " → "), k, parents[k])
		}
		visited[k] = 1
		for _, to := range edges[k] {
			if err := dfs(to, append(path, k)); err != nil {
				return err
			}
		}
		visited[k] = 2
		return nil
	}
	for k := range edges {
		if err := dfs(k, nil); err != nil {
			return err
		}
	}
	return nil
}
