package avatar

import (
	"log"
	"math"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/hacks"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/target"
)

type Player struct {
	*target.Target
	info.Reactable
	memberAuras       []info.Reactable
	superconductUntil [4]int
}

func New(core *core.Core, pos info.Point, r float64) *Player {
	p := &Player{}
	p.Target = target.New(core, pos, r)
	p.Reactable = hacks.NewReactable(p, core)
	return p
}

func (p *Player) Type() info.TargettableType { return info.TargettablePlayer }

func (p *Player) HandleAttack(atk *info.AttackEvent) float64 {
	activeChar := p.Core.Player.Active()
	incoming := info.IncomingHit{}
	p.Core.Combat.Events.Emit(event.OnPlayerHit, activeChar, atk, &incoming)

	var amp string
	var cata string
	var dmg float64
	var crit bool
	channel := glog.LogDamageEvent
	if atk.Hostile != nil {
		channel = glog.LogHurtEvent
	}
	evt := p.Core.Combat.Log.NewEvent(atk.Info.Abil, channel, atk.Info.ActorIndex)

	if h := atk.Hostile; h != nil && h.Element != nil && h.Element.Units > 0 && h.Reactive {
		p.hostileContact(atk, activeChar)
		amp = h.Element.Name
	}

	dmg, crit = p.calc(atk, incoming.Change)

	dmgLeft := p.Core.Player.Shields.OnDamage(activeChar, activeChar, dmg, atk.Info.Element)
	watch := p.Core.Events.Observed(event.OnPlayerStruck) || atk.Hostile != nil
	absorbed, hp := 0.0, 0.0
	if watch {
		absorbed = max(0, dmg-dmgLeft)
		hp = p.Core.Player.ByIndex(activeChar).CurrentHP()
	}
	if dmgLeft > 0 {
		dmgLeft = p.Core.Player.Drain(info.DrainInfo{
			ActorIndex: activeChar,
			Abil:       atk.Info.Abil,
			Amount:     dmgLeft,
			External:   true,
			PoiseDMG:   atk.Info.PoiseDMG,
		})
	}
	if watch {
		if x := atk.Hostile; x != nil {
			x.Amount, x.Absorbed, x.Lost = dmg, absorbed, max(0, min(hp, dmgLeft))
		}
		// Do not count overkill, post-loss healing or nested reactions as part of this hit.
		p.Core.Events.Emit(event.OnPlayerStruck, activeChar, atk, dmg, absorbed, max(0, min(hp, dmgLeft)))
	}
	evt.Write("target", p.Key()).
		Write("attack-tag", atk.Info.AttackTag).
		Write("ele", atk.Info.Element.String()).
		Write("damage_pre_shield", &dmg).
		Write("damage", &dmgLeft).
		Write("crit", &crit).
		Write("amp", &amp).
		Write("cata", &cata).
		Write("abil", atk.Info.Abil).
		Write("source_frame", atk.SourceFrame)
	evt.WriteBuildMsg(atk.Snapshot.Logs...)

	if !atk.Info.SourceIsSim {
		if atk.Info.ActorIndex < 0 {
			log.Println(atk)
		}
		preDmgModDebug := p.Core.Combat.Team.CombatByIndex(atk.Info.ActorIndex).
			ApplyAttackMods(atk, p)
		evt.Write("pre_damage_mods", preDmgModDebug)
	}

	// returns 0 so that the damage done to player doesn't count
	// towards the sim's TotalDamage and DPS statistic
	return 0
}

