package core

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// OriginalInputs uses the attack snapshot. Observing an unsuccessful candidate
// must never consume a stat modifier, a reaction charge or an RNG value.
func (c *Core) OriginalInputs(a *info.AttackEvent, target int, incoming info.Durability) (map[string]float64, rules.ElementRecord) {
	h := &a.Info
	rec := rules.ElementRecord{Frame: c.F, Actor: h.ActorIndex, Target: target, Ability: h.Abil, SourceFrame: a.SourceFrame, Element: h.Element.String(), From: h.Element.String()}
	if a.ElementRule != nil {
		rec = a.ElementRule.Row(c.F, "")
	}
	rec.Incoming = float64(incoming) / 25
	level := a.Snapshot.CharLvl
	if level <= 0 && c.Player != nil && h.ActorIndex >= 0 && h.ActorIndex < len(c.Player.Chars()) {
		level = c.Player.ByIndex(h.ActorIndex).Base.Level
	}
	in := c.ElementInputs(*h, target, level, a.Snapshot.Stats[attributes.EM], rec.Element)
	in["incomingRaw"], in["incoming"], in["epsilon"] = float64(incoming), rec.Incoming, float64(info.ZeroDur)
	in["hit"], in["sourceFrame"] = float64(rec.Hit), float64(rec.SourceFrame)
	in["icdGroup"], in["icdTag"] = float64(h.ICDGroup), float64(h.ICDTag)
	in["poise"] = h.PoiseDMG
	for _, id := range [...]string{"pyro", "hydro", "dendro", "electro", "cryo", "quicken", "frozen", "burning", "fuel", "aura", "existingRaw", "existing", "reacted", "converted", "blunt", "rock", "ready", "bountiful"} {
		in[id] = 0
	}
	if a.Reacted {
		in["reacted"] = 1
	}
	if h.Element == attributes.Geo {
		in["rock"] = 1
	}
	if h.StrikeType == attacks.StrikeTypeBlunt {
		in["blunt"] = 1
	}
	return in, rec
}
