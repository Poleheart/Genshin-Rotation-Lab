package attributes

// ResistanceStat maps incoming damage to a receiver stat. Unknown elements
// do not borrow a physical bonus.
func ResistanceStat(el Element) Stat {
	switch el {
	case Pyro:
		return PyroRes
	case Hydro:
		return HydroRes
	case Electro:
		return ElectroRes
	case Cryo:
		return CryoRes
	case Dendro:
		return DendroRes
	case Geo:
		return GeoRes
	case Anemo:
		return AnemoRes
	case Physical:
		return PhysicalRes
	default:
		return NoStat
	}
}
