package reactable

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

var stockEvents = map[string]event.Event{
	"overload": event.OnOverload, "electrocharged": event.OnElectroCharged, "lunarcharged": event.OnLunarCharged,
	"superconduct": event.OnSuperconduct, "stellar-conduct": event.OnStellarConduct,
	"aggravate": event.OnAggravate, "spread": event.OnSpread, "quicken": event.OnQuicken, "bloom": event.OnBloom, "lunarbloom": event.OnLunarBloom,
	"freeze": event.OnFrozen, "shatter": event.OnShatter, "vaporize": event.OnVaporize, "melt": event.OnMelt,
	"swirl-pyro": event.OnSwirlPyro, "swirl-electro": event.OnSwirlElectro, "swirl-hydro": event.OnSwirlHydro, "swirl-cryo": event.OnSwirlCryo,
	"stellar-swirl": event.OnStellarSwirl, "crystallize-pyro": event.OnCrystallizePyro, "crystallize-electro": event.OnCrystallizeElectro,
	"crystallize-cryo": event.OnCrystallizeCryo, "crystallize-hydro": event.OnCrystallizeHydro,
}

// Limit mutations to a closed set of engine primitives. Ordering comes from
// the compiled book. Callbacks and snapshot times are distinct by design.
func (r *Reactable) executeOriginal(a *info.AttackEvent, o *rules.OriginalPrograms, row *rules.OriginalRule, mod info.ReactionModKey, incoming, rate info.Durability, power float64) {
	var spent, spread info.Durability
	h := &a.Info
	s := r.core.Elements
	reduce := func(e attributes.Element, x info.Durability) info.Durability {
		if rate <= 0 || x <= 0 {
			return 0
		}
		return r.reduce(e, x, rate)
	}
	for _, step := range row.Operations {
		switch step {
		case "reduce":
			spent = reduce(mod.Element(), incoming)
		case "reduceQuicken":
			spent = max(spent, reduce(attributes.Quicken, incoming))
		case "reduceFrozen":
			spent = max(spent, reduce(attributes.Frozen, incoming))
		case "reduceIce":
			h.Durability -= reduce(attributes.Cryo, incoming)
		case "reduceRest":
			reduce(attributes.Frozen, h.Durability)
		case "closeIncoming":
			h.Durability = 0
		case "spend":
			h.Durability = max(h.Durability-spent, 0)
		case "spendQuicken":
			r.reduceMod(info.ReactionModKeyQuicken, spent)
		case "refill":
			r.originalRefill(a)
		case "mark":
			a.Reacted = true
		case "notify":
			r.core.Events.Emit(stockEvents[row.Reaction], r.self, a)
		case "amplify":
			h.Amped, h.AmpType, h.AmpMult = true, info.ReactionType(row.Reaction), power
		case "addBase":
			em := r.core.Player.ByIndex(h.ActorIndex).Stat(attributes.EM)
			h.Catalyzed, h.CatalyzedType = true, info.ReactionType(row.Reaction)
			h.FlatDmg += power * r.calcCatalyzeDmg(a, em)
		case "overload":
			r.queueOverload(a, power)
		case "charged":
			r.queueCharged(a, power)
		case "cloud":
			r.queueCloud(a)
		case "conduct":
			r.queueConduct(a, power)
		case "polestar":
			r.queuePolestar(a)
		case "quicken":
			if spent > 0 {
				r.attachQuicken(spent, h.ActorIndex)
			}
		case "checkWater":
			if r.GetAuraDurability(info.ReactionModKeyHydro) >= info.ZeroDur {
				r.core.Tasks.Add(func() { r.runOriginal(a, o, "quicken") }, 0)
			}
		case "dew":
			if t := r.core.Trace; t != nil {
				defer t.Push(labtrace.Entry{Kind: "reaction", Key: "月绽放", Actor: h.ActorIndex, Target: labtrace.I(int(r.self.Key())), Address: labtrace.Address{Asset: "native/lunar"}, Node: "lunarBloom"})()
			}
			r.LunarBloom()
		case "core":
			r.addBloomGadget(a)
		case "burn":
			dur := r.GetAuraDurability(info.ReactionModKeyDendro)
			if h.Element == attributes.Dendro {
				dur = max(dur, h.Durability*info.Durability(s.Param("burn", "tax", .8)))
			}
			r.queueBurn(a, dur, power)
		case "checkBurning":
			r.burningCheck()
		case "freeze":
			src := []int{h.ActorIndex}
			if h.Element == attributes.Hydro {
				src = nil
				for i, x := range r.Durability[mod] {
					if x > info.ZeroDur {
						src = append(src, i)
					}
				}
			}
			raw := min(r.GetAuraDurability(mod), incoming*rate)
			if raw > 0 && rate > 0 {
				spent = raw / rate
				if power > 0 {
					r.freezeSource(raw, src, info.Durability(power))
				}
				r.reduceMod(mod, raw)
			}
		case "poise":
			r.reduceMod(mod, info.Durability(float64(rate)*h.PoiseDMG))
		case "breakIce":
			r.reduceMod(mod, rate)
		case "checkFreeze":
			r.checkFreeze()
		case "shatter":
			r.queueShatter(a, power)
		case "shard":
			r.crystallizeGCD = r.core.F + s.Frames("crystal", "icd", 60)
			r.addCrystallizeShard(r.core.Player.ByIndex(h.ActorIndex), info.ReactionType(row.Reaction), mod.Element(), r.core.F)
		case "moondrift":
			r.queueMoondrift(a)
		case "spreadGauge":
			base := info.Durability(s.Param("swirl", "base", 25))
			slope := info.Durability(s.Param("swirl", "slope", 1.25))
			x := incoming
			if spent < incoming {
				x = rate * spent
			}
			spread = max(0, slope*(x-1)+base)
		case "swirl":
			r.queueRuleSwirl(a, row.Reaction, spread, power)
		case "vortex":
			r.queueStellarSwirl(h.ActorIndex, mod)
		case "checkWaterSwirl":
			if h.Durability > info.ZeroDur && r.GetAuraDurability(info.ReactionModKeyHydro) > info.ZeroDur {
				r.evalOriginal(a, o, o.Rule("swirl-hydro.anemo.hydro"))
			}
		case "checkEC":
			r.checkEC()
		case "checkECIfWater":
			if r.GetAuraDurability(info.ReactionModKeyHydro) > info.ZeroDur {
				r.checkEC()
			}
		}
	}
}

