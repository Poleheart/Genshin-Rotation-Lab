// RotationLab extension. AGPL-3.0-or-later.
package info

// Diagnostic facts only. They never feed a modifier, an ICD, or a roll.
// Copy a launch decision before recording a contact with each target.
type LabDecision struct {
	Trigger        string  `json:"trigger,omitempty"`
	TriggerID      int     `json:"triggerId,omitempty"`
	TriggerFrame   int     `json:"triggerFrame,omitempty"`
	TriggerSource  int     `json:"triggerSource,omitempty"`
	TriggerTarget  int     `json:"triggerTarget,omitempty"`
	TriggerRequest int     `json:"triggerRequest,omitempty"`
	TriggerContact int     `json:"triggerContact,omitempty"`
	Object         int     `json:"object,omitempty"`
	ObjectName     string  `json:"objectName,omitempty"`
	ObjectBorn     int     `json:"objectBorn,omitempty"`
	Publisher      int     `json:"publisher,omitempty"` // owner slot + 1, zero denotes a native hit
	Element        string  `json:"element,omitempty"`
	Ability        string  `json:"ability,omitempty"`
	Request        int     `json:"request,omitempty"`
	Node           string  `json:"node,omitempty"`
	Slot           string  `json:"slot,omitempty"`
	AuraNode       string  `json:"auraNode,omitempty"`
	CooldownNode   string  `json:"cooldownNode,omitempty"`
	Group          string  `json:"group,omitempty"`
	Tag            int     `json:"tag,omitempty"`
	NativeGroup    int     `json:"nativeGroup,omitempty"`
	Period         int     `json:"period,omitempty"`
	Every          int     `json:"every,omitempty"`
	TimerOnly      bool    `json:"timerOnly,omitempty"`
	Position       int     `json:"position,omitempty"`
	Resets         int     `json:"resets,omitempty"`
	Opened         int     `json:"opened,omitempty"`
	Intended       float64 `json:"intended"`
	Applied        float64 `json:"applied"`
	Reacted        bool    `json:"reacted,omitempty"`
	Suppressed     string  `json:"suppressed,omitempty"`
	Cast           int     `json:"cast,omitempty"`
	Contact        int     `json:"contact,omitempty"`
	Parent         int     `json:"parent,omitempty"`
	Shielded       bool    `json:"shielded,omitempty"`
	Immune         bool    `json:"immune,omitempty"`
	Snapshot       int     `json:"snapshot"`
}
type LabMiss struct {
	Request int    `json:"request"`
	Actor   int    `json:"actor"`
	Ability string `json:"ability"`
	Node    string `json:"node,omitempty"`
}
