package shield

import "github.com/genshinsim/gcsim/pkg/core/attributes"

type Tmpl struct {
	ActorIndex int
	Target     int
	Name       string
	Src        int
	ShieldType Type
	Ele        attributes.Element
	HP         float64
	Expires    int
}

func (t *Tmpl) ShieldOwner() int {
	return t.ActorIndex
}

func (t *Tmpl) ShieldTarget() int {
	return t.Target
}

func (t *Tmpl) Desc() string {
	return t.Name
}

func (t *Tmpl) Element() attributes.Element {
	return t.Ele
}

func (t *Tmpl) CurrentHP() float64 {
	return t.HP
}

func (t *Tmpl) Expiry() int {
	return t.Expires
}

func (t *Tmpl) Key() int {
	return t.Src
}

func (t *Tmpl) Type() Type {
	return t.ShieldType
}

func (t *Tmpl) ShieldStrength(ele attributes.Element, bonus float64) float64 {
	// Absorption is a property of the shield. Geo protects equally well
	// against all damage, even when the incoming attack is not Geo.
	factor := 1.0
	if t.Ele == attributes.Geo {
		factor = 1.5
	} else if ele == t.Ele && t.Ele != attributes.NoElement && t.Ele != attributes.Physical {
		factor = 2.5
	}
	return t.HP * factor * (1 + bonus)
}

func (t *Tmpl) OnDamage(dmg float64, ele attributes.Element, bonus float64) (float64, bool) {
	block := t.ShieldStrength(ele, bonus)
	if block <= 0 {
		return dmg, false
	}
	t.HP -= t.HP * (dmg / block)
	if t.HP < 0 {
		t.HP = 0
	}

	taken := dmg - block
	if taken < 0 {
		taken = 0
	}

	return taken, t.HP != 0
}

func (t *Tmpl) OnExpire() {
}

func (t *Tmpl) OnOverwrite() {}
