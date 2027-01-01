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
	Rule, Name, Phase, Mode             string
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
	duck                                                                *duckMember
	started, active, dead                                               bool
	hp, g, bank                                                         float64
	weakEnd, next, expire, stage, idx, last, manual, stacks, deathFrame int
	dominant, immune, adapted, resisted                                 a.Element
	recoil                                                              float64
	shares                                                              [4]float64
	wave                                                                waveState
	records                                                             [12]float64
	torrents                                                            []a.Element
	absorbed                                                            float64
}

func newEncounter() *encounter {
	if spec.Rule == "" || spec.HP <= 0 || spec.Gate <= 0 || spec.Period <= 0 {
		return nil
	}
	return &encounter{labSpec: spec, hp: spec.HP, next: spec.Start, last: -900}
}

// Bind HP before the initial frame is captured. The first slot's HP can be
// overridden independently in a plan. Duck reserves are initialized by bindDucks.
func (b *encounter) bindSlot(index int) {
	b.idx = index
	if index > 0 && index < len(b.TargetHP) && b.TargetHP[index] > 0 {
		b.HP = b.TargetHP[index]
		b.hp = b.HP
	}
}

// Early plans used a 999-hit sentinel to keep the core closed. Those plans
// still use the 25% health trigger. New thresholds are percentages of max HP.
func (b *encounter) dragonStep() float64 {
	if b.Gate <= 0 || b.Gate >= 100 {
		return 25
	}
	return b.Gate
}

func (b *encounter) dragonHit(e *Enemy, el a.Element, lost float64) {
	// Split a hit crossing several thresholds. The part in the next segment
	// must be counted there, and a lethal blow must never queue a new move.
	for lost > 0 && b.hp > 0 {
		part := min(lost, b.HP*b.g/100)
		if el >= a.Pyro && el <= a.Geo {
			b.records[el] += part
			if b.records[el] > b.records[b.dominant] {
				b.dominant = el
			}
		}
		b.g -= part / b.HP * 100
		lost -= part
		if b.g > 1e-8 {
			break
		}
		// Only the following flood inherits the newly selected element.
		if b.stage == 2 {
			b.torrents = append(b.torrents, b.resisted)
		} else {
			b.adapted, b.stage = b.resisted, 2
			b.expire = e.Core.F + b.Window
		}
		b.resisted, b.g = b.dominant, b.dragonStep()
		b.dominant, b.records = a.NoElement, [12]float64{}
		b.note(e, "能量洪流 · 提高抗性 "+b.resisted.String())
	}
}

// A lethal countdown is a direct HP loss, never a second hit after a
// scripted move. In observation mode keep the failure event without damage.
func (b *encounter) fatal(e *Enemy) {
	c, ai := e.Core, e.behavior
	who := c.Player.Active()
	if who < 0 || c.Player.Fallen(who) || (ai == nil && b.Hurt <= 0) {
		return
	}
	amount := c.Player.ByIndex(who).CurrentHP()
	if ai == nil {
		c.Player.Drain(info.DrainInfo{ActorIndex: who, Abil: b.Phase, Amount: amount})
		return
	}
	m := BehaviorMove{Node: ai.profile.Node, Name: b.Phase + " · 蓄力完成", Element: a.NoElement}
	x := behaviorCast{start: c.F, part: 1, m: &m, origin: e.Pos(), aim: c.Combat.Player().Pos(), detached: true}
	r := &info.HostileReceipt{Actor: who}
	if ai.party.settings.Damage <= 0 {
		ai.note(e, &x, "仅判定", "蓄力未打断", r)
		return
	}
	r.Amount = amount
	r.Lost = c.Player.Drain(info.DrainInfo{ActorIndex: who, Abil: m.Name, Amount: amount})
	ai.note(e, &x, "生命流失", "蓄力未打断", r)
}

// Finish only the flood actually in progress. A cancelled cast on a defeated
// dragon must not put it back on the ground or restart the flight timer.
func (b *encounter) finishTorrent(e *Enemy) {
	if b.dead || !b.active || b.Rule != "dragon" || b.stage != 2 {
		return
	}
	if len(b.torrents) > 0 {
		b.adapted, b.torrents = b.torrents[0], b.torrents[1:]
		b.expire = e.Core.F + b.Window
		b.note(e, "连续释放 · 能量洪流")
		return
	}
	b.stage = 0
	b.expire = e.Core.F + b.Period
	b.note(e, "能量洪流结束 · 地面巡行")
}

