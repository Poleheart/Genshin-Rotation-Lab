package info

type HealInfo struct {
	Caller               int // index of healing character
	Target               int // index of char receiving the healing. use -1 to heal all characters
	Type                 HealType
	Message              string
	Src                  float64 // depends on the type
	Bonus                float64
	BypassDebtConversion bool // pay existing debt normally even while healing is converted
}

type HealType int

const (
	HealTypeAbsolute HealType = iota // regular number
	HealTypePercent                  // percent of the target's max hp
)

type DrainInfo struct {
	ActorIndex  int
	Abil        string
	Amount      float64
	External    bool
	PoiseDMG    float64 // Incoming poise damage. Zero preserves legacy interrupt checks.
	PoiseLoss   float64 // Gauge removed after mitigation.
	PoiseBroken bool    // This hit depleted the gauge.
}
