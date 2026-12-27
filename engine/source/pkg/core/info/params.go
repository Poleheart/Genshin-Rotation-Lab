package info

// Movement is the actual distance. BaseMovement is an unmodified distance
// before combat speed bonuses. A measured distance always takes precedence.
const ParamMovement = "movement"
const ParamBaseMovement = "base_movement"

// HasMovementOverride includes explicit zero. Player.Exec already reports
// the supplied distance, so a displacement must only update the position.
func HasMovementOverride(p map[string]int) bool {
	_, actual := p[ParamMovement]
	_, base := p[ParamBaseMovement]
	return actual || base
}

// ParamReturnOrigin reserves a timed walk to the first outstanding skill origin.
const ParamReturnOrigin = "return_origin"
