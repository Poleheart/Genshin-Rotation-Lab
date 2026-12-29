// RotationLab extension. AGPL-3.0-or-later.
package info

// A normal is one accepted attack input. Its animation, the combo counter and
// the collisions have independent lifetimes. A projectile can land after the
// actor has started another normal or even left the field.
type NormalState struct {
	Next     int          `json:"next"`
	Max      int          `json:"max"`
	Recovery int          `json:"recovery"`
	Count    int          `json:"count"`
	Last     *NormalSwing `json:"last,omitempty"`
	Previous *NormalSwing `json:"previous,omitempty"`
}

type NormalSwing struct {
	Frame         int    `json:"frame"`
	Index         int    `json:"index"`
	Max           int    `json:"max"`
	Hits          int    `json:"hits"`
	Targets       int    `json:"targets"`
	FirstHitFrame int    `json:"firstHitFrame,omitempty"`
	HitsAtEnd     int    `json:"hitsAtEnd"`
	HitFrame      int    `json:"hitFrame,omitempty"`
	MissFrame     int    `json:"missFrame,omitempty"`
	NoTarget      bool   `json:"noTarget,omitempty"`
	EndFrame      int    `json:"endFrame,omitempty"`
	End           string `json:"end,omitempty"`
	ResetFrame    int    `json:"resetFrame,omitempty"`
	ResetBy       string `json:"resetBy,omitempty"`
}

// The mutable contact set is never written into a frame. Copy-on-change keeps
// saved history immutable even when a single request advances thousands of frames.
type NormalAttempt struct {
	Clock *int
	Swing *NormalSwing
	seen  map[TargetKey]struct{}
	// Only live sessions subscribe, after this input has actually executed.
	OnChange func(*NormalSwing) `json:"-"`
}

func (a *NormalAttempt) changed(v NormalSwing) {
	a.Swing = &v
	if a.OnChange != nil {
		a.OnChange(a.Swing)
	}
}

func (a *NormalAttempt) Finish(frame int, reason string) {
	if a == nil || a.Swing.End != "" {
		return
	}
	v := *a.Swing
	v.EndFrame, v.End, v.HitsAtEnd = frame, reason, v.Hits
	a.changed(v)
}

func (a *NormalAttempt) Reset(frame int, reason string) {
	if a == nil || a.Swing.ResetBy != "" {
		return
	}
	v := *a.Swing
	v.ResetFrame, v.ResetBy = frame, reason
	a.changed(v)
}

func (a *NormalAttempt) Hit(frame int, target TargetKey) {
	if a.seen == nil {
		a.seen = map[TargetKey]struct{}{}
	}
	a.seen[target] = struct{}{}
	v := *a.Swing
	if v.Hits == 0 {
		v.FirstHitFrame = frame
	}
	v.Hits++
	v.HitFrame, v.Targets = frame, len(a.seen)
	a.changed(v)
}

func (a *NormalAttempt) Miss(frame int, noTarget bool) {
	v := *a.Swing
	v.MissFrame, v.NoTarget = frame, noTarget
	a.changed(v)
}