func (r *Reactable) queueRuleSwirl(a *info.AttackEvent, name string, dur info.Durability, power float64) {
	var tag attacks.AttackTag
	var icd attacks.ICDTag
	var until *int
	var ele attributes.Element
	switch name {
	case "swirl-cryo":
		tag, icd, until, ele = attacks.AttackTagSwirlCryo, attacks.ICDTagSwirlCryo, &r.swirlCryoGCD, attributes.Cryo
	case "swirl-electro":
		tag, icd, until, ele = attacks.AttackTagSwirlElectro, attacks.ICDTagSwirlElectro, &r.swirlElectroGCD, attributes.Electro
	case "swirl-hydro":
		tag, icd, until, ele = attacks.AttackTagSwirlHydro, attacks.ICDTagSwirlHydro, &r.swirlHydroGCD, attributes.Hydro
	case "swirl-pyro":
		tag, icd, until, ele = attacks.AttackTagSwirlPyro, attacks.ICDTagSwirlPyro, &r.swirlPyroGCD, attributes.Pyro
	default:
		return
	}
	if *until != -1 && r.core.F < *until {
		return
	}
	*until = r.core.F + r.core.Elements.Frames("swirl", "icd", 6)
	r.issueSwirl(info.ReactionType(name), ele, tag, icd, dur, a.Info.ActorIndex, power)
}
