package rotation

import "fmt"

// Opt-in controls. A nil profile always preserves the previous targeting mode.
type Sight struct {
	Mark         string  `json:"mark"`
	MarkRadius   float64 `json:"markRadius"`
	MarkAngle    float64 `json:"markAngle"`
	Volley       bool    `json:"volley"`
	VolleyRadius float64 `json:"volleyRadius"`
	VolleyAngle  float64 `json:"volleyAngle"`
	Stream       string  `json:"stream"`
}

func (v *Sight) Check() error {
	if v == nil {
		return nil
	}
	if v.Mark != "" && v.Mark != "sample" && v.Mark != "swept" || v.Stream != "" && v.Stream != "fixed" && v.Stream != "dynamic" {
		return fmt.Errorf("取景或多段施法方式不受支持")
	}
	if v.Mark != "" && (v.MarkRadius <= 0 || v.MarkRadius > 120 || v.MarkAngle <= 0 || v.MarkAngle > 360) ||
		v.Volley && (v.VolleyRadius <= 0 || v.VolleyRadius > 120 || v.VolleyAngle <= 0 || v.VolleyAngle > 360) {
		return fmt.Errorf("取景范围无效")
	}
	return nil
}
