// RotationLab extension. AGPL-3.0-or-later.
package enemy

import (
	"fmt"
	"math"
	"math/rand"

	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

// The drink, courage, stun and shield are separate resources. In particular,
// the world boss has courage without a shield.
type waveState struct {
	drinkEnd, stunEnd, lastTick, entered, drinks int
	small, nextSmall, affected                   bool
	shield, stun                                 float64
	rng                                          *rand.Rand
}

// Frame 18 is optional. Keep legacy fields 0..8 and behavior telemetry at 19.
// Shield HP and courage differ in both scale and meaning.
type waveTelemetry struct {
	Shield       float64 `json:"shield"`
	ShieldMax    float64 `json:"shieldMax"`
	Cap          float64 `json:"cap"`
	Stun         float64 `json:"stun"`
	StunMax      float64 `json:"stunMax"`
	DrinkIn      int     `json:"drinkIn"`
	Drinking     int     `json:"drinking"`
	Stunned      int     `json:"stunned"`
	Interference bool    `json:"interference"`
}

const (
	waveStunFrames = 90  // estimated interruption / recovery time
	waveFallFrames = 120 // estimated vulnerable recovery, no extra shred
)

func (b *encounter) initWave(e *Enemy) {
	// Persisted pre-17 configurations used 16 *hits*, a 12s timer and a 40s
	// weak window. Upgrade this fingerprint, retaining explicit user tuning.
	if b.Gate == 16 && b.Period == 720 && b.Window == 2400 && b.Weak == .2 && b.Return == .55 {
		b.Gate, b.Period, b.Window, b.Weak, b.Return = 600, 2400, 1200, 0, .60
	}
	for _, id := range []event.Event{event.OnStellarConduct, event.OnStellarSwirl} {
		e.Core.Events.Subscribe(id, func(args ...any) {
			if !b.dead && (b.active || b.wave.drinkEnd > e.Core.F) && len(args) > 0 {
				if t, ok := args[0].(info.Target); ok && t.Key() == e.Key() {
					b.waveInterfere(e)
				}
			}
		}, fmt.Sprint("wave-", e.Key()))
	}
}

func (b *encounter) waveRadiance(e *Enemy) bool {
	if e.ResistModIsActive(reactable.StellarConductShredKey) {
		return true
	}
	p := e.Core.Player
	return p != nil && p.Active() >= 0 && p.Active() < len(p.Chars()) &&
		p.ActiveChar().StatusIsActive(reactable.RadianceSwirlKey)
}

func (b *encounter) waveInterfere(e *Enemy) {
	if b.wave.affected {
		return
	}
	b.wave.affected = true
	if b.wave.drinkEnd > 0 {
		if b.wave.small && b.Mode != "W9" {
			b.note(e, "星烁干扰 · 幽境替换小酌仍为 189 豪胆")
		} else {
			b.note(e, "星烁干扰 · 本次饮用减少豪胆获取")
		}
	}
}

func (b *encounter) waveCoin(e *Enemy) bool {
	w := &b.wave
	if w.rng == nil {
		// Changing the boss must not shift the team's crit/proc random stream.
		w.rng = rand.New(rand.NewSource(e.Core.Seed ^ (int64(e.Key()) << 32) ^ 0x57415645))
	}
	return w.rng.Intn(2) == 0
}

func (b *encounter) waveName() string {
	w := &b.wave
	switch {
	case b.dead:
		return "已击破"
	case b.active:
		if b.Mode == "W9" {
			return "奋勇"
		}
		return "奋勇状态·急袭"
	case w.drinkEnd > 0:
		if w.small {
			return "饮用·小口"
		}
		return "饮用·豪饮"
	case w.stunEnd > 0:
		return "雷击麻痹"
	case b.weakEnd > 0:
		return "倒地硬直"
	case b.g > 0:
		return "豪胆未满"
	default:
		return "常态"
	}
}

func (b *encounter) waveStunCap() float64 {
	if b.active && b.Mode != "W9" {
		return 225
	}
	return 450
}

func (b *encounter) waveFrame(e *Enemy, row []any) []any {
	w, f := &b.wave, e.Core.F
	until := b.next
	ob := waveTelemetry{Cap: b.Gate, Stun: math.Round(w.stun*1000) / 1000, StunMax: b.waveStunCap(), DrinkIn: -1, Interference: w.affected}
	if b.dead {
		until = 0
	} else {
		ob.Stunned = max(0, w.stunEnd-f)
		switch {
		case b.active:
			until = b.expire
			if b.Mode != "W9" {
				ob.Shield, ob.ShieldMax = math.Round(w.shield*100)/100, b.HP
			}
		case w.drinkEnd > 0:
			until = w.drinkEnd
			ob.Drinking = max(0, until-f)
		default:
			ob.DrinkIn = max(0, b.next-f)
			if w.stunEnd > 0 {
				until = w.stunEnd
			} else if b.weakEnd > 0 {
				until = b.weakEnd
			}
		}
	}
	row = append(row, math.Round(b.hp*100)/100, math.Round(b.g*1000)/1000, b.waveName(), max(0, until-f), "", b.stage, math.Round(min(b.bank, b.HP*.15)))
	for len(row) < 18 {
		row = append(row, nil)
	}
	row[11], row[12] = !b.dead && e.IsAlive(), b.HP
	if b.dead {
		row[1] = []string{}
	}
	return append(row, ob)
}

// Defeat can occur in the middle of a drink, during the open-world buff,
// or from a shield backlash with no later attack. Never leave resources,
// timers or a new drink visible on a dead target.
func (b *encounter) clearWaveOnDefeat() {
	b.wave = waveState{}
	b.g, b.bank, b.recoil, b.shares = 0, 0, 0, [4]float64{}
	b.active, b.stage, b.expire, b.weakEnd, b.next = false, 0, 0, 0, 0
}

func (b *encounter) tickWave(e *Enemy) {
	f, w := e.Core.F, &b.wave
	if w.stunEnd > 0 && f >= w.stunEnd {
		w.stunEnd = 0
		b.note(e, "雷击麻痹结束")
	}
	if b.weakEnd > 0 && f >= b.weakEnd {
		b.weakEnd = 0
		b.note(e, "起身 · 恢复常态")
	}
	if b.active {
		if !w.affected && b.waveRadiance(e) {
			b.waveInterfere(e)
		}
		if f > w.lastTick {
			b.g = max(0, b.g-b.Gate*float64(f-w.lastTick)/float64(b.Period))
			w.lastTick = f
		}
		if b.g <= 1e-8 || f >= b.expire {
			b.finishWave(e, "豪胆自然耗尽")
			if b.recoil > 0 {
				b.payBack(e, e.Core.Player.Active())
			}
		}
		return
	}
	if w.drinkEnd > 0 {
		if !w.affected && b.waveRadiance(e) {
			b.waveInterfere(e)
		}
		if f >= w.drinkEnd {
			b.completeDrink(e)
		}
		return
	}
	if f < b.next || w.stunEnd > 0 || b.weakEnd > 0 || e.behavior != nil && !e.behavior.canStart(e) {
		return
	}
	if b.Mode == "W9" {
		w.small = w.drinks == 0 || (w.drinks >= 2 && b.waveCoin(e))
	} else {
		w.small = w.nextSmall
	}
	w.nextSmall, w.affected = false, false
	w.drinks++
	w.drinkEnd = f + 180
	if w.small {
		w.drinkEnd = f + 120
	}
	e.behavior.stagger(e, w.drinkEnd-f, "饮用")
	b.note(e, "进入 · "+b.waveName())
	if b.waveRadiance(e) {
		b.waveInterfere(e)
	}
}

func (b *encounter) completeDrink(e *Enemy) {
	f, w := e.Core.F, &b.wave
	amount := 600.
	if w.small {
		// Stygian's replacement sip is already reduced by the previous
		// interrupted drink. Only the ordinary world sip can grant 300.
		amount = 189
		if b.Mode == "W9" && !w.affected {
			amount = 300
		}
	} else if w.affected {
		amount = 540
		if b.Mode != "W9" {
			w.nextSmall = b.waveCoin(e)
		}
	}
	before := b.g
	b.g = min(b.Gate, b.g+amount)
	w.drinkEnd = 0
	prefix := "饮用完成"
	if w.small && b.Mode != "W9" {
		prefix = "替换小酌完成"
	} else if w.affected {
		prefix = "星烁打断饮用"
	}
	w.affected = false
	if b.g < b.Gate-1e-8 {
		b.next = f + b.Window
		b.note(e, fmt.Sprintf("%s · 豪胆 +%.0f · 未满", prefix, b.g-before))
		return
	}
	b.g, b.active, b.stage, b.bank = b.Gate, true, 1, 0
	b.shares = [4]float64{}
	w.entered, w.lastTick, w.nextSmall = f, f, false
	b.expire = f + b.Period
	if b.Mode != "W9" {
		w.shield = b.HP
	}
	b.note(e, prefix+" · 豪胆已满 · "+b.waveName())
	if b.waveRadiance(e) {
		b.waveInterfere(e)
	}
}

func (b *encounter) finishWave(e *Enemy, reason string) {
	if !b.active {
		return
	}
	f, w := e.Core.F, &b.wave
	msg := "解除奋勇"
	b.next = f + max(b.Start, waveFallFrames)
	if b.Mode != "W9" {
		b.recoil = min(b.HP*.15, b.bank)
		msg = fmt.Sprintf("护盾解除 · 反噬 %.0f（吸收 %.0f，加权 %.0f，上限 %.0f）", min(b.hp, b.recoil), b.HP-w.shield, b.bank, b.HP*.15)
		if f-w.entered <= 18*60 && !w.affected {
			b.next = f + 23*60
		}
	}
	b.active, b.stage, b.g, b.bank, b.expire = false, 0, 0, 0, 0
	w.shield, w.stun, w.affected, w.stunEnd = 0, 0, false, 0
	b.weakEnd = f + waveFallFrames
	e.behavior.stagger(e, waveFallFrames, "奋勇结束 · 倒地")
	b.note(e, reason+" · "+msg)
}

// One contact is worth at least 0.6 even when ICD blocks attachment. Only
// actual post-ICD gauge units count. A Cryo packet is never Electro progress.
func (b *encounter) waveHit(e *Enemy, at *info.AttackEvent, d, unit float64, evt glog.Event) float64 {
	ai, w, f := at.Info, &b.wave, e.Core.F
	if (w.drinkEnd > 0 || b.active) && ai.AttackTag.IsStellar() {
		b.waveInterfere(e)
	}
	shield := b.active && b.Mode != "W9"
	before := b.g
	if ai.Element == a.Electro {
		spent := max(.6, unit*1.5)
		if ai.AttackTag.IsStellarDirect() {
			spent = 6
		}
		if shield {
			spent *= 8
		}
		if w.drinkEnd == 0 {
			b.g = max(0, b.g-spent)
		}
		if w.stunEnd == 0 && b.weakEnd == 0 {
			w.stun += spent
			if w.stun >= b.waveStunCap()-1e-8 {
				reason := "雷击麻痹 · 打断当前行动"
				if w.drinkEnd != 0 {
					reason = "雷击麻痹 · 饮用中止"
				}
				w.stun, w.stunEnd, w.drinkEnd = 0, f+waveStunFrames, 0
				if !b.active {
					b.next = f + b.Window
					w.affected = false
				}
				e.behavior.stagger(e, waveStunFrames, "雷击麻痹")
				b.note(e, reason)
			}
		}
	}
	if shield {
		absorbed := min(d, w.shield)
		b.screenHit(at, evt, absorbed)
		w.shield = max(0, w.shield-absorbed)
		rate := b.Return
		if ai.AttackTag.IsStellar() {
			rate = 1.5
		}
		weight := absorbed * rate
		b.bank += weight
		if ai.ActorIndex >= 0 && ai.ActorIndex < len(b.shares) {
			b.shares[ai.ActorIndex] += weight
		}
		d = 0
	}
	if evt != nil && (shield || before != b.g) {
		evt.Write("courage_before", before).Write("courage_spent", before-b.g).
			Write("barrier_hp", w.shield).Write("pending_backlash", min(b.bank, b.HP*.15))
	}
	switch {
	case shield && w.shield <= 0:
		b.finishWave(e, "护盾值耗尽")
	case b.active && b.g <= 1e-8:
		b.finishWave(e, "雷击耗尽豪胆")
	case b.active:
		b.expire = f + int(math.Ceil(b.g*float64(b.Period)/b.Gate-1e-8))
	case before > 0 && b.g <= 1e-8:
		b.g = 0
		b.note(e, "雷击清空豪胆 · 未进入奋勇")
	}
	return d
}
