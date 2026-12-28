package attributes

// AuraDurationReduction only governs the recipient's elemental attachment.
// It does not modify damage, initial gauge, debuffs, enemy auras or freeze.
func AuraDurationReduction(ele Element) Stat {
	switch ele {
	case Pyro:
		return PyroDurationReduction
	case Hydro:
		return HydroDurationReduction
	case Electro:
		return ElectroDurationReduction
	case Cryo:
		return CryoDurationReduction
	default:
		return NoStat
	}
}
