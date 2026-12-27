// RotationLab extension. A gesture is an input, never a resulting pose.
package rotation

import (
	"fmt"
	"math"
)

type Gesture struct {
	ID       string  `json:"id"`
	Kind     string  `json:"kind"`
	At       int     `json:"at"`
	Duration int     `json:"duration,omitempty"`
	Bind     string  `json:"bind,omitempty"`
	Offset   int     `json:"offset,omitempty"`
	X        float64 `json:"x,omitempty"`
	Y        float64 `json:"y,omitempty"`
	Speed    float64 `json:"speed,omitempty"`
	Angle    float64 `json:"angle,omitempty"`
	Turn     float64 `json:"turn,omitempty"`
	Limit    float64 `json:"limit,omitempty"`
	Target   int     `json:"target,omitempty"`
	Instance int     `json:"instance,omitempty"`
	Loss     string  `json:"loss,omitempty"`
	Mode     string  `json:"mode,omitempty"`
}

func (g Gesture) Check(after int) error {
	if !identity.MatchString(g.ID) || g.At < 0 || g.At > 360000 || g.Duration < 0 || g.Duration > 36000 || g.Offset < 0 || g.Offset > 36000 ||
		(g.Bind == "" && (g.At <= after || g.At == 0)) || (g.Bind != "" && !identity.MatchString(g.Bind)) {
		return fmt.Errorf("移动或转向编号、帧无效")
	}
	for _, n := range []float64{g.X, g.Y, g.Speed, g.Angle, g.Turn, g.Limit} {
		if math.IsNaN(n) || math.IsInf(n, 0) || math.Abs(n) > 360000 {
			return fmt.Errorf("轨道数值越界")
		}
	}
	if math.Abs(g.Turn) > 360*100 || g.Limit < 0 || g.Limit > 3600 || g.Target < 0 || g.Target > 256 || g.Instance < 0 {
		return fmt.Errorf("转角或目标无效")
	}
	switch g.Kind {
	case "manual", "target", "relative", "auto":
		if (g.Kind == "target" || g.Kind == "relative") && g.Target <= 0 {
			return fmt.Errorf("请选择目标")
		}
		if g.Turn != 0 && g.Duration == 0 {
			return fmt.Errorf("转动需要至少一帧")
		}
		switch g.Loss {
		case "", "pause", "nearest", "hold", "skip":
		default:
			return fmt.Errorf("目标失效策略无效")
		}
	case "move":
		if g.Duration < 1 || g.Speed < 0 || g.Speed > 30 || math.Hypot(g.X, g.Y) < 1e-9 || (g.Mode != "" && g.Mode != "walk" && g.Mode != "dash") {
			return fmt.Errorf("行走方向、方式、时长或基础速度无效")
		}
	case "stop":
	default:
		return fmt.Errorf("未知的交互类型 %q", g.Kind)
	}
	return nil
}

type Marker struct {
	Frame    int     `json:"frame"`
	Kind     string  `json:"kind"`
	Text     string  `json:"text"`
	ID       string  `json:"id,omitempty"`
	Slot     int     `json:"slot,omitempty"`
	Instance int     `json:"instance,omitempty"`
	X        float64 `json:"x,omitempty"`
	Y        float64 `json:"y,omitempty"`
	Angle    float64 `json:"angle,omitempty"`
	Value    float64 `json:"value,omitempty"`
}
