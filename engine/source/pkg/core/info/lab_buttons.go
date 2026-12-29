// RotationLab extension. AGPL-3.0-or-later.
package info

// ButtonState is a read-only view of one actor's default E and Q. The
// availability of the current input queue (recovery, switching, etc.) is
// deliberately separate. A ready charge and a running cooldown may coexist.
type ButtonState struct {
	Normal       *NormalState `json:"normal,omitempty"`
	SkillName    string       `json:"skillName,omitempty"`
	Charges      int          `json:"charges"`
	MaxCharges   int          `json:"maxCharges"`
	NextCharge   int          `json:"nextCharge"`
	BurstCD      int          `json:"burstCD"`
	BurstCost    float64      `json:"burstCost"`
	IgnoreEnergy bool         `json:"ignoreEnergy"`
	SkillBlock   string       `json:"skillBlock,omitempty"`
	BurstBlock   string       `json:"burstBlock,omitempty"`
	Resource     string       `json:"resource,omitempty"`
	Value        float64      `json:"value"`
	Limit        float64      `json:"limit"`
	Custom       bool         `json:"-"`
}

type ButtonReader interface{ LabButtons(*ButtonState) }
