// RotationLab extension, 2026-12-12. AGPL-3.0-or-later.
// Parameterised encounter approximations for fixed-duration rotation comparisons.
// The simulator still handles attack timing, reaction ICD, crit and character effects.
package enemy

import (
	"encoding/json"
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/action"
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"math"
	"os"
	"slices"
	"strings"
)

type labSpec struct {
	DummyAuras                          []dummyAura
	PolestarFrames, PolestarPulseFrames int
	TargetHP                            []float64
	Rule, Name, Phase                   string
	HP, Gate, Armor, Weak, Return, Hurt float64
	Start, Window, Period               int
	Manual                              []int
}

var spec labSpec

func init() {
	for i, k := range os.Args {
		if k != "-c" || i+1 >= len(os.Args) {
			continue
		}
		f, err := os.Open(os.Args[i+1])
		if err != nil {
			return
		}
		var buf [4096]byte
		n, _ := f.Read(buf[:])
		f.Close()
		line, _, _ := strings.Cut(string(buf[:n]), "\n")
		if strings.HasPrefix(line, "#lab ") {
			_ = json.Unmarshal([]byte(line[5:]), &spec)
		}
		return
	}
}

type encounter struct {
	labSpec
	started, active, dead                                               bool
	hp, g, bank, application                                            float64
	weakEnd, next, expire, stage, idx, last, manual, stacks, deathFrame int
	dominant, immune                                                    a.Element
	records                                                             [12]float64
}

