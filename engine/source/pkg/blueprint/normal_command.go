// RotationLab extension. AGPL-3.0-or-later.
package blueprint

import "github.com/genshinsim/gcsim/pkg/core/info"

// A normal may issue a single command to a different graph of its owner.
// Nothing here changes the receiving graph's cast, counters or attack type.
// All destinations of one input share the same consumable reference.
type normalCommand struct {
	source  *abilityOverride
	press   *info.NormalAttempt
	asSkill bool
}

type normalRelay struct {
	issued   *normalCommand
	delivery *normalCommand
	object   *livingObject
	volley   *info.NormalAttempt
}

func (o *abilityOverride) beginNormalRelay(asSkill bool) func() {
	before := o.normal.issued
	o.normal.issued = &normalCommand{source: o, press: o.owner.LabOrigin, asSkill: asSkill}
	return func() { o.normal.issued = before }
}

// Only direct actions of this cast may give a command. beginMove first
// closes the preceding cast, whose impact must not inherit the new input.
func (o *abilityOverride) issuedNormal() *normalCommand {
	c := o.normal.issued
	if c == nil || c.press == nil || o.impact == nil || o.impact.labNormal != c.press ||
		o.owner.LabOrigin != c.press || o.contextObject != nil || o.change != nil || o.strikeContext != nil || o.triggeredStrike() {
		return nil
	}
	return c
}

func (o *abilityOverride) normalForCycle(x *livingObject) *normalCommand {
	if x.graph == o || x.graph.owner != o.owner {
		return nil
	}
	return o.issuedNormal()
}

// A normal sampled as a skill can drive the same shared resource as the
// skill button. Follow that write into the skill's deployment notification.
// The bus dispatches iteratively, so a caller's live change pointer is not
// available by the time the second observer sees the committed value.
func (o *abilityOverride) normalForWrite() *normalCommand {
	if c := o.issuedNormal(); c != nil && c.asSkill {
		return c
	}
	return o.normalForSkill()
}

func (o *abilityOverride) normalForSkill() *normalCommand {
	if o.ability == "skill" && o.change != nil && o.change.normal != nil && o.change.owner == o.change.normal.source {
		return o.normalFromChange()
	}
	return nil
}

func (o *abilityOverride) normalFromChange() *normalCommand {
	c := o.change.normal
	if c == nil || o.owner != c.source.owner || c.source.issuedNormal() != c ||
		o.contextObject != nil || o.strikeContext != nil || o.triggeredStrike() {
		return nil
	}
	return c
}

func (o *abilityOverride) normalForDelay(a CharAction) *normalCommand {
	if a.Op != "independent" || o.change == nil || o.change.normal == nil ||
		o.change.owner == nil || o.change.owner == o || o.change.owner.ability != "skill" {
		return nil
	}
	return o.normalFromChange()
}

// Scope the hand-off to this pulse or independent callback only. A nested
// object, a later periodic attack or a second listener cannot spend it again.
func (o *abilityOverride) deliverNormal(c *normalCommand) func() {
	prev, obj := o.normal.delivery, o.normal.object
	o.normal.delivery, o.normal.object = c, o.contextObject
	return func() { o.normal.delivery, o.normal.object = prev, obj }
}

func (o *abilityOverride) commandedNormal() *info.NormalAttempt {
	if o.change != nil {
		// A skill recast on A can launch an entire volley synchronously
		// (including all bounces and converted hits). Claim the shared
		// command once, then allow only this rule's direct launches.
		if o.change.normal == nil || o.contextObject != nil || o.triggeredStrike() ||
			o.strikeContext != nil && o.strikeContext.stage != "then" {
			return nil
		}
		if c := o.normalForSkill(); c != nil {
			o.normal.volley, c.press = c.press, nil
		}
		return o.normal.volley
	}
	c := o.normal.delivery
	if c == nil || c.press == nil || c.source.owner != o.owner || o.normal.object != o.contextObject ||
		o.strikeContext != nil || o.triggeredStrike() {
		return nil
	}
	press := c.press
	c.press = nil
	return press
}
