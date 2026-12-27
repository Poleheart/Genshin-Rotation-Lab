package info

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
)

// ReactionBonusElements returns the elemental bonuses associated with a
// reaction. This is not the incoming hit's element or the buildup on a target.
// Spread grants only Dendro. Absent slots are NoElement.
func ReactionBonusElements(ev event.Event) [2]attributes.Element {
	return reactionBonusElements[ev]
}

var reactionBonusElements = map[event.Event][2]attributes.Element{
	event.OnOverload:           {attributes.Electro, attributes.Pyro},
	event.OnSuperconduct:       {attributes.Electro, attributes.Cryo},
	event.OnStellarConduct:     {attributes.Electro, attributes.Cryo},
	event.OnMelt:               {attributes.Pyro, attributes.Cryo},
	event.OnVaporize:           {attributes.Pyro, attributes.Hydro},
	event.OnFrozen:             {attributes.Cryo, attributes.Hydro},
	event.OnElectroCharged:     {attributes.Electro, attributes.Hydro},
	event.OnLunarCharged:       {attributes.Electro, attributes.Hydro},
	event.OnSwirlHydro:         {attributes.Anemo, attributes.Hydro},
	event.OnSwirlCryo:          {attributes.Anemo, attributes.Cryo},
	event.OnStellarSwirl:       {attributes.Anemo, attributes.Cryo},
	event.OnSwirlElectro:       {attributes.Anemo, attributes.Electro},
	event.OnSwirlPyro:          {attributes.Anemo, attributes.Pyro},
	event.OnCrystallizeHydro:   {attributes.Geo, attributes.Hydro},
	event.OnLunarCrystallize:   {attributes.Geo, attributes.Hydro},
	event.OnCrystallizeCryo:    {attributes.Geo, attributes.Cryo},
	event.OnCrystallizeElectro: {attributes.Geo, attributes.Electro},
	event.OnCrystallizePyro:    {attributes.Geo, attributes.Pyro},
	event.OnAggravate:          {attributes.Dendro, attributes.Electro},
	event.OnSpread:             {attributes.Dendro},
	event.OnQuicken:            {attributes.Dendro, attributes.Electro},
	event.OnBloom:              {attributes.Dendro, attributes.Hydro},
	event.OnLunarBloom:         {attributes.Dendro, attributes.Hydro},
	event.OnHyperbloom:         {attributes.Dendro, attributes.Electro},
	event.OnBurgeon:            {attributes.Dendro, attributes.Pyro},
	event.OnBurning:            {attributes.Dendro, attributes.Pyro},
}
