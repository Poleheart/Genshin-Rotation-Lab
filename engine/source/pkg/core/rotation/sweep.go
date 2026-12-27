package rotation

import "fmt"

// Profiles are opt-in per recorded sample. Zero duration means one frame;
// legacy simulation is selected by nil or an empty mode.
type Sweep struct {
	Mode           string  `json:"mode"`
	Beam           int     `json:"beam"`
	Fire           int     `json:"fire"`
	Overdrive      int     `json:"overdrive"`
	OriginalOffset bool    `json:"originalOffset"`
	Width          float64 `json:"width"`
	Length         float64 `json:"length"`
	WaterInterval  int     `json:"waterInterval"`
	PerWave        bool    `json:"perWave"`
	WaterFinish    bool    `json:"waterFinish,omitempty"`
}

func (p *Sweep) FlowInterval() int {
	if p.WaterInterval == 0 {
		return 24
	}
	return p.WaterInterval
}

func (p *Sweep) Check() error {
	if p == nil {
		return nil
	}
	if p.Mode != "sample" && p.Mode != "swept" {
		return fmt.Errorf("未知的扫动方式")
	}
	if p.WaterFinish && p.PerWave {
		return fmt.Errorf("逐段取样与自然收招判定不能同时启用")
	}
	if p.Width < 0 || p.Length < 0 || p.Width > 30 || p.Length > 100 || p.WaterInterval < 0 || p.WaterInterval > 600 {
		return fmt.Errorf("扫动宽度、长度或受击间隔越界")
	}
	for _, n := range []int{p.Beam, p.Fire, p.Overdrive} {
		if n < 0 || n > 60 {
			return fmt.Errorf("实验射线窗口最多 60 帧")
		}
	}
	return nil
}
