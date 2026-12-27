package rules

import "fmt"

// Ask the compiler for the legal signatures instead of maintaining a
// second unit conversion matrix in the node editor. Last column = result.
var signatures = func() map[string][][]Unit {
	result := map[string][][]Unit{}
	p := Program{}
	for arity, ops := range [][]string{
		nil,
		{"not", "abs", "neg", "onePlus", "minusOne", "scalar", "factor", "ratio", "amount", "floor", "ceil", "round"},
		{"add", "sub", "mul", "div", "min", "max", "eq", "lt", "le", "gt", "ge", "and", "or"},
		{"select", "clamp"},
	} {
		for _, op := range ops {
			var collect func([]Unit)
			collect = func(args []Unit) {
				if len(args) < arity {
					for _, u := range []Unit{Number, Amount, Percent, Factor, Boolean} {
						collect(append(args, u))
					}
					return
				}
				if out, err := p.infer(Node{Op: op}, args); err == nil {
					result[op] = append(result[op], append(append([]Unit{}, args...), out))
				}
			}
			collect(nil)
		}
	}
	return result
}()

func mutedOutput(n Node, args []Unit) (Unit, error) {
	var out Unit
	for _, sig := range signatures[n.Op] {
		if len(sig) != len(args)+1 {
			continue
		}
		u := sig[len(args)]
		if n.MuteUnit != "" && u != n.MuteUnit {
			continue
		}
		match := true
		for i, v := range args {
			if v != "" && sig[i] != v {
				match = false
				break
			}
		}
		if match {
			if out != "" && out != u {
				return "", fmt.Errorf("禁用后输出单位不确定，先补齐连线")
			}
			out = u
		}
	}
	if out == "" {
		return "", fmt.Errorf("禁用后没有匹配的输出单位")
	}
	return out, nil
}
