package blueprint

import "github.com/genshinsim/gcsim/pkg/core/info"

// A capture is a value in the execution path, never a mutable slot on the
// actor. Concurrent instances of the same graph may keep different panels.
type savedPanel struct {
	key   string
	value info.Snapshot
	outer *savedPanel
}

// settledPanel reads the exact target's offensive snapshot, including any
// per-hit modifiers. Inheriting the launch snapshot is a different operation.
func (s *strikeScope) settledPanel(node string) (info.Snapshot, bool) {
	for ; s != nil; s = s.run.parent {
		if s.run.act.Node != node {
			continue
		}
		if s.stage == "contact" && s.hit != nil && s.hit.settled && s.hit.event != nil {
			value := s.hit.event.Snapshot
			value.Logs = append([]any(nil), value.Logs...)
			return value, true
		}
		break
	}
	return info.Snapshot{}, false
}

func (o *abilityOverride) withSavedPanel(a CharAction, src int) {
	p := o.port
	var value info.Snapshot
	if a.Op == "" {
		stats, logs := o.owner.Stats()
		value = info.Snapshot{Stats: stats, SourceFrame: o.c.F, CharLvl: o.owner.Base.Level, Logs: logs}
	} else {
		var ok bool
		value, ok = o.strikeContext.settledPanel(a.Op)
		if !ok {
			bus(o.c).fail("节点 %s 没有来自攻击 %s 的已结算命中", a.Node, a.Op)
			return
		}
	}
	old := p.savedPanel
	p.savedPanel = &savedPanel{key: a.Node, outer: old, value: value}
	defer func() { p.savedPanel = old }()
	o.actions(a.Then, src)
}
func (p *endpoint) lookupPanel(key string) (info.Snapshot, bool) {
	if p != nil {
		for s := p.savedPanel; s != nil; s = s.outer {
			if s.key == key {
				return s.value, true
			}
		}
	}
	return info.Snapshot{}, false
}
