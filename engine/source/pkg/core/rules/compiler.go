package rules

import (
	"fmt"
)

type compiler struct {
	program *Program
	nodes   map[string]Node
	group   map[string]string
	groups  map[string]Group
	index   map[string]int
	probes  map[string]string
	path    []string
	heights []int
}

func (p *Program) infer(n Node, args []Unit) (Unit, error) {
	arity := 2
	switch n.Op {
	case "input", "const", "attr", "port", "present", "count":
		arity = 0
	case "call", "not", "abs", "neg", "onePlus", "minusOne", "scalar", "factor", "ratio", "amount", "floor", "ceil", "round":
		arity = 1
	case "select", "clamp":
		arity = 3
	case "add", "sub", "mul", "div", "min", "max", "eq", "lt", "le", "gt", "ge", "and", "or":
	default:
		return "", fmt.Errorf("只读公式禁止操作 %q", n.Op)
	}
	if len(args) != arity {
		return "", fmt.Errorf("需要 %d 个输入，实际 %d 个", arity, len(args))
	}
	var a, b Unit
	if arity > 0 {
		a = args[0]
	}
	if arity > 1 {
		b = args[1]
	}
	switch n.Op {
	case "input":
		if u, ok := p.inputs[n.Ref]; ok {
			return u, nil
		}
		return "", fmt.Errorf("上下文没有字段 %s，禁止反读结算结果", n.Ref)
	case "const":
		if !n.Unit.valid() || !n.Unit.accepts(n.Value) {
			return "", fmt.Errorf("常量或单位无效")
		}
		return n.Unit, nil
	case "attr":
		if x, ok := p.attrs[n.Ref]; ok {
			return x.Unit, nil
		}
		return "", fmt.Errorf("找不到属性 %s", n.Ref)
	case "port", "present", "count":
		v, ok := p.ports[n.Ref]
		if !ok {
			return "", fmt.Errorf("找不到修正端口 %s", n.Ref)
		}
		if !v.IsDirect() {
			return "", fmt.Errorf("普通直伤不能读取步骤 %s 的端口 %s", v.Step, n.Ref)
		}
		if n.Op == "present" {
			return Boolean, nil
		}
		if n.Op == "count" {
			return Number, nil
		}
		return v.Output(), nil
	case "call":
		return a, nil
	case "select":
		if a == Boolean && b == args[2] {
			return b, nil
		}
	case "clamp":
		if a == b && a == args[2] && a != Boolean {
			return a, nil
		}
	case "not":
		if a == Boolean {
			return Boolean, nil
		}
	case "and", "or":
		if a == Boolean && b == Boolean {
			return Boolean, nil
		}
	case "eq":
		if a == b {
			return Boolean, nil
		}
	case "lt", "le", "gt", "ge":
		if a != Boolean && a == b {
			return Boolean, nil
		}
	case "add", "sub", "min", "max":
		if a != Boolean && a == b {
			return a, nil
		}
	case "mul":
		if a == Number && b != Boolean {
			return b, nil
		}
		if b == Number && a != Boolean {
			return a, nil
		}
		if a == Factor && (b == Factor || b == Amount || b == Percent) {
			return b, nil
		}
		if b == Factor && (a == Percent || a == Amount) {
			return a, nil
		}
	case "div":
		if a == b && a != Boolean {
			return Number, nil
		}
		if (b == Factor || b == Number) && a != Boolean {
			return a, nil
		}
	case "onePlus":
		if a == Percent {
			return Factor, nil
		}
	case "minusOne":
		if a == Factor {
			return Percent, nil
		}
	case "scalar":
		if a != Boolean {
			return Number, nil
		}
	case "factor":
		if a == Number {
			return Factor, nil
		}
	case "amount":
		if a == Number {
			return Amount, nil
		}
	case "ratio":
		if a == Number {
			return Percent, nil
		}
	case "abs", "neg", "floor", "ceil", "round":
		if a != Boolean {
			return a, nil
		}
	}
	return "", fmt.Errorf("输入单位 %v 不能用于 %s，请显式换算比例、倍率或数值", args, n.Op)
}