func newEncounter() *encounter {
	if spec.Rule == "" || spec.HP <= 0 || spec.Gate <= 0 || spec.Period <= 0 {
		return nil
	}
	return &encounter{labSpec: spec, hp: spec.HP, next: spec.Start, last: -900}
}
func (b *encounter) note(e *Enemy, msg string) {
	if e.Core.Flags.LogDebug {
		e.Core.Log.NewEvent(msg, glog.LogEnemyEvent, -1).Write("target", e.Key()).Write("monster", b.Name).Write("hp", math.Round(b.hp)).Write("gauge", b.g).Write("active", b.active).Write("phase", b.Phase)
	}
}
func (b *encounter) hurt(e *Enemy, mult float64, el a.Element) {
	if ai := e.behavior; ai != nil {
		// Periodic legacy damage is replaced by the authored patterns. A reflected
		// contact is a separate mechanic, not a second scheduled swing.
		if b.Rule == "turtle" && b.active && b.stage == 1 {
			ai.reaction(e, "雷棘反击", a.Electro, 5, mult, true)
		}
		return
	}
	if b.Hurt <= 0 || mult <= 0 || e.Petrified() {
		return
	}
	i := e.Core.Player.Active()
	ai := info.AttackInfo{ActorIndex: i, Abil: b.Name, FromEnemy: true, DamageSrc: e.Key(), Element: el, FlatDmg: b.Hurt * mult * e.EnemyATKMultiplier(), IgnoreDefPercent: 1}
	ap := combat.NewSingleTargetHit(e.Core.Combat.Player().Key())
	ap.SkipTargets[info.TargettablePlayer] = false
	ap.SkipTargets[info.TargettableEnemy] = true
	ap.SkipTargets[info.TargettableGadget] = true
	e.Core.QueueAttack(ai, ap, -1, 0)
}
func (b *encounter) start(e *Enemy) {
	b.active = true
	b.g = b.Gate
	b.expire = e.Core.F + b.Period
	b.bank = 0
	b.stage = 0
	b.dominant = a.NoElement
	b.records = [12]float64{}
	switch b.Rule {
	case "tulpa", "ice":
		for _, c := range e.Core.Player.Chars() {
			switch x := c.Character.(type) {
			case interface{ LabRefillSpirit() }:
				x.LabRefillSpirit()
			case interface{ AddSerpentsSubtlety(string, float64) }:
				x.AddSerpentsSubtlety(b.Phase, 100)
			default:
				c.AddEnergy(b.Phase, c.EnergyMax)
			}
			if b.Rule == "tulpa" {
				c.ResetActionCooldown(action.ActionSkill)
				c.ResetActionCooldown(action.ActionBurst)
			}
		}
		if b.Rule == "tulpa" {
			b.note(e, "洪流环击 · 刷新战技、爆发冷却并回能")
		} else {
			b.note(e, "冰霰骤袭 · 补充爆发资源")
		}
	case "debt":
		for _, c := range e.Core.Player.Chars() {
			c.ModifyHPDebtByRatio(.15)
		}
	case "gecko":
		for _, c := range e.Core.Player.Chars() {
			c.ModifyHPByRatio(-.12)
		}
	case "turtle":
		b.g = 0
	case "dragon", "copper", "eye":
		b.immune = a.NoElement
	case "anchor":
		b.g = b.Gate * .5
	case "hunt":
		if !e.behavior.usesHunt() {
			b.hp = max(1, b.hp-b.HP*.05)
		}
	}
	b.note(e, "进入 · "+b.Phase)
}
func (b *encounter) end(e *Enemy, success bool) {
	if !b.active {
		return
	}
	f := e.Core.F
	b.active = false
	b.next = f + b.Window
	b.weakEnd = 0
	if success {
		b.weakEnd = b.next
		if b.Rule == "frost" {
			b.immune = a.NoElement
		}
		if b.Rule == "frost" && b.stage < 3 {
			b.immune = b.dominant
		}
		if b.Rule == "carve" {
			b.stacks = min(b.stacks+1, 3)
		}
		if b.Rule == "dodge" {
			b.stacks = 1
		}
		if b.Rule == "trial" {
			b.stacks = min(b.stage, 10)
		}
		b.note(e, "机制解除 · 输出窗口")
	} else {
		switch b.Rule {
		case "turtle":
			if b.stage == 0 {
				b.next = f + 1
				return
			}
			b.expire = f + b.Period
			b.active = true
			return
		case "dragon", "copper", "frost", "eye":
			b.immune = b.dominant
			if b.Rule == "eye" {
				b.immune = a.NoElement
			}
			b.note(e, "适应元素 · "+b.immune.String())
		case "hunt", "pot", "ghost", "aid", "tulpa":
			if b.Rule == "hunt" && e.behavior != nil {
				break
			}
			b.hp = min(b.HP, b.hp+.10*b.HP)
			b.note(e, "目标恢复生命")
		case "tree":
			b.g = b.Gate
			b.expire = f + b.Period
			b.active = true
			b.note(e, "扎根完成 · 护罩重建")
			return
		case "void", "seed":
			b.note(e, "蓄力未打断 · 致命攻击判定")
		case "anchor":
			b.stage = 1
			b.active = true
			b.g = b.Gate
			b.Rule = "rush"
			b.expire = f + b.Period
			b.note(e, "豪胆已满 · 奋勇护盾")
			return
		case "rush":
			b.Rule = "anchor"
		case "bond":
			e.Core.Player.ActiveChar().ModifyHPDebtByRatio(.3)
		}
		b.bank = 0
		b.note(e, "阶段结束 · "+b.Phase)
		if e.behavior != nil {
			e.behavior.failed(e, b.Rule)
		} else {
			b.hurt(e, 1, a.Physical)
		}
	}
}
func (b *encounter) tick(e *Enemy) {
	f := e.Core.F
	if f < 0 {
		return
	}
	if !b.started {
		b.started = true
		b.idx = int(e.Key()) - 1
		if b.idx > 0 && b.idx < len(b.TargetHP) && b.TargetHP[b.idx] > 0 {
			b.HP = b.TargetHP[b.idx]
			b.hp = b.HP
		}
		b.note(e, "开始挑战")
		if b.Rule == "heal" || b.Rule == "gecko" {
			e.Core.Events.Subscribe(event.OnHeal, func(args ...any) {
				if !b.active || b.dead {
					return
				}
				healed, _ := args[2].(float64)
				if b.Rule == "heal" {
					b.g -= max(healed, 0)
				} else if healed > 0 {
					b.stage = 1
				}
			}, fmt.Sprint("labheal", e.Key()))
		}
	}
	if b.dead {
		if b.Rule == "pair" && f-b.deathFrame >= 600 {
			for _, other := range e.Core.Combat.Enemies() {
				if ex, ok := other.(*Enemy); ok && ex.lab != nil && !ex.lab.dead {
					b.dead = false
					b.hp = .5 * b.HP
					if e.behavior != nil {
						e.behavior = e.behavior.fresh()
					}
					b.note(e, "双生目标未同时击破 · 复苏")
					break
				}
			}
		}
		return
	}
	if b.weakEnd > 0 && f >= b.weakEnd {
		b.weakEnd = 0
		b.note(e, "输出窗口结束")
	}
	if !b.active && f >= b.next {
		b.start(e)
	}
	if b.Rule == "water" || b.Rule == "tulpa" {
		if e.GetAuraDurability(info.ReactionModKeyHydro) < 30 {
			e.SetAuraDurability(info.ReactionModKeyHydro, 50, 0)
		}
	}
	for b.manual < len(b.Manual) && b.Manual[b.manual] < f {
		b.manual++
	}
	if !b.active {
		return
	}
	if f >= b.expire {
		b.end(e, false)
		return
	}
	if f%60 == 0 {
		switch b.Rule {
		case "turtle":
			if b.stage == 0 {
				b.g = max(0, b.g-1)
			}
		case "armor":
			if f-b.last > 120 {
				b.g = min(b.Gate, b.g+.04*b.Gate)
			}
		case "anchor":
			b.g += b.Gate * 30 / float64(b.Period)
			if b.g >= b.Gate {
				b.end(e, false)
				return
			}
		case "gravity":
			b.stage++
			if f%240 == 0 {
				b.hurt(e, 1+float64(b.stage)*.15, a.Geo)
			}
		case "bubble":
			if e.behavior == nil || e.Pos().Distance(e.Core.Combat.Player().Pos()) <= 5 {
				if e.behavior != nil && e.Core.Player.ActiveChar().Energy <= 0 {
					e.behavior.reaction(e, "水罩汲取", a.Hydro, 5, .35, true)
				} else {
					e.Core.Player.ActiveChar().ConsumeEnergyPartial(0, 3)
				}
			}
		case "pulse":
			if f%180 == 0 {
				b.hurt(e, 1, a.Physical)
			}
		case "trio":
			if f%240 == 0 {
				b.hurt(e, .5, []a.Element{a.Cryo, a.Electro, a.Pyro}[b.idx%3])
			}
		case "bond":
			if f%180 == 0 {
				e.Core.Player.ActiveChar().ModifyHPDebtByRatio(.1)
				b.hurt(e, .4, a.Cryo)
			}
		case "gravitywave":
			if f%180 == 0 {
				b.hurt(e, 1, a.Geo)
			}
		case "debt":
			for _, c := range e.Core.Player.Chars() {
				c.ModifyHPDebtByRatio(.02)
			}
		case "cannon":
			b.g -= .25
		case "barrage":
			if f%120 == 0 {
				b.hurt(e, .25, a.Cryo)
			}

		case "freeze":
			if f-b.last >= 180 {
				b.stage = 1
			}
		}
	}
	if b.manual < len(b.Manual) && f >= b.Manual[b.manual] {
		due := b.Manual[b.manual]
		b.manual++
		if f == due {
			b.g--
			b.stage++
			switch b.Rule {
			case "divecrab", "diveray", "diveball", "divesonar", "divejelly":
				ai := info.AttackInfo{ActorIndex: e.Core.Player.Active(), Abil: "水下交互", AttackTag: t.AttackTagNone, Element: a.Physical, FlatDmg: 1, IgnoreDefPercent: 1, SourceIsSim: true}
				e.Core.QueueAttack(ai, combat.NewSingleTargetHit(e.Key()), -1, 0)
			case "counter", "trial", "duo":
				b.bank += b.HP * b.Return
			case "root", "tree", "spore", "pot", "giant", "aid", "puppet", "ghost", "hat":
				b.g -= b.Gate / 4
			case "tulpa":
				b.g -= b.Gate / 2
			case "cannon", "array":
				b.g -= b.Gate / 4
			case "dodge":
				b.g = 0
				b.stacks++
			}
			b.note(e, "手动交互 · "+b.Phase)
			if b.Rule == "counter" {
				b.g = 0
			}
		}
	}
	if b.g <= 0 && b.Rule != "turtle" && b.Rule != "hit" {
		b.end(e, true)
	}
}
func (b *encounter) resist(el a.Element) float64 {
	if b.dead {
		return 0
	}
	if b.Rule == "carve" {
		v := -.12 * float64(b.stacks)
		if el == a.Anemo {
			v *= 2
		}
		return b.Armor + v
	}
	if b.weakEnd > 0 {
		if b.Rule == "lava" && el == a.Pyro {
			return .6
		}
		if b.Rule == "lion" && el != a.Cryo && el != a.Anemo {
			return 0
		}
		return -b.Weak
	}
	if !b.active {
		return 0
	}
	switch b.Rule {
	case "turtle":
		if b.stage == 0 {
			return 0
		}
	case "anchor", "gravity", "dragon", "copper", "hunt":
		return 0
	case "array":
		if el == a.Cryo || el == a.Electro {
			return 0
		}
	case "armor":
		if el == a.Electro {
			return 0
		}
	case "gecko":
		if el == a.Geo && b.stage == 0 {
			return b.Armor
		}
		return 0
	case "spore":
		if el == a.Anemo {
			return -b.Weak
		}
	case "freeze":
		if b.stage == 0 {
			return 0
		}
	}
	return b.Armor
}
func (b *encounter) hit(e *Enemy, at *info.AttackEvent, d float64, evt glog.Event) float64 {
	ai := at.Info
	el, tag := ai.Element, ai.AttackTag
	f := e.Core.F
	unit := b.application
	b.application = 0
	if b.dead {
		return 0
	}
	if strings.HasPrefix(b.Rule, "dive") {
		if !ai.SourceIsSim || ai.Abil != "水下交互" {
			return 0
		}
		if at.Rule != nil {
			at.Rule.After = b.HP * b.Return
		}
		d = min(b.hp, b.HP*b.Return)
		b.hp -= d
		if b.hp <= 0 {
			b.dead = true
			b.deathFrame = f
			b.note(e, "击破目标")
		}
		if e.Core.Flags.LogDebug {
			evt.Write("raw_hit", d).Write("enemy_hp", b.hp).Write("enemy_gauge", b.g).Write("enemy_phase", b.active)
		}
		return d
	}
	if d <= 0 {
		return 0
	}
	raw := d
	if (el == a.Hydro && (b.Rule == "water" || b.Rule == "tulpa")) || (b.immune != a.NoElement && b.immune == el) {
		if at.Lab != nil {
			at.Lab.Immune = true
		}
		d = 0
	}
	if b.weakEnd > 0 && b.Rule == "trial" {
		d *= 1 + .5*float64(b.stacks)
	}
	if b.Rule == "dodge" && b.stacks > 0 {
		d *= 3
		b.stacks = 0
	}
	if b.active {
		lunar, star := tag.IsLunar(), tag.IsStellar()
		ns := slices.Contains(ai.AdditionalTags, t.AttackTagNightsoul)
		ec := tag == t.AttackTagECDamage || tag == t.AttackTagReactionLunarCharge || tag == t.AttackTagDirectLunarCharged
		hard := el == a.Geo || ai.StrikeType == t.StrikeTypeBlunt || tag == t.AttackTagPlunge || tag == t.AttackTagOverloadDamage
		if el != a.Physical && el != a.NoElement {
			b.records[el] += d
			if b.records[el] > b.records[b.dominant] {
				b.dominant = el
			}
		}
		shield := false
		progress := 0.
		bank := d
		switch b.Rule {
		case "fire":
			if el == a.Hydro {
				progress = unit * 2
			} else if el == a.Electro || el == a.Cryo {
				progress = unit * .5
			}
		case "ice", "coffin":
			shield = true
			if el == a.Pyro {
				progress = 2 * unit
			} else if el == a.Electro || hard {
				progress = math.Max(.5, unit)
			}
			if b.Rule == "coffin" && star {
				b.stage = 1
			}
			if b.stage == 1 {
				progress += d / 35000
			}
		case "rings":
			shield = true
			if (b.stage == 0 && (el == a.Cryo || el == a.Pyro || el == a.Dendro)) || (b.stage == 1 && el == a.Hydro) || (b.stage == 2 && (el == a.Cryo || el == a.Dendro)) {
				progress = unit
			}
		case "tulpa", "bubble":
			shield = true
			if el == a.Dendro {
				progress = 2 * unit
			} else if el == a.Cryo || el == a.Electro {
				progress = unit
			} else if el == a.Pyro {
				progress = .5 * unit
			}
		case "gravity":
			if tag == t.AttackTagPlunge {
				progress = 1
				b.stage = max(b.stage-1, 0)
				d *= 1.5
			}
		case "cannon":
			if ns {
				progress = 1
			}
		case "void":
			shield = true
			if el != a.Physical {
				progress = 1
				if ns {
					progress = 3
				}
			}
		case "lava":
			if el == a.Pyro {
				progress = 1
			} else if el == a.Cryo || el == a.Hydro {
				progress = -.5
			}
		case "rotor":
			if el == a.Cryo {
				progress = 1
			}
		case "duck", "hat", "armor", "disc":
			shield = b.Rule != "armor"
			progress = d
			if ec {
				progress *= 4
				bank *= 2
				b.last = f
			}
			if b.Rule == "disc" && !ec {
				progress = 0
			}
		case "frost":
			progress = 1
			if lunar {
				progress = 4
				b.stage++
			}
		case "abyss":
			shield = true
			progress = d
			if lunar {
				progress *= 3
			}
		case "gecko", "rock", "stomp":
			if b.Rule == "gecko" {
				shield = true
			}
			if hard {
				progress = 1
				if tag == t.AttackTagPlunge {
					progress = 2
				}
			}
		case "eye":
			if el != a.Physical && b.immune == a.NoElement {
				b.immune = el
				b.note(e, "记录元素 · "+el.String())
			}
			if el != b.immune && el != a.Physical {
				progress = 1
			}
			if ai.Amped {
				progress += 2
			}
		case "lion":
			if el == a.Cryo || el == a.Anemo {
				progress = 1
			}
			if star {
				progress = 3
			}
		case "anchor":
			if el == a.Electro {
				progress = 1
				if star {
					progress = 4
				}
			}
		case "rush":
			shield = true
			progress = d / 30000
			if el == a.Electro && star {
				bank *= 2
			}
		case "turtle":
			if b.stage == 0 {
				b.g++
				if b.g >= b.Gate {
					b.g = 32
					b.stage = 1
					b.note(e, "展开雷棘护罩")
				}
			} else {
				if el == a.Pyro || el == a.Cryo || el == a.Dendro {
					progress = unit
				}
				if f-b.last >= 60 {
					b.hurt(e, .35, a.Electro)
					b.last = f
				}
			}
		case "electro":
			shield = true
			if el == a.Pyro || el == a.Cryo || el == a.Dendro {
				progress = unit
			}
		case "seed":
			shield = true
			if tag == t.AttackTagBloom || tag == t.AttackTagBountifulCore || tag == t.AttackTagHyperbloom || tag == t.AttackTagBurgeon {
				progress = 1
			}
		case "debt", "ghost", "spore", "tree", "aid", "root", "giant", "pot", "puppet":
			progress = d
			shield = true
		case "wolf":
			shield = true
			if tag == t.AttackTagSwirlPyro || tag == t.AttackTagSwirlElectro {
				progress = 1
			}
			if el == a.Pyro || el == a.Anemo {
				bank *= 1.5
			}
		case "array":
			shield = true
			if tag == t.AttackTagSuperconductDamage || tag == t.AttackTagDirectStellarConduct {
				progress = 2
				bank *= 2
			} else if el == a.Cryo || el == a.Dendro {
				progress = unit
			}
		case "carve":
			if star {
				progress = 1
			}
		case "hunt":
			if e.Core.Player.ActiveChar().CurrentHPDebtRatio() > 0 {
				progress = 1
			}
		case "blast":
			if f-b.last > 120 {
				b.hurt(e, .55, a.Pyro)
				b.hurt(e, .45, a.Electro)
				b.last = f
			}
		case "pair":
			if el == a.Cryo || el == a.Pyro {
				progress = unit
			}
		case "trio":
			if b.idx == 0 && el == a.Pyro || b.idx == 1 && el == a.Cryo || b.idx == 2 && el == a.Hydro {
				progress = unit * 2
			}
		case "duo":
			if b.g > 0 {
				d *= .35
			}
		case "dodge":
			shield = true
		case "timed":
			if el == a.Pyro {
				progress = unit
			}
		case "gravitywave":
			if hard {
				progress = 1
			}
			if tag == t.AttackTagPlunge {
				progress = 3
			}
		case "counter", "trial", "divecrab", "diveray", "diveball", "divesonar", "divejelly":
			shield = true
		case "charge":
			if hard || ai.PoiseDMG > 0 {
				progress = 1
			}
		case "fly", "dragon", "copper":
			if ai.HitWeakPoint || ai.StrikeType == t.StrikeTypePierce {
				progress = 1
			}
		case "torch":
			if el == a.Pyro {
				progress = unit
			}
		case "freeze":
			if e.GetAuraDurability(info.ReactionModKeyFrozen) > 0 {
				progress = 1
			}
		case "reflect":
			i := e.Core.Player.Active()
			if e.behavior == nil && e.Core.Player.Shields.CharacterIsShielded(i, i) && f-b.last >= 30 {
				progress = 1
				b.last = f
			}
		case "thorn":
			if tag == t.AttackTagExtra {
				progress = 1
			}
		case "fungus":
			if el == a.Hydro || el == a.Electro {
				progress = unit
			}
		case "prism":
			if tag.IsReaction() || ai.Amped || ai.Catalyzed {
				progress = 1
			}
		case "slash":
			if el == a.Hydro || el == a.Cryo {
				progress = unit
			}
		case "water":
			if f-b.last >= 240 {
				b.hurt(e, 1, a.Hydro)
				b.last = f
			}
		}
		b.g = math.Min(b.Gate+32, b.g-progress)
		if shield {
			if at.Lab != nil {
				at.Lab.Shielded = true
			}
			if at.Report != nil {
				at.Report.Absorbed = max(0, d)
			}
			if !strings.HasPrefix(b.Rule, "dive") && b.Rule != "trial" && b.Rule != "counter" && b.Rule != "dodge" {
				b.bank += bank
			}
			d = 0
		}
		if b.g <= 0 && (b.Rule != "turtle" || b.stage != 0) {
			if b.Rule == "rings" && b.stage < 2 {
				b.stage++
				b.g = b.Gate
				b.note(e, "切换元素护罩")
			} else {
				if b.Rule == "rush" {
					b.Rule = "anchor"
				}
				if b.Rule == "eye" {
					b.immune = a.NoElement
				}
				b.end(e, true)
			}
		}
	}
	if !b.active && b.bank > 0 {
		if b.Rule == "duo" || b.Rule == "counter" || b.Rule == "trial" {
			d += b.bank
		} else {
			d += b.bank * b.Return
		}
		b.bank = 0
	}
	if at.Rule != nil {
		at.Rule.After = d
	}
	d = min(d, b.hp)
	b.hp -= d
	if b.hp <= 0 {
		b.dead = true
		b.deathFrame = f
		b.note(e, "击破目标")
	}
	if e.Core.Flags.LogDebug {
		evt.Write("raw_hit", raw).Write("enemy_hp", b.hp).Write("enemy_gauge", b.g).Write("enemy_phase", b.active)
	}
	return d
}

// LabFrame returns current enemy state, including frames with no hits.
func (e *Enemy) targetFrame() []any {
	row := []any{e.Key(), e.ActiveAuraString()}
	if e.phase != nil {
		return e.phase.frame(e, row)
	}
	b := e.lab
	if b == nil {
		return row
	}
	state, until := "常态", b.next
	if b.dead {
		state = "已击破"
		until = 0
	} else if b.active {
		state = b.Phase
		until = b.expire
	} else if b.weakEnd > 0 {
		state = "输出窗口"
		until = b.weakEnd
	}
	immune := ""
	if b.immune != a.NoElement {
		immune = b.immune.String()
	}
	return append(row, math.Round(b.hp*100)/100, math.Round(b.g*1000)/1000, state, max(until-e.Core.F, 0), immune, b.stage, math.Round(b.bank))
}
