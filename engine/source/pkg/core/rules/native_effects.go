package rules

import "fmt"

// These IDs are engine integration points, never looked up by display name.
// An equipment graph can take responsibility for the existing flat addition
// only on the provider that owns it, and only in an opt-in local run.
var nativeEffects = map[string]string{
	"shenhe.quill":  "shenhe",
	"yunjin.banner": "yunjin",
}

func (cfg *Setup) Claim(key, owner, provider string) error {
	if nativeEffects[key] == "" || nativeEffects[key] != owner {
		return fmt.Errorf("挂载 %s 不能替代 %s，请核对来源角色 %s", provider, key, owner)
	}
	if cfg.claims == nil {
		cfg.claims = map[string]string{}
	}
	if prior := cfg.claims[key]; prior != "" && prior != provider {
		return fmt.Errorf("原生来源 %s 同时由 %s 和 %s 接管", key, prior, provider)
	}
	cfg.claims[key] = provider
	return nil
}
func (s *Session) Managed(key string) bool {
	return s != nil && s.Mode == "local" && s.claims[key] != ""
}

// The engine calls this once at the original OnEnemyHit position. The normal
// native provider is bypassed. Composition, reactions, C4 callbacks and the
// later damage calculation therefore see one addition, never two.
type Addition struct {
	Value     float64
	Remaining int
	Applied   bool
}

func (s *Session) ProvideNative(r *Record, key string, owner int) (Addition, error) {
	if r == nil || !s.Managed(key) {
		return Addition{}, fmt.Errorf("没有可用的命中凭据 %s", key)
	}
	var candidate *Offer
	for _, x := range s.offers {
		if x.Data.NativeSource != key || x.Data.Owner != owner || x.Data.Actor != r.Actor || !x.Alive() {
			continue
		}
		if candidate != nil {
			return Addition{}, fmt.Errorf("F%d · 来源 %s 存在多个有效替代实例，请检查覆盖键", r.Frame, key)
		}
		candidate = x
	}
	if candidate == nil {
		return Addition{}, nil
	}
	x := candidate
	amount, allowed, exempt := x.Sample(r)
	if !allowed {
		return Addition{}, nil
	}
	c := x.Data
	c.Target = r.Target
	if x.Quota == nil || x.Quota.Policy != "hit" || c.Unit != Amount || !c.Unit.accepts(amount) {
		return Addition{}, fmt.Errorf("F%d · %s 的次数或数值无效", r.Frame, key)
	}
	c.Value = amount
	x.stamp(&c)
	if s.Tape != nil {
		r.offerEntry(x, c, "offer", "", 0)
	}
	t := s.reserve(r, x, &c, exempt, len(r.Contributions))
	if c.Reason != "" {
		r.Contributions = append(r.Contributions, c)
		return Addition{}, nil
	}
	c.Included = true
	r.Contributions = append(r.Contributions, c)
	t.finish(r, true, "hit")
	return Addition{Value: amount, Remaining: x.Quota.remaining, Applied: true}, nil
}

// Manifest reports validated bindings before a rotation starts. It describes
// eligibility, not which attacks a later sample will generate.
type Manifest struct {
	Mode      string            `json:"mode"`
	Steps     []string          `json:"steps"`
	Native    []string          `json:"native"`
	Providers map[string]string `json:"providers"`
}

func (cfg *Setup) Manifest() Manifest {
	m := Manifest{Mode: "native", Steps: []string{}, Native: []string{
		"reaction.amplified", "reaction.catalyzed", "reaction.direct", "reaction.transform", "reaction.other",
		"simulation", "suppressed", "untagged", "unsupported",
	}, Providers: map[string]string{}}
	if cfg != nil {
		m.Mode = cfg.Mode
		if cfg.Mode == "local" {
			m.Steps = []string{Direct}
			for k, v := range cfg.claims {
				m.Providers[k] = v
			}
			return m
		}
	}
	m.Native = append([]string{Direct}, m.Native...)
	return m
}
