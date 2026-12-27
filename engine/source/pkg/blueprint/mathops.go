package blueprint

import "math"

// Both equipment and abilities evaluate the same operations. Conditions
// are lowered to 0/1 after port type checking in the editor.
var arity = map[string]int{
	"bearing": 2, "orbitContact": 12,
	"negate": 1, "modulo": 2, "lerp": 3, "sqrt": 1, "pow": 2,
	"subtract": 2, "divide": 2, "abs": 1, "floor": 1, "ceil": 1, "round": 1, "clamp": 3,
	"lt": 2, "le": 2, "gt": 2, "ge": 2, "eq": 2, "ne": 2, "and": 2, "or": 2, "not": 1, "select": 3,
}

func apply(e Expr, read func(Expr) float64) float64 {
	if len(e.Args) != arity[e.Op] || len(e.Args) == 0 {
		return 0
	}
	a := read(e.Args[0])
	boolNum := func(t bool) float64 {
		if t {
			return 1
		}
		return 0
	}
	switch e.Op {
	case "negate":
		return -a
	case "sqrt":
		return math.Sqrt(max(a, 0))
	case "abs":
		return math.Abs(a)
	case "floor":
		return math.Floor(a)
	case "ceil":
		return math.Ceil(a)
	case "round":
		return math.Round(a)
	case "not":
		return boolNum(a == 0)
	case "and":
		return boolNum(a != 0 && read(e.Args[1]) != 0)
	case "or":
		return boolNum(a != 0 || read(e.Args[1]) != 0)
	case "select":
		if a != 0 {
			return read(e.Args[1])
		}
		return read(e.Args[2])
	}
	b := read(e.Args[1])
	switch e.Op {
	case "bearing":
		if a == 0 && b == 0 {
			return 0
		}
		return math.Atan2(a, b) * 180 / math.Pi
	case "orbitContact":
		return orbitContact(a, b, read(e.Args[2]), read(e.Args[3]), read(e.Args[4]), read(e.Args[5]), read(e.Args[6]), read(e.Args[7]), read(e.Args[8]), read(e.Args[9]), read(e.Args[10]), read(e.Args[11]))
	case "pow":
		v := math.Pow(a, b)
		if !math.IsNaN(v) && !math.IsInf(v, 0) {
			return v
		}
	case "modulo":
		if b != 0 {
			return math.Mod(a, b)
		}
	case "lerp":
		return a + (b-a)*read(e.Args[2])
	case "subtract":
		return a - b
	case "divide":
		if b != 0 {
			return a / b
		}
	case "clamp":
		c := read(e.Args[2])
		return math.Min(math.Max(a, math.Min(b, c)), math.Max(b, c))
	case "lt":
		return boolNum(a < b)
	case "le":
		return boolNum(a <= b)
	case "gt":
		return boolNum(a > b)
	case "ge":
		return boolNum(a >= b)
	case "eq":
		return boolNum(a == b)
	case "ne":
		return boolNum(a != b)
	}
	return 0
}
