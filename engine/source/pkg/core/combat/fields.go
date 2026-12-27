package combat

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// FieldEffects is installed for the lifetime of a sample's active areas only.
// Combat knows nothing about graph slots or node types.
type FieldEffects interface {
	Changed()
	Resistance(info.Target, attributes.Element) float64
	Defense(info.Target) float64
	Direct(info.Target, int, float64) float64
}

func (h *Handler) RefreshFields() {
	if h.Fields != nil {
		h.Fields.Changed()
	}
}