func (p *Player) calc(atk *info.AttackEvent, change float64) (float64, bool) {
	var isCrit bool

	st := attributes.EleToDmgP(atk.Info.Element)
	// if st < 0 {
	// 	log.Println(atk)
	// }
	elePer := 0.0
	if st != attributes.NoStat {
		elePer = atk.Snapshot.Stats[st]
		// Generally not needed except for sim issues
		// p.Core.Log.NewEvent("ele lookup ok",
		// 	glog.LogCalc, atk.Info.ActorIndex,
		// 	"attack_tag", atk.Info.AttackTag,
		// 	"ele", atk.Info.Element,
		// 	"st", st,
		// 	"percent", atk.Snapshot.Stats[st],
		// 	"abil", atk.Info.Abil,
		// 	"stats", atk.Snapshot.Stats,
		// 	"target", p.TargetIndex,
		// )
	}
	dmgBonus := elePer + atk.Snapshot.Stats[attributes.DmgP]

	// calculate using attack or def
	var a float64
	switch {
	case atk.Info.UseHP:
		a = atk.Snapshot.Stats.MaxHP()
	case atk.Info.UseDef:
		a = atk.Snapshot.Stats.TotalDEF()
	case atk.Info.UseEM:
		a = atk.Snapshot.Stats[attributes.EM]
	default:
		a = atk.Snapshot.Stats.TotalATK()
	}

	base := atk.Info.Mult*a + atk.Info.FlatDmg
	damage := base * (1 + dmgBonus)

	// make sure 0 <= cr <= 1
	if atk.Snapshot.Stats[attributes.CR] < 0 {
		atk.Snapshot.Stats[attributes.CR] = 0
	}
	if atk.Snapshot.Stats[attributes.CR] > 1 {
		atk.Snapshot.Stats[attributes.CR] = 1
	}

	char := p.Core.Player.ActiveChar()
	res := 0.0
	if key := attributes.ResistanceStat(atk.Info.Element); key != attributes.NoStat {
		res = char.Stat(key)
	}

	if atk.Hostile != nil && atk.Info.Element == attributes.Physical && p.superconductUntil[p.Core.Player.Active()] > p.Core.F {
		res -= .4
	}
	def := char.TotalDef(false)
	defIgn := min(atk.Info.IgnoreDefPercent, 1.0)
	def *= (1 - defIgn)
	defmod := 1 - def/(def+float64(5*atk.Snapshot.CharLvl)+500)

	// apply def mod
	damage *= defmod
	// apply resist mod

	resmod := 1 - res/2
	if res >= 0 && res < 0.75 {
		resmod = 1 - res
	} else if res >= 0.75 {
		resmod = 1 / (4*res + 1)
	}
	damage *= resmod
	// Incoming attack modifiers are sampled before shields and before a hit consumes a stack.
	damage *= max(0, 1+char.Stat(attributes.DamageTaken)+change)

	precritdmg := damage

	// check if crit
	// Authored enemy actions cannot crit. Keep their trials off the player RNG stream.
	if atk.Hostile == nil && (atk.Info.HitWeakPoint || p.Core.Rand.Float64() <= atk.Snapshot.Stats[attributes.CR]) {
		damage *= (1 + atk.Snapshot.Stats[attributes.CD])
		isCrit = true
	}

	preampdmg := damage

	// calculate em bonus
	em := atk.Snapshot.Stats[attributes.EM]
	emBonus := (2.78 * em) / (1400 + em)
	var reactBonus float64
	// check melt/vape
	if atk.Info.Amped {
		if atk.Hostile == nil {
			reactBonus = p.Core.Player.ByIndex(atk.Info.ActorIndex).ReactBonus(atk.Info)
		}
		// t.Core.Log.Debugw("debug", "frame", t.Core.F, core.LogPreDamageMod, "char", t.Index, "char_react", char.CharIndex(), "reactbonus", char.ReactBonus(atk.Info), "damage_pre", damage)
		damage *= (atk.Info.AmpMult * (1 + emBonus + reactBonus))
	}

	// reduce damage by damage group
	x := 1.0
	if !atk.Info.SourceIsSim {
		x = p.GroupTagDamageMult(atk.Info.ICDTag, atk.Info.ICDGroup, atk.Info.ActorIndex)
		damage *= x
	}

	if p.Core.Flags.LogDebug {
		p.Core.Log.NewEvent(
			atk.Info.Abil,
			glog.LogCalc,
			atk.Info.ActorIndex,
		).
			Write("src_frame", atk.SourceFrame).
			Write("damage_grp_mult", x).
			Write("damage", damage).
			Write("abil", atk.Info.Abil).
			Write("talent", atk.Info.Mult).
			Write("base_atk", atk.Snapshot.Stats[attributes.BaseATK]).
			Write("flat_atk", atk.Snapshot.Stats[attributes.ATK]).
			Write("atk_per", atk.Snapshot.Stats[attributes.ATKP]).
			Write("use_def", atk.Info.UseDef).
			Write("base_def", atk.Snapshot.Stats[attributes.BaseDEF]).
			Write("flat_def", atk.Snapshot.Stats[attributes.DEF]).
			Write("def_per", atk.Snapshot.Stats[attributes.DEFP]).
			Write("base_hp", atk.Snapshot.Stats[attributes.BaseHP]).
			Write("flat_hp", atk.Snapshot.Stats[attributes.HP]).
			Write("hp_per", atk.Snapshot.Stats[attributes.HPP]).
			Write("catalyzed", atk.Info.Catalyzed).
			Write("flat_dmg", atk.Info.FlatDmg).
			Write("total_atk_def", a).
			Write("base_dmg", base).
			Write("ele", st).
			Write("ele_per", elePer).
			Write("bonus_dmg", dmgBonus).
			Write("ignore_def", defIgn).
			Write("def_adj", 0). // Players don't have DefMods applied
			Write("target_lvl", char.Base.Level).
			Write("char_lvl", atk.Snapshot.CharLvl).
			Write("def_mod", defmod).
			Write("res", res).
			Write("res_mod", resmod).
			Write("cr", atk.Snapshot.Stats[attributes.CR]).
			Write("cd", atk.Snapshot.Stats[attributes.CD]).
			Write("pre_crit_dmg", precritdmg).
			Write("dmg_if_crit", precritdmg*(1+atk.Snapshot.Stats[attributes.CD])).
			Write("avg_crit_dmg", (1-atk.Snapshot.Stats[attributes.CR])*precritdmg+atk.Snapshot.Stats[attributes.CR]*precritdmg*(1+atk.Snapshot.Stats[attributes.CD])).
			Write("is_crit", isCrit).
			Write("pre_amp_dmg", preampdmg).
			Write("reaction_type", atk.Info.AmpType).
			Write("melt_vape", atk.Info.Amped).
			Write("react_mult", atk.Info.AmpMult).
			Write("em", em).
			Write("em_bonus", emBonus).
			Write("react_bonus", reactBonus).
			Write("amp_mult_total", (atk.Info.AmpMult*(1+emBonus+reactBonus))).
			Write("pre_crit_dmg_react", precritdmg*(atk.Info.AmpMult*(1+emBonus+reactBonus))).
			Write("dmg_if_crit_react", precritdmg*(1+atk.Snapshot.Stats[attributes.CD])*(atk.Info.AmpMult*(1+emBonus+reactBonus))).
			Write("avg_crit_dmg_react", ((1-atk.Snapshot.Stats[attributes.CR])*precritdmg+atk.Snapshot.Stats[attributes.CR]*precritdmg*(1+atk.Snapshot.Stats[attributes.CD]))*(atk.Info.AmpMult*(1+emBonus+reactBonus))).
			Write("target", p.Key())
	}

	return damage, isCrit
}

