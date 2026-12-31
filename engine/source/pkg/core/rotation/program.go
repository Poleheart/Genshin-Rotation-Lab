// Package rotation describes immutable, frame-addressed input. No combat results
// or game objects are shared between simulations, including optimization jobs.
package rotation

import (
	"encoding/json"
	"fmt"
	"math"
	"regexp"
	"strings"
)

const Version = 1
const MaxEvents = 100000
const Prefix = "#rotation-v1 "

// At is the earliest eligible request. Zero means "after previous action".
// A negative Buffer waits until ready. Zero is a single-frame attempt.
type Command struct {
	ID     string         `json:"id"`
	At     int            `json:"at"`
	Who    int            `json:"who"`
	Key    string         `json:"key"`
	Params map[string]int `json:"params,omitempty"`
	Buffer int            `json:"buffer"`
	// A recorded physical key cannot insert a missing character swap.
	// Existing interactive intents retain their implicit swap by default.
	RequireActive bool `json:"requireActive,omitempty"`
}

type Program struct {
	Batch    *Batch    `json:"-"`
	Sight    *Sight    `json:"sight,omitempty"`
	Sweep    *Sweep    `json:"sweep,omitempty"`
	Gestures []Gesture `json:"gestures,omitempty"`
	Version  int       `json:"version"`
	Actions  []Command `json:"actions,omitempty"`
}

var token = regexp.MustCompile(`^[a-zA-Z_][a-zA-Z0-9_%]*$`)
var identity = regexp.MustCompile(`^[-a-zA-Z0-9_:.]{1,96}$`)

func (cmd Command) Check(actors int, after int) error {
	if !identity.MatchString(cmd.ID) || cmd.Who < 0 || cmd.Who >= actors || cmd.At < 0 || cmd.At > 360000 || (after >= 0 && cmd.At <= after) || cmd.Buffer < -1 || cmd.Buffer > 36000 {
		return fmt.Errorf("动作编号、请求帧、输入缓冲或队员无效（已结算 F%d）", after)
	}
	switch cmd.Key {
	case "skill", "burst", "attack", "charge", "aim", "swap", "low_plunge", "high_plunge", "dash", "jump", "walk":
	case "wait":
		if f := cmd.Params["f"]; f < 1 || f > 36000 {
			return fmt.Errorf("等待时长应在 1 到 36000 帧内")
		}
	default:
		return fmt.Errorf("未知的交互动作 %q", cmd.Key)
	}
	if len(cmd.Params) > 100 {
		return fmt.Errorf("动作参数过多")
	}
	for k, v := range cmd.Params {
		if !token.MatchString(k) || len(k) > 120 || v < math.MinInt32 || v > math.MaxInt32 {
			return fmt.Errorf("动作参数无效")
		}
	}
	return nil
}

// Parse only the dedicated header. The legacy #lab environment must stay first.
// The input is decoded once, before making per-iteration simulation copies.
func Parse(raw string, actors int) (*Program, error) {
	if strings.HasPrefix(raw, "#lab ") {
		_, raw, _ = strings.Cut(raw, "\n")
	}
	if !strings.HasPrefix(raw, Prefix) {
		return nil, nil
	}
	line, _, _ := strings.Cut(raw[len(Prefix):], "\n")
	if len(line) > 16<<20 {
		return nil, fmt.Errorf("交互输入超过 16 MiB")
	}
	p := new(Program)
	if err := json.Unmarshal([]byte(line), p); err != nil {
		return nil, fmt.Errorf("读取交互轨道失败 %w", err)
	}
	if p.Version != Version || len(p.Actions) > MaxEvents {
		return nil, fmt.Errorf("交互版本或动作总数不受支持")
	}
	used := make(map[string]bool, len(p.Actions))
	for _, cmd := range p.Actions {
		if err := cmd.Check(actors, -1); err != nil {
			return nil, err
		}
		if used[cmd.ID] {
			return nil, fmt.Errorf("动作编号重复 %q", cmd.ID)
		}
		used[cmd.ID] = true
	}
	if len(p.Gestures) > MaxEvents {
		return nil, fmt.Errorf("移动与朝向输入过多")
	}
	for _, g := range p.Gestures {
		if err := g.Check(-1); err != nil {
			return nil, err
		}
		if g.Bind != "" && !used[g.Bind] {
			return nil, fmt.Errorf("轨道绑定的动作不存在 %q", g.Bind)
		}
	}
	if err := p.Sight.Check(); err != nil {
		return nil, err
	}
	if err := p.Sweep.Check(); err != nil {
		return nil, err
	}
	return p, nil
}
