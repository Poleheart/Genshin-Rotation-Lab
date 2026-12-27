package info

// Arkhe is independent of elemental application. The ordinal is also exposed on
// attack messages, skillDamage menu sockets and the enemy's hit snapshot.
type Arkhe uint8

const (
	ArkheNone Arkhe = iota
	ArkhePneuma
	ArkheOusia
)