// Existing simulations keep their single player body. Once a blueprint
// addresses a specific party member, keep a native aura state per character.
// The current body must be selected before a field's swap callbacks run.
func (p *Player) ApplyCharacterAura(index int, ele attributes.Element, dur info.Durability, frames int) {
	if index < 0 || index >= len(p.Core.Player.Chars()) || frames < 1 || dur <= info.ZeroDur {
		return
	}
	p.splitAuras()
	p.applyInfusion(p.memberAuras[index], index, index, ele, dur, frames)
}

func (p *Player) splitAuras() {
	if p.memberAuras == nil {
		p.memberAuras = make([]info.Reactable, len(p.Core.Player.Chars()))
		for i := range p.memberAuras {
			if i == p.Core.Player.Active() {
				p.memberAuras[i] = p.Reactable
			} else {
				p.memberAuras[i] = hacks.NewReactable(p, p.Core)
			}
		}
		p.Core.Player.SelectAura = func(active int) { p.Reactable = p.memberAuras[active] }
	}
}

func (p *Player) Tick() {
	if p.memberAuras == nil {
		p.Reactable.Tick()
		return
	}
	for _, body := range p.memberAuras {
		body.Tick()
	}
}

func selfAuraKey(ele attributes.Element) info.ReactionModKey {
	switch ele {
	case attributes.Electro:
		return info.ReactionModKeyElectro
	case attributes.Hydro:
		return info.ReactionModKeyHydro
	case attributes.Pyro:
		return info.ReactionModKeyPyro
	case attributes.Cryo:
		return info.ReactionModKeyCryo
	case attributes.Dendro:
		return info.ReactionModKeyDendro
	}
	return info.ReactionModKeyInvalid
}

// A party member can receive an application while off field. Do not
// attribute that application to the active character or to a damage source.
func (p *Player) AuraApplied(body info.Reactable, mod info.ReactionModKey, amount info.Durability) {
	ele := mod.Element()
	if selfAuraKey(ele) != mod || mod == info.ReactionModKeyInvalid {
		return
	}
	if i := p.auraRecipient(body); i >= 0 {
		p.Core.Events.Emit(event.OnCharacterAura, i, ele, amount)
	}
}

