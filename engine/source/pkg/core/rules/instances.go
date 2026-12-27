package rules

import (
	"fmt"
	"math"
	"strings"
)

func validWidth(w float64) bool { return finite(w) && w >= 0 && w <= 4096 }
func validPanel(p *Panel) bool {
	return p == nil || (validWidth(p.Width) && finite(p.X) && finite(p.Y) && math.Abs(p.X) <= 1e6 && math.Abs(p.Y) <= 1e6)
}

// Old edges and the primary result still use a plain node id. Both
// components are stable ids; the label and position never identify a port.
func nodeID(wire string) string { id, _, _ := strings.Cut(wire, "@"); return id }

type invocation struct {
	path   string
	caller Node
	parent *invocation
}

func (c *compiler) visit(id string, depth int) (int, error) {
	return c.visitIn(&invocation{}, id, depth)
}

func (c *compiler) visitIn(ctx *invocation, wire string, depth int) (int, error) {
	if depth > 96 {
		return -1, fmt.Errorf("引用超过 96 层，检查 %s", strings.Join(c.path, " → "))
	}
	key := ctx.path + wire
	if i, ok := c.index[key]; ok {
		if i < 0 {
			return -1, fmt.Errorf("公式循环 %s → %s", strings.Join(c.path, " → "), wire)
		}
		return i, nil
	}
	id, slot, extra := strings.Cut(wire, "@")
	n, ok := c.nodes[id]
	if !ok || extra && (slot == "" || n.Op != "call") {
		return -1, fmt.Errorf("缺少节点或输出 %q，引用路径 %s", wire, strings.Join(c.path, " → "))
	}
	if len(c.index) >= 4096 {
		return -1, fmt.Errorf("组实例展开超过 4096 个节点，检查 %s", wire)
	}
	if n.Op != "call" && (len(n.Bind)+len(n.Defaults) != 0) {
		return -1, fmt.Errorf("节点 %s 不是组调用，不能绑定参数", id)
	}
	if n.MuteUnit != "" && !n.MuteUnit.valid() {
		return -1, fmt.Errorf("节点 %s 的禁用单位无效", id)
	}
	c.path = append(c.path, wire)
	defer func() { c.path = c.path[:len(c.path)-1] }()
	c.index[key] = -1
	code := Code{ID: key, Group: c.group[id], Op: n.Op, Ref: n.Ref, Probe: n.Probe, Value: n.Value}
	if key != wire {
		code.Origin = wire
	}
	if extra {
		code.Probe = ""
		n.Unit = ""
	}

	height := 0
	dependency := func(scope *invocation, group, src string, pos int) (int, error) {
		if src == "" || c.group[nodeID(src)] != group {
			return -1, fmt.Errorf("节点 %s 输入 %d 悬空或跨组直连 %q", id, pos+1, src)
		}
		a, err := c.visitIn(scope, src, depth+1)
		if err != nil {
			return -1, err
		}
		height = max(height, 1+c.heights[a])
		if height+depth > 96 {
			return -1, fmt.Errorf("引用超过 96 层，检查 %s → %s", strings.Join(c.path, " → "), src)
		}
		return a, nil
	}
	// Candidates are the *visible* input sockets, never the implementation
	// of a called group. Only the chosen one will be read by the evaluator.
	var candidates []int
	var u Unit
	switch n.Op {
	case "param":
		if len(n.Args) != 0 || !n.Unit.valid() || !n.Unit.accepts(n.Value) {
			return -1, fmt.Errorf("组 %s 输入口 %s 的单位或默认值无效", code.Group, id)
		}
		u = n.Unit
		code.Op = "const"
		if v, ok := ctx.caller.Defaults[id]; ok {
			code.Value = v
		}
		if src := ctx.caller.Bind[id]; src != "" {
			a, err := dependency(ctx.parent, c.group[ctx.caller.ID], src, 0)
			if err != nil {
				return -1, err
			}
			if c.program.Code[a].Unit != u {
				return -1, fmt.Errorf("调用 %s · 输入口 %s 应为 %s", ctx.caller.ID, id, u)
			}
			code.Op = "call"
			code.Args = []int{a}
		}
	case "call":
		g, ok := c.groups[n.Ref]
		if !ok || len(n.Args) != 0 || c.group[nodeID(g.Output)] != g.ID {
			return -1, fmt.Errorf("调用 %s · 未找到组 %s 或组输出无效", id, n.Ref)
		}
		src := g.Output
		u = g.Result
		if extra {
			src = ""
			for _, res := range g.Results {
				if res.ID == slot {
					src = res.Source
					u = res.Unit
					break
				}
			}
			if src == "" {
				return -1, fmt.Errorf("调用 %s · 组 %s 缺少输出 %s", id, g.ID, slot)
			}
		}
		for param := range n.Defaults {
			x := c.nodes[param]
			if c.group[param] != g.ID || x.Op != "param" || !x.Unit.accepts(n.Defaults[param]) {
				return -1, fmt.Errorf("调用 %s · 输入 %s 或其默认值无效", id, param)
			}
		}
		for param := range n.Bind {
			if c.group[param] != g.ID || c.nodes[param].Op != "param" || n.Bind[param] == "" {
				return -1, fmt.Errorf("调用 %s · 缺少输入 %s 或连线悬空", id, param)
			}
		}
		// Stable declaration order keeps the compiled program deterministic.
		for _, x := range g.Nodes {
			if x.Op != "param" || n.Bind[x.ID] == "" {
				continue
			}
			a, err := dependency(ctx, code.Group, n.Bind[x.ID], len(candidates))
			if err != nil {
				return -1, err
			}
			if c.program.Code[a].Unit != x.Unit {
				return -1, fmt.Errorf("调用 %s · 输入 %s 应为 %s，实际 %s", id, x.ID, x.Unit, c.program.Code[a].Unit)
			}
			candidates = append(candidates, a)
		}
		child := &invocation{}
		if len(n.Bind)+len(n.Defaults) > 0 {
			child = &invocation{path: ctx.path + id + "/", caller: n, parent: ctx}
		}
		a, err := dependency(child, g.ID, src, 0)
		if err != nil {
			return -1, err
		}
		code.Args = []int{a}
		if c.program.Code[a].Unit != u {
			return -1, fmt.Errorf("组 %s 输出 %s 类型与声明 %s 不一致", g.ID, src, u)
		}
	default:
		units := []Unit{}
		missing := false
		for j, src := range n.Args {
			if src == "" && n.Muted {
				missing = true
				units = append(units, "")
				continue
			}
			a, err := dependency(ctx, code.Group, src, j)
			if err != nil {
				return -1, err
			}
			code.Args = append(code.Args, a)
			units = append(units, c.program.Code[a].Unit)
		}
		var err error
		if missing {
			u, err = mutedOutput(n, units)
		} else {
			u, err = c.program.infer(n, units)
		}
		if err != nil {
			return -1, fmt.Errorf("组 %s · 节点 %s（%s） · %w", code.Group, id, n.Name, err)
		}
		candidates = code.Args
	}
	if n.Unit != "" && n.Unit != u {
		return -1, fmt.Errorf("节点 %s 声明 %s，实际 %s，请显式转换", n.ID, n.Unit, u)
	}
	if n.Muted {
		code.Op = "const"
		code.Ref = ""
		code.Value = 0
		code.Args = nil
		if u == Factor {
			code.Value = 1
		}
		for _, a := range candidates {
			if c.program.Code[a].Unit == u {
				code.Op = "call"
				code.Args = []int{a}
				code.Value = 0
				break
			}
		}
	}
	if code.Probe != "" {
		prev := c.probes[code.Probe]
		if probes[code.Probe] != u || prev != "" && prev != id {
			return -1, fmt.Errorf("采样口 %s 在 %s 上重复或需要 %s，请检查单位并显式转换", code.Probe, id, probes[code.Probe])
		}
		c.probes[code.Probe] = id
	}
	code.Unit = u
	c.heights = append(c.heights, height)
	c.index[key] = len(c.program.Code)
	c.program.Code = append(c.program.Code, code)
	return c.index[key], nil
}

// Check the declarations too. A loop through a disconnected call or an
// unused group output must not become live when the editor reconnects it.
func (c *compiler) checkCalls(groups []Group) error {
	state := make(map[string]int)
	var visit func(Group, []string) error
	visit = func(g Group, path []string) error {
		switch state[g.ID] {
		case 2:
			return nil
		case 1:
			return fmt.Errorf("公式循环 %s → %s", strings.Join(path, " → "), g.ID)
		}
		state[g.ID] = 1
		for _, n := range g.Nodes {
			if n.Op != "call" {
				continue
			}
			to, ok := c.groups[n.Ref]
			if !ok {
				return fmt.Errorf("调用 %s · 未找到组 %s", n.ID, n.Ref)
			}
			if err := visit(to, append(path, g.ID+"."+n.ID)); err != nil {
				return err
			}
		}
		state[g.ID] = 2
		return nil
	}
	for _, g := range groups {
		if err := visit(g, nil); err != nil {
			return err
		}
	}
	return nil
}
