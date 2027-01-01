// RotationLab extension. AGPL-3.0-or-later.
package simulation

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// Never call Handler.ReadyCheck: it emits action failure notifications, and
// the player's active actor is not necessarily the one whose HUD we draw.
func (s *Simulation) ButtonState(who int) info.ButtonState {
	p := s.C.Player
	if who < 0 || who >= len(p.Chars()) {
		return info.ButtonState{SkillBlock: "队员已退场", BurstBlock: "队员已退场"}
	}
	u := p.ByIndex(who)
	e, q := action.ActionSkill, action.ActionBurst
	v := s.observeButtons(who)
	if p.Fallen(who) {
		v.SkillBlock, v.BurstBlock = "队员已倒下", "队员已倒下"
		return v
	}
	if v.Custom {
		if v.Charges <= 0 {
			v.SkillBlock = "战技冷却中"
		}
		if v.BurstBlock == "" && !v.IgnoreEnergy && v.Value < v.BurstCost {
			v.BurstBlock = "元素能量不足"
		}
		if v.BurstBlock == "" && v.BurstCD > 0 {
			v.BurstBlock = "爆发冷却中"
		}
	} else {
		// Native default E/Q predicates are pure, including special actions that
		// replace a skill on cooldown. No charge/dash checks (they log failures).
		if ok, why := u.Character.ActionReady(e, nil); !ok {
			if why == action.SkillCD {
				// A few stances lock E until their exit starts the real CD.
				// Do not invent a recharge countdown for this interval.
				v.Charges = 0
				if v.SkillBlock == "" {
					v.SkillBlock = "战技状态中"
					if v.NextCharge > 0 {
						v.SkillBlock = "战技冷却中"
					}
				}
			} else if v.SkillBlock == "" {
				v.SkillBlock = "战技条件未满足"
			}
		} else if v.Charges < 1 {
			v.Charges, v.NextCharge = 1, 0
		}
		if ok, why := u.Character.ActionReady(q, nil); !ok {
			switch why {
			case action.BurstCD:
				v.BurstBlock = "爆发冷却中"
			case action.InsufficientEnergy:
				v.BurstBlock = "元素能量不足"
				if v.Resource != "" {
					v.BurstBlock = v.Resource + "不足"
				}
			default:
				v.BurstBlock = "爆发条件未满足"
			}
		} else {
			v.BurstCD = 0
		}
	}
	if reason := u.LabButtonLock(e); reason != "" {
		v.SkillBlock = reason
	}
	if reason := u.LabButtonLock(q); reason != "" {
		v.BurstBlock = reason
	}
	v.Value, v.Limit, v.BurstCost = labRound(v.Value), labRound(v.Limit), labRound(v.BurstCost)
	return v
}

// Read the displayed costs and resources without querying action readiness.
func (s *Simulation) observeButtons(who int) info.ButtonState {
	p := s.C.Player
	u := p.ByIndex(who)
	e, q := action.ActionSkill, action.ActionBurst
	v := info.ButtonState{Charges: u.Charges(e), MaxCharges: 1, NextCharge: max(0, u.Cooldown(e)),
		BurstCD: max(0, u.Cooldown(q)), BurstCost: u.EnergyMax, Value: u.Energy, Limit: u.EnergyMax,
		IgnoreEnergy: s.C.Flags.IgnoreBurstEnergy || p.HasBurstPermit(who)}
	if u.LabNormals != nil {
		delay := 0
		if who == p.Active() {
			delay = p.NormalRecoveryFrames()
		}
		v.Normal = u.NormalState(delay)
	}
	if reader, ok := u.Character.(info.ButtonReader); ok {
		reader.LabButtons(&v)
	}
	v.MaxCharges = max(1, v.MaxCharges, v.Charges)
	return v
}
