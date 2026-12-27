package info

type GadgetTyp int

const (
	GadgetTypUnknown GadgetTyp = iota
	StartGadgetTypEnemy
	GadgetTypDendroCore
	GadgetTypLeaLotus
	GadgetTypBogglecatBox
	EndGadgetTypEnemy
	GadgetTypGuoba
	GadgetTypYueguiThrowing
	GadgetTypYueguiJumping
	GadgetTypBaronBunny
	GadgetTypGrinMalkinHat
	GadgetTypSourcewaterDropletHydroTrav
	GadgetTypSourcewaterDropletNeuv
	GadgetTypSourcewaterDropletSigewinne
	GadgetTypCrystallizeShard
	GadgetTypYumemiSnack
	GadgetTypPolestarField
	GadgetTypStellarVortex
	GadgetTypWanderingVortex // From Vodyanitsa A1
	GadgetTypTest
	GadgetTypAbilityTarget // A targetable body with no built-in gadget behaviour.
	EndGadgetTyp
)

// TargetableByAbilities reports membership in the enemy gadget camp.
// Friendly fields and pickups exist in the simulation but cannot draw attacks.
func (kind GadgetTyp) TargetableByAbilities() bool {
	return kind == GadgetTypAbilityTarget || (kind > StartGadgetTypEnemy && kind < EndGadgetTypEnemy)
}

type Gadget interface {
	Target
	Src() int
	GadgetTyp() GadgetTyp
	SetGadgetTyp(GadgetTyp)
}