func (p *Player) auraRecipient(body info.Reactable) int {
	if p.memberAuras == nil {
		if body == p.Reactable {
			return p.Core.Player.Active()
		}
		return -1
	}
	for i, member := range p.memberAuras {
		if body == member {
			return i
		}
	}
	return -1
}

// Sample at creation, when the reaction code assigns a new decay rate. A refill
// which keeps its original rate must not apply the reduction a second time.
func (p *Player) CharacterAuraRate(body info.Reactable, mod info.ReactionModKey, rate info.Durability) info.Durability {
	ele := mod.Element()
	stat := attributes.AuraDurationReduction(ele)
	if stat == attributes.NoStat || mod != selfAuraKey(ele) {
		return rate
	}
	i := p.auraRecipient(body)
	if i < 0 || i >= len(p.Core.Player.Chars()) {
		return rate
	}
	reduction := p.Core.Player.ByIndex(i).Stat(stat)
	if reduction == 0 {
		// Another member can be the first to receive this element. Split
		// before a swap can hand their unreduced aura to the circlet wearer.
		if p.memberAuras == nil {
			for j, teammate := range p.Core.Player.Chars() {
				if j != i && teammate.Stat(stat) != 0 {
					p.splitAuras()
					break
				}
			}
		}
		return rate
	}
	// A shortened attachment belongs to its wearer, even across a swap.
	p.splitAuras()
	if reduction >= 1 {
		return max(rate, body.GetAuraDurability(mod))
	}
	return rate / info.Durability(1-reduction)
}

func (p *Player) CharacterAura(index int, ele attributes.Element) info.Durability {
	mod := selfAuraKey(ele)
	if mod == info.ReactionModKeyInvalid || index < 0 || index >= len(p.Core.Player.Chars()) {
		return 0
	}
	if p.memberAuras != nil {
		return p.memberAuras[index].GetAuraDurability(mod)
	}
	if p.Core.Player.Active() == index {
		return p.GetAuraDurability(mod)
	}
	return 0
}

func (p *Player) ApplySelfInfusion(ele attributes.Element, dur info.Durability, f int) {
	p.applyInfusion(p.Reactable, p.Core.Player.Active(), -1, ele, dur, f)
}

func (p *Player) applyInfusion(body info.Reactable, index, logActor int, ele attributes.Element, dur info.Durability, f int) {
	entry := p.Core.Log.NewEventBuildMsg(glog.LogPlayerEvent, logActor, "self infusion applied: "+ele.String()).
		Write("durability", dur).
		Write("duration", f)
	if ele == attributes.Frozen {
		return
	}
	reactionKey := selfAuraKey(ele)
	if reactionKey == info.ReactionModKeyInvalid {
		p.Core.Log.NewEventBuildMsg(glog.LogPlayerEvent, logActor, "invalid self infusion element: "+ele.String())
		return
	}
	if stat := attributes.AuraDurationReduction(ele); stat != attributes.NoStat && index >= 0 && index < len(p.Core.Player.Chars()) && p.Core.Player.ByIndex(index).Stat(stat) != 0 {
		// A refill can retain an earlier rate. Measure after the change and
		// report the remaining ticks, not the new request's nominal duration.
		defer func() {
			if rate := body.GetAuraDecayRate(reactionKey); rate > 0 {
				amount := body.GetAuraDurability(reactionKey)
				remaining := math.Ceil(float64(max(0, amount-info.ZeroDur) / rate))
				entry.Write("aura_requested_frames", f).Write("duration", remaining)
			}
		}()
	}
	// Native self application skips the enemy aura tax. Refills retain
	// the original decay rate and can only increase the remaining amount.
	active := body.GetAuraDurability(reactionKey)
	if active > info.ZeroDur {
		if active < dur {
			body.SetAuraDurability(reactionKey, dur, index)
		}
		return
	}
	body.SetAuraDurability(reactionKey, dur, index)
	body.SetAuraDecayRate(reactionKey, dur/info.Durability(f))
}

func (p *Player) ReactWithSelf(atk *info.AttackEvent) {
	// check if have an element
	if p.AuraCount() == 0 {
		return
	}
	// otherwise react
	existing := p.ActiveAuraString()
	applied := atk.Info.Durability
	p.React(atk)
	p.Core.Log.NewEvent("self reaction occured", glog.LogElementEvent, atk.Info.ActorIndex).
		Write("attack_tag", atk.Info.AttackTag).
		Write("applied_ele", atk.Info.Element.String()).
		Write("dur", applied).
		Write("abil", atk.Info.Abil).
		Write("target", 0).
		Write("existing", existing).
		Write("after", p.ActiveAuraString())
}
