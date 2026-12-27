package shield

import (
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
)

// Handler keeps track of all the active shields
// However we do care which is active since:
// - global shields: only active is shielded
// - 1 character shields: active only shieled if is target of shield
type Handler struct {
	shields []Shield
	log     glog.Logger
	events  *event.Handler
	f       *int

	shieldBonusMods []shieldBonusMod
}

func New(f *int, log glog.Logger, events *event.Handler) *Handler {
	h := &Handler{
		shields:         make([]Shield, 0, EndType),
		log:             log,
		events:          events,
		f:               f,
		shieldBonusMods: make([]shieldBonusMod, 0, 5),
	}
	return h
}

func (h *Handler) Count() int { return len(h.shields) }

func (h *Handler) CharacterIsShielded(char, active int) bool {
	for _, v := range h.shields {
		target := v.ShieldTarget()
		if (target == -1 && char == active) || target == char {
			return true
		}
	}
	return false
}

func (h *Handler) Get(t Type) Shield {
	for _, v := range h.shields {
		if v.Type() == t {
			return v
		}
	}
	return nil
}

// TODO: do shields get affected by hitlag? if so.. which timer? active char?
func (h *Handler) Add(shd Shield) {
	// we always assume over write of the same type and target
	ind := -1
	for i, v := range h.shields {
		if v.Type() == shd.Type() && v.ShieldTarget() == shd.ShieldTarget() {
			ind = i
		}
	}
	if ind > -1 {
		h.log.NewEvent("shield overridden", glog.LogShieldEvent, -1).
			Write("overwrite", true).
			Write("name", shd.Desc()).
			Write("hp", shd.CurrentHP()).
			Write("ele", shd.Element()).
			Write("expiry", shd.Expiry())
		h.shields[ind].OnOverwrite()
		h.shields[ind] = shd
	} else {
		h.shields = append(h.shields, shd)
		h.log.NewEvent("shield added", glog.LogShieldEvent, -1).
			Write("overwrite", false).
			Write("name", shd.Desc()).
			Write("hp", shd.CurrentHP()).
			Write("ele", shd.Element()).
			Write("expiry", shd.Expiry())
	}
	h.events.Emit(event.OnShielded, shd, ind >= 0)
}

func (h *Handler) List() []Shield {
	return h.shields
}

// DamageReport is an immutable observation of a single shield, independent
// of the other shields protecting the same character. The recipient and
// durability must survive replacement in a listener earlier in the same hit.
type DamageReport struct {
	Owner, Target                   int
	Name                            string
	Element, Incoming               attributes.Element
	Before, After, Damage, Absorbed float64
	Mobile, Broken, Crystallize     bool
	Duration                        int
}

func (h *Handler) OnDamage(char, active int, dmg float64, ele attributes.Element) float64 {
	watch := h.events.Observed(event.OnShieldHit)
	var reports []DamageReport
	// find shield bonuses
	bonus := h.ShieldBonus()
	mintaken := dmg // min of damage taken
	n := 0
	broken := make([]Shield, 0)
	for _, v := range h.shields {
		target := v.ShieldTarget()
		if target == -1 && char != active {
			h.shields[n] = v
			n++
			continue
		}
		if target != -1 && char != target {
			h.shields[n] = v
			n++
			continue
		}
		preHp := v.CurrentHP()
		taken, ok := v.OnDamage(dmg, ele, bonus)
		if watch && dmg > 0 {
			reports = append(reports, DamageReport{
				Owner: v.ShieldOwner(), Target: char, Name: v.Desc(), Element: v.Element(), Incoming: ele,
				Before: preHp, After: max(0, v.CurrentHP()), Damage: dmg, Absorbed: max(0, dmg-taken),
				Mobile: target < 0, Broken: !ok, Crystallize: v.Type() == Crystallize, Duration: max(0, v.Expiry()-*h.f),
			})
		}
		h.log.NewEvent(
			"shield taking damage",
			glog.LogShieldEvent,
			-1,
		).Write("name", v.Desc()).
			Write("ele", v.Element()).
			Write("dmg", dmg).
			Write("previous_hp", preHp).
			Write("dmg_after_shield", taken).
			Write("current_hp", v.CurrentHP()).
			Write("expiry", v.Expiry())
		if taken < mintaken {
			mintaken = taken
		}
		if ok {
			h.shields[n] = v
			n++
		} else {
			// shield broken
			h.log.NewEvent(
				"shield broken",
				glog.LogShieldEvent,
				-1,
			).Write("name", v.Desc()).
				Write("ele", v.Element()).
				Write("expiry", v.Expiry())
			broken = append(broken, v)
		}
	}
	h.shields = h.shields[:n]
	// Publish only after compaction. A listener may replace or add shields.
	// A newly created shield can start absorbing damage on the next hit.
	for _, report := range reports {
		h.events.Emit(event.OnShieldHit, report)
	}
	if len(broken) > 0 {
		for _, v := range broken {
			h.events.Emit(event.OnShieldBreak, v)
		}
	}
	return mintaken
}

// Tick runs every frame; with no shields there is nothing to expire, and the check inlines.
func (h *Handler) Tick() {
	if len(h.shields) > 0 {
		h.tick()
	}
}

func (h *Handler) tick() {
	n := 0
	broken := make([]Shield, 0)
	for _, v := range h.shields {
		if v.Expiry() == *h.f {
			v.OnExpire()
			h.log.NewEvent("shield expired", glog.LogShieldEvent, -1).
				Write("name", v.Desc()).
				Write("hp", v.CurrentHP())
			broken = append(broken, v)
		} else {
			h.shields[n] = v
			n++
		}
	}
	h.shields = h.shields[:n]
	if len(broken) > 0 {
		for _, v := range broken {
			h.events.Emit(event.OnShieldBreak, v)
		}
	}
}

// Dismiss ends exactly the shield that was issued, never a newer shield
// installed in the same slot. Expiry handlers see it already detached.
func (h *Handler) Dismiss(shd Shield) bool {
	for i, v := range h.shields {
		if v != shd {
			continue
		}
		h.shields = append(h.shields[:i], h.shields[i+1:]...)
		v.OnExpire()
		h.log.NewEvent("shield dismissed", glog.LogShieldEvent, v.ShieldOwner()).
			Write("name", v.Desc()).Write("hp", v.CurrentHP())
		h.events.Emit(event.OnShieldBreak, v)
		return true
	}
	return false
}