func (b *encounter) note(e *Enemy, msg string) {
	if e.Core.Flags.LogDebug {
		line := e.Core.Log.NewEvent(msg, glog.LogEnemyEvent, -1).Write("target", e.Key()).Write("monster", b.Name).Write("hp", math.Round(b.hp)).Write("gauge", b.g).Write("active", b.active).Write("phase", b.phaseName())
		if b.duck != nil {
			line.Write("duck_slot", b.idx+1).Write("duck_wave", b.duck.group.wave)
		}
		if b.Rule == "anchor" {
			line.Write("barrier_hp", b.wave.shield).Write("pending_backlash", min(b.bank, b.HP*.15)).Write("courage_max", b.Gate)
		}
	}
}

// Names are presentation only. Move selection uses the numeric stage.
func (b *encounter) phaseName() string {
	if b.duck != nil {
		return b.duck.label
	}
	switch b.Rule {
	case "anchor":
		return b.waveName()
	case "dragon":
		return [...]string{"地面巡行", "升空巡行", "能量洪流"}[min(b.stage, 2)]
	case "rings":
		return [...]string{"雷元素护罩", "火元素护罩", "水元素护罩"}[min(b.stage, 2)]
	case "fungus":
		return [...]string{"枯焦", "常态", "活化"}[min(b.stage, 2)]
	case "armor":
		return [...]string{"第一层护盾", "第二层护盾", "第三层护盾"}[min(b.stage, 2)]
	case "lion":
		if b.stage == 0 {
			return "唤雷 · 雷元素护罩"
		}
		return "驱风 · 风涡"
	case "smolder":
		if b.stage == 1 {
			return "过度燃烧"
		}
	case "turtle":
		if b.stage == 1 {
			return "雷棘护罩"
		}
		return "雷棘积累"
	case "lava":
		if b.stage == 1 {
			return "熔焰之龙"
		}
	case "coffin":
		if b.stage == 1 {
			return "冰棺 · 冰元素屏障"
		}
	case "trio":
		return [...]string{"冰铳装甲", "雷锤装甲", "火铳装甲"}[b.idx%3]
	}
	return b.Phase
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
	b.shares = [4]float64{}
	b.absorbed = 0
	b.stage = 0
	b.dominant = a.NoElement
	b.records = [12]float64{}
	switch b.Rule {
	case "dragon":
		b.g = b.dragonStep()
	case "coffin":
		b.stacks++
	case "lava", "fungus", "smolder":
		b.stacks = 0
	case "lion":
		if b.stacks == 1 {
			b.stage, b.g = 1, 3
			b.expire = e.Core.F + 14*60
			b.stacks = 0
		}
	case "armor":
		b.last = e.Core.F - 121
		b.stacks = 0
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
	case "copper", "eye", "frost":
		b.immune = a.NoElement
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
		switch b.Rule {
		case "bubble":
			e.SetAuraDurability(info.ReactionModKeyHydro, 0, 0)
		case "lava":
			e.SetAuraDurability(info.ReactionModKeyPyro, 0, 0)
		case "lion":
			if b.stage == 0 {
				b.stacks = 1
			} else {
				b.next = f + 16*60
				b.weakEnd = b.next
			}
		case "armor":
			b.stacks = 1
			b.stage = 0
			b.next = b.weakEnd + 60*60
		case "coffin":
			b.next = b.weakEnd + b.Period
		case "eye":
			b.immune = a.NoElement
		}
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
		b.shares = [4]float64{}
		switch b.Rule {
		case "armor":
			b.stage, b.g = 3, 0
			if e.behavior != nil {
				e.behavior.cancel(e, "雷矩套件启动")
			}
			b.note(e, "护盾未破 · 启动雷矩套件")
		case "turtle":
			if b.stage == 0 {
				b.next = f + 1
				return
			}
			b.expire = f + b.Period
			b.active = true
			return
		case "copper", "frost", "eye":
			b.immune = b.dominant
			if b.Rule == "eye" {
				b.immune = a.NoElement
			}
			b.note(e, "适应元素 · "+b.immune.String())
		case "hunt", "pot", "ghost", "aid", "coffin":
			if b.Rule == "hunt" && e.behavior != nil {
				break
			}
			if b.Rule == "coffin" {
				// A second coffin follows a successful first break only.
				b.next = math.MaxInt
			}
			b.hp = min(b.HP, b.hp+.10*b.HP)
			b.note(e, "目标恢复生命")
		case "tree":
			b.g = b.Gate
			b.expire = f + b.Period
			b.active = true
			b.note(e, "扎根完成 · 护罩重建")
			return
		case "void", "seed", "tulpa", "ice":
			if b.Mode != "W9" {
				if b.Rule == "seed" {
					b.stage = 1
				}
				b.bank = 0
				b.note(e, "蓄力未打断 · 致命攻击判定")
				b.fatal(e)
				return
			}
		case "bond":
			e.Core.Player.ActiveChar().ModifyHPDebtByRatio(.3)
		}
		b.bank = 0
		b.note(e, "阶段结束 · "+b.Phase)
		if e.behavior != nil {
			e.behavior.failed(e, b.Rule)
		} else if b.Rule == "coffin" {
			b.hurt(e, 2, a.Cryo)
		} else {
			b.hurt(e, 1, a.Physical)
		}
	}
}
func (b *encounter) tick(e *Enemy) {
	if b.duck != nil {
		if b.idx == 0 {
			b.duck.group.tick()
		}
		return
	}
	f := e.Core.F
	if f < 0 {
		return
	}
	if !b.started {
		b.started = true
		if b.Rule == "anchor" {
			b.initWave(e)
		}
		b.note(e, "开始挑战")
		if b.Rule == "coffin" {
			b.note(e, "进入 · 常态")
		}
		if b.Rule == "heal" || b.Rule == "gecko" {
			e.Core.Events.Subscribe(event.OnHeal, func(args ...any) {
				if !b.active || b.dead {
					return
				}
				healed, _ := args[2].(float64)
				overheal, _ := args[3].(float64)
				healed = max(0, healed-overheal)
				if b.Rule == "heal" {
					b.g = max(0, b.g-healed)
					if b.g == 0 {
						b.end(e, true)
					}
				} else if who, ok := args[1].(int); ok && healed > 0 && who == e.Core.Player.Active() &&
					e.Core.Player.ByIndex(who).CurrentHP() >= e.Core.Player.ByIndex(who).MaxHP()-1e-6 {
					b.stage = 1
				}
			}, fmt.Sprint("labheal", e.Key()))
		}
	}
	if b.dead {
		if b.Rule == "pair" && f-b.deathFrame >= b.Window {
			for _, other := range e.Core.Combat.Enemies() {
				if ex, ok := other.(*Enemy); ok && ex.lab != nil && ex.lab.Rule == "pair" && !ex.lab.dead {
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
	if b.Rule == "anchor" {
		b.tickWave(e)
		return
	}
	if b.weakEnd > 0 && f >= b.weakEnd {
		b.weakEnd = 0
		b.note(e, "输出窗口结束")
	}
	if !b.active && f >= b.next && (b.Rule != "coffin" || b.stacks < 2 && b.hp <= b.HP*.8) {
		b.start(e)
	}
	if b.Rule == "water" || b.Rule == "tulpa" || b.Rule == "bubble" && b.active {
		if e.GetAuraDurability(info.ReactionModKeyHydro) < 30 {
			e.SetAuraDurability(info.ReactionModKeyHydro, 50, 0)
		}
	}
	if b.active && b.Rule == "lava" && b.stage == 1 && e.GetAuraDurability(info.ReactionModKeyPyro) < 30 {
		e.SetAuraDurability(info.ReactionModKeyPyro, 50, 0)
	}
	for b.manual < len(b.Manual) && b.Manual[b.manual] < f {
		b.manual++
	}
	if !b.active {
		return
	}
	// Cineas' field lasts until the armor breaks. Its drain runs on the
	// original deployment clock, even across a nominal period boundary.
	if f >= b.expire && b.Rule != "bubble" {
		switch b.Rule {
		case "dragon":
			if b.stage == 2 {
				// The action completion callback normally owns this transition.
				// Keep the clock for legacy plans and custom profiles without a flood.
				if e.behavior == nil || e.behavior.current == nil || e.behavior.current.m.Stage != 3 {
					b.finishTorrent(e)
				}
			} else {
				if b.stage == 0 {
					b.stage = 1
					b.note(e, "长时间未释放洪流 · 升空")
				}
				b.expire = f + b.Period
			}
		case "lava", "smolder", "turtle", "pair", "wolfSpirit", "wolf":
			// Persistent gauges never turn into a free damage window on timeout.
			b.expire = f + b.Period
		case "fungus":
			if b.stage == 2 {
				b.stage, b.stacks, b.g = 0, 0, b.Gate*.5
				b.note(e, "活化结束 · 枯焦")
			}
			b.expire = f + b.Period
		case "lion":
			if b.stage == 0 {
				b.expire = f + b.Period
			} else {
				b.end(e, false)
				return
			}
		default:
			b.end(e, false)
			return
		}
	}
	elapsed := b.Period + f - b.expire
	if b.Rule == "bubble" && elapsed > 0 && elapsed%30 == 0 && e.Pos().Distance(e.Core.Combat.Player().Pos()) <= 6.5 {
		who := e.Core.Player.Active()
		if who >= 0 && !e.Core.Player.Fallen(who) {
			if e.behavior != nil {
				e.behavior.siphon(e, who, "水罩汲取", 10, .1, 100)
			} else {
				c := e.Core.Player.ByIndex(who)
				paid := min(10., max(0., c.Energy))
				if paid > 0 {
					c.AddEnergy("西尼阿斯 · 水罩汲取", -paid)
				}
				if paid < 10 && b.Hurt > 0 {
					loss := (.1*c.MaxHP() + 100) * (1 - paid/10)
					e.Core.Player.Drain(info.DrainInfo{ActorIndex: who, Abil: "西尼阿斯 · 水罩汲取", Amount: loss})
				}
			}
		}
	}
	if b.Rule == "gravity" && elapsed > 0 && elapsed%300 == 0 {
		b.stage++
		b.hurt(e, 1+float64(b.stage)*.15, a.Geo)
	}
	if b.Rule == "fungus" && b.stage == 1 && elapsed > 0 && elapsed%60 == 0 {
		b.g = max(0, b.g-1)
		if b.g == 0 {
			b.stage, b.stacks, b.g = 0, 0, b.Gate
			b.note(e, "能量耗尽 · 枯焦")
		}
	}
	if f%60 == 0 {
		switch b.Rule {
		case "turtle":
			if b.stage == 0 && b.Mode != "W9" {
				b.g = max(0, b.g-4)
			}
		case "armor":
			if f-b.last > 120 {
				b.g = min(b.Gate, b.g+.04*b.Gate)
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
	for b.active && b.manual < len(b.Manual) && f >= b.Manual[b.manual] {
		due := b.Manual[b.manual]
		b.manual++
		if f == due {
			switch b.Rule {
			case "divecrab", "diveray", "diveball", "divesonar", "divejelly":
				b.g--
				ai := info.AttackInfo{ActorIndex: e.Core.Player.Active(), Abil: "水下交互", AttackTag: t.AttackTagNone, Element: a.Physical, FlatDmg: 1, IgnoreDefPercent: 1, SourceIsSim: true}
				e.Core.QueueAttack(ai, combat.NewSingleTargetHit(e.Key()), -1, 0)
			case "counter", "trial", "duo":
				b.g--
				b.stage++
				b.bank += b.HP * b.Return
			case "root", "tree", "spore", "pot", "giant", "aid", "puppet", "ghost", "hat", "cannon", "array":
				b.g -= b.Gate / 4
			case "tulpa":
				b.g -= b.Gate / 2
			case "dragon", "rings", "lava", "smolder", "fungus", "turtle", "armor", "pair":
				continue
			case "lion":
				if b.stage == 0 || b.expire-f > 9*60 {
					continue
				}
				b.g--
			case "dodge":
				b.g = 0
				b.stacks++
			default:
				b.g--
			}
			b.g = max(b.g, 0)
			b.note(e, "手动交互 · "+b.Phase)
			if b.Rule == "counter" {
				b.g = 0
			}
			if b.g == 0 {
				break
			}
		}
	}
	if b.g <= 0 && b.Rule != "turtle" && b.Rule != "hit" {
		if b.Rule == "wolf" || b.Rule == "ice" || b.Rule == "coffin" || b.Rule == "array" {
			b.recoil = b.breakElemental(e)
			b.payBack(e, e.Core.Player.Active())
		} else {
			b.end(e, true)
		}
	}
}
func (b *encounter) resist(el a.Element) float64 {
	if b.dead {
		return 0
	}
	if b.duck != nil {
		return b.duckResist(el)
	}
	if b.Rule == "dragon" {
		if el != a.NoElement && el == b.resisted {
			if b.Armor == 0 && b.Gate == 999 {
				return 2
			}
			return b.Armor
		}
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
		switch b.Rule {
		case "armor":
			if el == a.Electro {
				return -b.Weak - .6
			}
		case "lion":
			switch el {
			case a.Anemo:
				return -b.Weak - 1
			case a.Cryo:
				return -b.Weak - .6
			case a.Electro:
				return -b.Weak - .4
			}
		case "rotor":
			if el == a.Cryo {
				return -b.Weak - .4
			}
			return .2 - b.Weak
		case "wolfSpirit":
			if el == a.Anemo {
				return -b.Weak - .2
			}
		}
		return -b.Weak
	}
	if !b.active {
		if b.Rule == "armor" && b.stacks > 0 && el == a.Electro {
			return -.60
		}
		if b.Rule == "seed" && b.Mode != "W9" && b.stage == 1 {
			return b.Armor
		}
		return 0
	}
	switch b.Rule {
	case "lava":
		if b.stage == 1 && el != a.Pyro {
			return .35
		}
	case "smolder":
		if b.stage == 1 {
			return .6
		}
	case "fungus":
		if b.stage > 0 {
			return 0
		}
	case "hat":
		if el == a.Hydro || el == a.Electro {
			return 0
		}
	case "seed":
		return 0
	case "turtle":
		if b.stage == 0 {
			return 0
		}
	case "anchor":
		if el == a.Electro {
			return .2
		}
		return b.Armor
	case "gravity", "copper", "hunt":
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
func (b *encounter) fungusHit(e *Enemy, el a.Element) {
	f := e.Core.F
	if el == a.Pyro {
		b.stage, b.stacks, b.g, b.expire = 0, 0, b.Gate, f+b.Period
		b.note(e, "火伤清空能量 · 枯焦")
		return
	}
	switch b.stage {
	case 0:
		if el == a.Dendro {
			b.g--
			if b.g <= 0 {
				b.stage, b.g, b.last, b.expire = 1, b.Gate, f-180, f+b.Period
				b.note(e, "草元素能量充满 · 常态")
			}
		}
	case 1:
		if el == a.Dendro {
			b.g = min(b.Gate, b.g+1)
		}
		if el == a.Electro && f-b.last >= 180 {
			b.last = f
			b.stacks++
			if b.stacks == 3 {
				b.stage, b.expire = 2, f+b.Window
				b.note(e, "三次雷击 · 活化")
			}
		}
	}
}

// Aura-only attacks affect elemental gauges but never count as a damaging
// strike, apply HP loss themselves or borrow another attack's application.
func (b *encounter) applyOnly(e *Enemy, at *info.AttackEvent, unit float64) {
	if !b.active || b.dead || unit <= 0 {
		return
	}
	progress := b.elementProgress(at.Info.Element, unit)
	if progress <= 0 {
		return
	}
	b.g = max(0, b.g-progress)
	if b.g <= 1e-8 {
		b.g = 0
		b.recoil = b.breakElemental(e)
		b.payBack(e, at.Info.ActorIndex)
	}
	if e.behavior != nil && e.behavior.current != nil {
		e.behavior.check(e)
	}
}

func (b *encounter) elementProgress(el a.Element, unit float64) float64 {
	if unit <= 0 {
		return 0
	}
	var shield a.Element
	switch b.Rule {
	case "rings":
		shield = []a.Element{a.Electro, a.Pyro, a.Hydro}[min(b.stage, 2)]
	case "fire":
		shield = a.Pyro
	case "ice", "coffin":
		if b.Rule == "coffin" && b.stage > 0 {
			return 0
		}
		shield = a.Cryo
	case "bubble", "waterspout":
		shield = a.Hydro
	case "turtle":
		if b.stage == 0 {
			return 0
		}
		shield = a.Electro
	case "electro":
		shield = a.Electro
	case "lion":
		if b.stage == 0 {
			shield = a.Electro
		}
	case "trio":
		if b.idx < 3 && el == []a.Element{a.Pyro, a.Cryo, a.Hydro}[b.idx] {
			return unit * []float64{2, 1, .5}[b.idx]
		}
	case "timed", "torch":
		if el == a.Pyro {
			return unit
		}
	case "slash":
		if el == a.Hydro || el == a.Cryo {
			return unit
		}
	case "array":
		if el == a.Cryo || el == a.Dendro {
			return unit
		}
	}
	if shield == a.NoElement || el == shield {
		return 0
	}
	if el == a.Geo || el == a.Anemo {
		return unit * .5
	}
	switch shield {
	case a.Pyro:
		switch el {
		case a.Hydro:
			return unit * 2
		case a.Electro:
			return unit
		case a.Cryo:
			return unit * .5
		}
	case a.Cryo:
		if el == a.Pyro {
			return unit * 2
		}
		if el == a.Electro {
			return unit
		}
	case a.Electro:
		if el == a.Pyro || el == a.Cryo || el == a.Dendro {
			return unit
		}
		if el == a.Hydro {
			return .4 * unit
		}
	case a.Hydro:
		switch el {
		case a.Dendro:
			return unit * 2
		case a.Cryo:
			return unit
		case a.Electro:
			return .4 * unit
		case a.Pyro:
			return .5 * unit
		}
	}
	return 0
}

func (b *encounter) breakElemental(e *Enemy) float64 {
	if b.Rule == "coffin" || b.Rule == "wolf" {
		back := min(b.bank, b.HP*.4)
		if b.Rule == "coffin" {
			back = b.HP*b.Return + b.absorbed*.6
		}
		b.bank = 0
		b.end(e, true)
		return back
	}
	if b.Rule == "lion" && b.stage == 0 {
		back := b.bank
		b.bank = 0
		b.end(e, true)
		return back
	}
	if b.Rule == "rings" {
		back := min(b.bank*b.Return, b.HP*.125)
		b.bank = 0
		if b.stage < 2 {
			b.stage++
			b.g = 1.5 * b.Gate
			b.expire = e.Core.F + b.Period
			b.note(e, "切换元素护罩")
		} else {
			b.end(e, true)
		}
		return back
	}
	b.end(e, true)
	back := b.bank * b.Return
	b.bank = 0
	return back
}

func (b *encounter) hit(e *Enemy, at *info.AttackEvent, d, unit float64, evt glog.Event) float64 {
	ai := at.Info
	el, tag := ai.Element, ai.AttackTag
	f := e.Core.F
	if b.dead {
		return 0
	}
	if b.duck != nil {
		return b.duckHit(e, at, d, evt)
	}
	if strings.HasPrefix(b.Rule, "dive") {
		if !ai.SourceIsSim || ai.Abil != "水下交互" {
			return 0
		}
		d = b.HP * b.Return
		if at.Rule != nil {
			at.Rule.After = d
		}
		d = min(b.hp, d)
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
		b.applyOnly(e, at, unit)
		return 0
	}
	raw := d
	ringImmune := b.active && b.Rule == "rings" && el == []a.Element{a.Electro, a.Pyro, a.Hydro}[min(b.stage, 2)]
	if ringImmune || (el == a.Hydro && (b.Rule == "water" || b.Rule == "tulpa")) || (b.immune != a.NoElement && b.immune == el) {
		if at.Lab != nil {
			at.Lab.Immune = true
		}
		d = 0
	}
	if b.weakEnd > 0 && b.Rule == "trial" {
		d *= 1 + .5*float64(b.stacks)
	}
	if b.weakEnd > 0 && b.Rule == "waterspout" {
		d *= 2
	}
	if b.Rule == "dodge" && b.stacks > 0 {
		d *= 3
		b.stacks = 0
	}
	if b.Rule == "anchor" {
		d = b.waveHit(e, at, d, unit, evt)
	} else if b.active {
		lunar, star := tag.IsLunar(), tag.IsStellar()
		ns := slices.Contains(ai.AdditionalTags, t.AttackTagNightsoul)
		ec := tag == t.AttackTagECDamage || tag == t.AttackTagReactionLunarCharge || tag == t.AttackTagDirectLunarCharged
		hard := el == a.Geo || ai.StrikeType == t.StrikeTypeBlunt || tag == t.AttackTagPlunge || tag == t.AttackTagOverloadDamage
		if b.Rule != "dragon" && el >= a.Pyro && el <= a.Geo {
			b.records[el] += d
			if b.records[el] > b.records[b.dominant] {
				b.dominant = el
			}
		}
		shield := false
		progress := b.elementProgress(el, unit)
		recoil := 0.
		bank := d
		switch b.Rule {
		case "ice", "coffin":
			shield = true
			if b.Rule == "coffin" && star && b.stage == 0 {
				b.stage = 1
				b.absorbed = .15 * b.HP * min(1, b.g/b.Gate)
				b.g = b.absorbed
				b.note(e, "星烁转化 · 冰元素屏障")
			}
			if b.Rule == "coffin" && b.stage == 1 {
				b.screenHit(at, evt, d)
				progress = d
			} else if hard {
				progress = max(.5, progress)
			}
		case "rings", "waterspout", "electro":
			shield = true
		case "tulpa":
			shield = true
			progress = d
		case "skyfire":
			if tag == t.AttackTagPlunge {
				progress = 1
			}
		case "gravity":
			if tag == t.AttackTagPlunge {
				b.stage = max(b.stage-1, 0)
				d *= 1.5
			}
		case "cannon":
			if ns {
				progress = 1
			}
		case "void":
			shield = true
			if el >= a.Pyro && el <= a.Geo {
				progress = 1
				if ns {
					progress = 3
					bank *= 1.5
				}
			}
		case "lava":
			if el == a.Pyro {
				progress = 1
				if b.stage == 1 {
					// Two separate losses, each based on the HP then remaining.
					// Cooling and reheating must not award the halfway loss again.
					if b.stacks == 0 && b.g-progress <= .5*b.Gate {
						b.stacks = 1
						recoil += max(0, b.hp-d) * .15
					}
					if b.g-progress <= 0 {
						recoil += max(0, b.hp-d-recoil) * .15
					}
				}
			} else if el == a.Cryo || el == a.Hydro {
				b.g += .22 * b.Gate
				if b.stage == 1 && b.g > b.Gate {
					b.stage = 0
					b.g -= b.Gate
					e.SetAuraDurability(info.ReactionModKeyPyro, 0, 0)
					b.note(e, "冷却 · 岩之人")
				}
				b.g = min(b.g, b.Gate)
			}
		case "smolder":
			if b.stage == 0 {
				shield = true
				bank = 0
				if hard {
					progress = 1
				}
			} else if el == a.Pyro {
				progress = .7
			}
		case "rotor":
			if el == a.Cryo {
				progress = 1
			}
		case "armor":
			// Each layer is a separate damage shield, not extra boss HP.
			// Excess from the breaking hit cannot consume the next layer.
			shield, progress, bank = true, d, 0
			if ec {
				if b.Mode == "W9" || tag == t.AttackTagECDamage {
					progress *= 7
				} else {
					progress *= 3
				}
				b.last = f
			}
		case "hat", "disc":
			shield = true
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
			if b.stage == 0 {
				shield = true
				if star {
					progress = max(progress, .4*b.Gate)
				} else {
					bank *= b.Return
				}
			} else if b.expire-f <= 9*60 {
				if star {
					progress = b.g
				} else if unit > 0 && (el == a.Pyro || el == a.Hydro || el == a.Cryo || el == a.Electro) {
					progress = 1
				}
			}
		case "turtle":
			if b.stage == 0 {
				if b.Mode == "W9" {
					b.g++
				} else {
					b.g += 3
				}
				if b.g >= b.Gate {
					b.g = 32
					if b.Mode == "W9" {
						b.g = 16
					}
					b.stage = 1
					b.note(e, "展开雷棘护罩")
				}
			} else {
				if f-b.last >= 60 {
					b.hurt(e, .35, a.Electro)
					b.last = f
				}
			}
		case "seed":
			shield = true
			if tag == t.AttackTagBloom || tag == t.AttackTagBountifulCore || tag == t.AttackTagHyperbloom || tag == t.AttackTagBurgeon || tag == t.AttackTagDirectLunarBloom {
				progress = 1
			}
		case "debt", "ghost", "spore", "tree", "aid", "root", "giant", "pot", "puppet":
			progress = d
			shield = true
		case "wolf", "wolfSpirit":
			shield = b.Rule == "wolf"
			if tag == t.AttackTagSwirlPyro || tag == t.AttackTagSwirlElectro {
				progress = 1
				if tag == t.AttackTagSwirlPyro {
					progress = 2
				}
			}
			if shield {
				b.absorbed += d
				bank *= b.Return
				if el != a.Pyro && el != a.Anemo {
					bank /= 6
				}
				if b.absorbed >= 3*b.HP {
					progress = b.g
				}
			}
		case "array":
			shield = true
			if tag == t.AttackTagSuperconductDamage || tag == t.AttackTagDirectStellarConduct {
				progress = 2
				bank *= 2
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
		case "duo":
			if b.g > 0 {
				d *= .35
			}
		case "dodge":
			shield = true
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
		case "fly", "copper":
			if ai.HitWeakPoint || ai.StrikeType == t.StrikeTypePierce {
				progress = 1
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
			b.fungusHit(e, el)
		case "prism":
			if tag.IsReaction() || ai.Amped || ai.Catalyzed {
				progress = 1
			}
		case "water":
			if f-b.last >= 240 {
				b.hurt(e, 1, a.Hydro)
				b.last = f
			}
		}
		consumed := min(b.g, progress)
		b.g = max(0, b.g-progress)
		if shield {
			if i := ai.ActorIndex; i >= 0 && i < len(b.shares) {
				switch b.Rule {
				case "rings", "lion", "coffin", "wolf":
					b.shares[i] += bank
				case "armor":
					b.shares[i] += consumed
				}
			}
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
		b.recoil = recoil
		if b.g <= 1e-8 && (b.Rule != "turtle" || b.stage != 0) {
			b.g = 0
			if b.Rule == "rings" || b.Rule == "lion" || b.Rule == "coffin" || b.Rule == "wolf" {
				b.recoil = b.breakElemental(e)
				if b.recoil <= 0 {
					b.shares = [4]float64{}
				}
			} else if b.Rule == "armor" {
				b.stage++
				b.recoil = b.HP * b.Return
				// Six electro particles per layer. Approximate their travel
				// by 30 frames, then use normal active/off-field ER rules.
				e.Core.QueueParticle("实验型多重护盾 · 击破", 6, a.Electro, 30)
				if b.stage < 3 {
					b.g = b.Gate
					b.note(e, "击破一层 · 实验型多重护盾")
				} else {
					b.end(e, true)
				}
			} else if b.stage == 0 && (b.Rule == "lava" || b.Rule == "smolder") {
				b.stage, b.g = 1, b.Gate
				if b.Rule == "lava" {
					e.SetAuraDurability(info.ReactionModKeyPyro, 50, 0)
					b.note(e, "转化 · 熔焰之龙")
				} else {
					b.g = 100
					b.note(e, "岩盾破除 · 过度燃烧")
				}
			} else {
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
	if b.Rule == "dragon" && b.active && b.hp > 0 {
		b.dragonHit(e, el, d)
	}
	if b.Rule == "coffin" && !b.active && b.stacks == 0 && f >= b.next && b.hp > 0 && b.hp <= .8*b.HP {
		b.start(e)
	}
	if b.hp <= 0 {
		b.dead = true
		b.deathFrame = f
		if b.Rule == "anchor" {
			b.clearWaveOnDefeat()
		}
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
	if b.duck != nil {
		return b.duckFrame(e, row)
	}
	if b.Rule == "anchor" {
		return b.waveFrame(e, row)
	}
	state, until := "常态", b.next
	if b.dead {
		state = "已击破"
		until = 0
	} else if b.active {
		state = b.phaseName()
		until = b.expire
		if b.Rule == "bubble" {
			until = 0
		}
	} else if b.Rule == "armor" && b.stage == 3 && b.stacks == 0 {
		state = "雷矩套件"
	} else if b.weakEnd > 0 {
		state = "输出窗口"
		if b.Rule == "smolder" {
			state = "虚耗"
		}
		until = b.weakEnd
	}
	immune := ""
	if b.immune != a.NoElement {
		immune = b.immune.String()
	}
	return append(row, math.Round(b.hp*100)/100, math.Round(b.g*1000)/1000, state, max(until-e.Core.F, 0), immune, b.stage, math.Round(b.bank))
}
