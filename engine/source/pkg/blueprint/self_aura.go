package blueprint

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/avatar"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
)

// A self reaction is sourced by the caster, using only the active member's aura.
// It is not an incoming hit, so it cannot spend shields or trigger on-hit effects.
func (o *abilityOverride) selfSwirl(a CharAction, units float64) {
	p, ok := o.c.Combat.Player().(*avatar.Player)
	if !ok || !(units >= .01 && units <= 4) {
		bus(o.c).fail("节点 %s 自身扩散需要场上角色与 0.01 至 4 U 风元素", a.Node)
		return
	}
	index := o.c.Player.Active()
	before := p.ActiveAuraString()
	p.ReactWithSelf(&info.AttackEvent{
		Info:    info.AttackInfo{ActorIndex: o.owner.Index(), Abil: "自身扩散", Element: attributes.Anemo, Durability: info.Durability(units * 25)},
		Pattern: combat.NewSingleTargetHit(0), SourceFrame: o.c.F,
	})
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "selfSwirl", "anemo")
		line.Node, line.Port, line.Recipient = a.Node, "value", traceInt(index)
		line.Value, line.Unit = number(units), "units"
		line.Note = fmt.Sprintf("%v → %v", before, p.ActiveAuraString())
		t.Put(line)
	}
}

// Try the reaction without automatically attaching the incoming element.
// The caller can choose a separate attachment on the no-reaction branch.
func (o *abilityOverride) selfReaction(a CharAction, src int, units float64) {
	player, ok := o.c.Combat.Player().(*avatar.Player)
	element := a.Command.Element
	if !ok || !contains(selfElements, element) || !(units >= .01 && units <= 4) {
		bus(o.c).fail("节点 %s 自身反应需要场上角色、有效触发元素与 0.01 至 4 U 元素量", a.Node)
		return
	}
	recipient := o.c.Player.Active()
	before := player.ActiveAuraString()
	atk := &info.AttackEvent{
		Info:    info.AttackInfo{ActorIndex: o.owner.Index(), Abil: "自身反应", Element: abilityElement(element), Durability: info.Durability(units * 25)},
		Pattern: combat.NewSingleTargetHit(0), SourceFrame: o.c.F,
	}
	player.ReactWithSelf(atk)
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "selfReact", element)
		line.Node, line.Port, line.Recipient = a.Node, "value", traceInt(recipient)
		line.Value, line.Unit = number(units), "units"
		result := "未反应"
		if atk.Reacted {
			result = "已反应"
		}
		line.Note = fmt.Sprintf("%s · %v → %v", result, before, player.ActiveAuraString())
		t.Put(line)
	}
	if atk.Reacted {
		o.actions(a.Then, src)
	} else {
		o.actions(a.Else, src)
	}
}

// Stable menu order shared with ActorOps.SelfElements.
var selfElements = []string{"cryo", "pyro", "hydro", "electro", "dendro"}

func selfUnits(player info.Target, index int, element string) float64 {
	if p, ok := player.(*avatar.Player); ok {
		if d := p.CharacterAura(index, abilityElement(element)); d > info.ZeroDur {
			return float64(d) / 25
		}
	}
	return 0
}

func (o *abilityOverride) applySelfAura(a CharAction, index int, units float64) {
	cmd := a.Command
	player, ok := o.c.Combat.Player().(*avatar.Player)
	if !ok {
		bus(o.c).fail("节点 %s 无法取得角色的元素附着", a.Node)
		return
	}
	if !(units >= 0.01 && units <= 4) || cmd.Duration < 1 || cmd.Duration > maxActionFrames || !contains(selfElements, cmd.Element) {
		bus(o.c).fail("节点 %s 的角色附着需要有效元素、0.01 至 4 U 和 1 至 %d 帧", a.Node, maxActionFrames)
		return
	}
	before := selfUnits(player, index, cmd.Element)
	player.ApplyCharacterAura(index, abilityElement(cmd.Element), info.Durability(units*25), cmd.Duration)
	if t := o.tape(); t != nil {
		line := o.at(a.Addr, "selfAura", cmd.Element)
		line.Node, line.Port, line.Recipient = a.Node, "value", traceInt(index)
		line.Before, line.After = number(before), number(selfUnits(player, index, cmd.Element))
		line.Value, line.Unit = number(units), "units"
		line.Note = fmt.Sprintf("设定时长 %d 帧", cmd.Duration)
		t.Put(line)
	}
}
