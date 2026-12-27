package blueprint

import (
	"fmt"
	"slices"

	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/reactable"
)

// A launch uses the same combat primitive as native attacks, including
// snapshot delay, travel, hitlag, per-target ICD and hit callbacks. A separate
// damage graph supplies the scalar. No delegate to a character factory.
type LaunchSpec struct {
	Window        *core.WindowSpec `json:"window,omitempty"`
	ViewTargets   *Objects         `json:"viewTargets,omitempty"`
	Orbit         *combat.Orbit    `json:"orbit,omitempty"`
	ICDTag        int              `json:"icdTag,omitempty"`
	ICDGroup      int              `json:"icdGroup,omitempty"`
	StoredStats   string           `json:"storedStats,omitempty"`
	InheritStats  bool             `json:"inheritStats,omitempty"`
	SkipStats     bool             `json:"skipStats,omitempty"`
	BoundFlight   bool             `json:"boundFlight,omitempty"`
	KeepCallbacks bool             `json:"keepCallbacks,omitempty"`
	Version       int              `json:"version,omitempty"`
	// Version 2. Timing selects the collision instant, independently of the snapshot.
	Probe, Timing, Clock, Order, Role     string
	Delay, Limit                          int
	Index                                 *Expr
	Aura                                  *AuraRequest
	Callbacks                             *StrikeCallbacks
	Sites                                 map[string]string
	NativeBeam                            bool
	Inputs                                nodeInputs `json:"inputs,omitempty"`
	Area                                  HitArea
	Targets                               *Objects
	SetOnly                               bool
	Damage                                HitSpec
	Center, ICD, Travel                   string
	Units, Hitlag, Factor, AlternatePoise float64
	Snapshot                              int
	Blunt, DefenseHalt                    bool
	payload                               float64
	finalPulse                            bool
	attacker                              int  // optional, one-based player slot frozen at launch
	NoImpulse                             bool `json:"noImpulse,omitempty"`
	HeadshotOnly                          bool `json:"headshotOnly,omitempty"`
	Reaction                              Expr
}

func validateLaunch(p *LaunchSpec) error {
	if p != nil && p.Version != 0 {
		if p.Version != 2 {
			return fmt.Errorf("不支持发射攻击指令版本 %d，请更新程序", p.Version)
		}
		return p.validateStrike()
	}
	if p != nil && (p.Orbit != nil || p.NoImpulse || p.Inputs.has("noImpulse") || p.Inputs.has("attacker") || p.StoredStats != "" || p.InheritStats || p.SkipStats || p.Damage.IgnoreDefense != 0 || p.Probe != "" || p.Timing != "" || p.Clock != "" || p.Order != "" || p.Role != "" || p.Index != nil || p.Aura != nil || p.Callbacks != nil || p.NativeBeam || p.Delay != 0 || p.Limit != 0 || len(p.Sites) != 0) {
		return fmt.Errorf("新版发射攻击缺少版本号 version=2")
	}
	if p == nil || p.Damage.Label == "" || !contains([]string{"charge", "normal", "skill", "burst", "plunge"}, p.Damage.Tag) {
		return fmt.Errorf("缺少有效伤害请求")
	}
	if p.Targets != nil {
		if err := p.Targets.check(0); err != nil {
			return err
		}
	} else if p.SetOnly {
		return fmt.Errorf("仅集合发射需要连接目标")
	}
	if actorElements[p.Damage.Element] == 0 && p.Damage.Element != "physical" {
		return fmt.Errorf("元素无效")
	}
	if !contains([]string{"owner", "primary", "victim"}, p.Center) || !contains([]string{"box", "circle", "fan"}, p.Area.Shape) || !p.Area.validWidth() || p.Area.Length <= 0 && p.Area.Shape == "box" || p.Area.Limit < 0 || p.Area.Limit > 64 {
		return fmt.Errorf("发射范围、中心或命中限制无效")
	}
	if !contains([]string{"none", "normal", "skill", "burst", "sweep", "beam", "plunge", "charge"}, p.ICD) || p.Snapshot < 0 || p.Damage.Delay < p.Snapshot || p.Damage.Delay > 3600 || p.Units < 0 || p.Units > 4 || p.Hitlag < 0 || p.Hitlag > 360 || p.Factor < 0 || p.Factor > 1 {
		return fmt.Errorf("快照、命中、附着或卡肉参数无效")
	}
	return nil
}

func (o *abilityOverride) launch(a CharAction) {
	if a.Launch.Version == 2 {
		o.strike(a)
		return
	}
	p := o.sampleLaunch(a.Launch, a.Node)
	if p == nil {
		return
	}
	h := p.Damage
	ai := info.AttackInfo{ActorIndex: o.owner.Index(), Abil: h.Label, AttackTag: abilityTag(h.Tag), Element: abilityElement(h.Element), Durability: info.Durability(25 * p.Units),
		PoiseDMG: h.Poise, Mult: o.eval(h.Mult), HitlagFactor: p.Factor, HitlagHaltFrames: p.Hitlag, CanBeDefenseHalted: p.DefenseHalt}
	setStrikeTags(&ai, p, int(o.eval(p.Reaction)))
	center := o.c.Combat.Player()
	if p.Center == "primary" {
		center = o.c.Combat.PrimaryTarget()
	}
	var ap info.AttackPattern
	area, valid := o.port.sampleArea(p.Area)
	if !valid {
		return
	}
	switch {
	case p.Center == "victim":
		if o.hook == nil || o.hook.target == nil {
			return
		}
		ap = combat.NewSingleTargetHit(o.hook.target.Key())
	default:
		ap = area.pattern(center)
	}
	if p.Targets != nil {
		ap.Selected = map[info.TargetKey]info.Target{}
		for _, q := range o.port.selectObjects(p.Targets) {
			if q.t != nil {
				ap.Selected[q.t.Key()] = q.t
			}
		}
		if len(ap.Selected) == 0 {
			return
		}
		ap.SelectionOnly = p.SetOnly && p.Center != "victim"
	}
	ap.TargetLimit = area.Limit
	delay := h.Delay
	if p.Travel != "" {
		if dt, ok := o.inputs[p.Travel]; ok {
			delay = p.Snapshot + min(3600, max(0, dt))
		}
	}
	var cb info.AttackCBFunc
	if len(a.Then) > 0 {
		x := o.contextObject
		restore := o.port.capture()
		cb = func(r info.AttackCB) {
			if r.Target.Type() != info.TargettableEnemy {
				return
			}
			prev := o.hook
			o.hook = &actorEvent{target: r.Target, attack: r.AttackEvent, damage: r.Damage}
			// The hit already in flight still resolves. Its object-only program
			// must never act on a successor occupying the same slot.
			if x == nil {
				o.actions(a.Then, o.src)
			} else if x.alive() {
				x.enter(restore, func() { o.actions(a.Then, o.src) })
			}
			o.hook = prev
		}
	}
	o.c.QueueAttack(ai, ap, p.Snapshot, delay, cb)
}

type actorEvent struct {
	target info.Target
	attack *info.AttackEvent
	damage float64
}

// Pre-action listeners run in other graphs as well (passives, constellations).
// Expose the incoming command only for the duration of that notification.
// Previously the listener read the last action in its own graph.
func (o *abilityOverride) notifyInput(ev string, args map[string]int) {
	old := o.inputs
	o.inputs = args
	defer func() { o.inputs = old }()
	o.lifecycle(ev)
}

func (a *customActor) notify(ev string, args map[string]int) {
	if a.bus == nil {
		return
	}
	for _, o := range a.bus.graphs {
		o.notifyInput(ev, args)
	}
}
func (a *customActor) bindActorEvents() {
	for _, binding := range []struct {
		e event.Event
		k string
	}{{event.OnEnemyDamage, "damage"}, {event.OnEnemyHit, "hit"}, {event.OnCharacterSwap, "arrive"}, {event.OnHeal, "heal"}} {
		var gs []*abilityOverride
		for _, g := range a.bus.graphs {
			if slices.ContainsFunc(g.spec.Rules, func(r CharRule) bool { return r.Event == binding.k }) {
				gs = append(gs, g)
			}
		}
		if len(gs) == 0 {
			continue
		}
		depth := 0
		a.Core.Events.Subscribe(binding.e, func(args ...any) {
			if depth >= 12 {
				return
			}
			ev := actorEvent{}
			if binding.k == "heal" {
				h, ok := args[0].(*info.HealInfo)
				if !ok || h.Caller != a.Index() {
					return
				}
				ev.damage, _ = args[2].(float64)
			} else if binding.k == "arrive" {
				if args[1].(int) != a.Index() {
					return
				}
			} else {
				ev.attack, _ = args[1].(*info.AttackEvent)
				if ev.attack == nil || ev.attack.Info.ActorIndex != a.Index() {
					return
				}
				ev.target, _ = args[0].(info.Target)
				if ev.target == nil || ev.target.Type() != info.TargettableEnemy {
					return
				}
				if len(args) > 2 {
					ev.damage, _ = args[2].(float64)
				}
			}
			depth++
			for _, o := range gs {
				old := o.hook
				o.hook = &ev
				o.lifecycle(binding.k)
				o.hook = old
			}
			depth--
		}, fmt.Sprintf("actor-event-%s-%d", binding.k, a.Index()))
	}
}

func (o *abilityOverride) statusKey(k string) string {
	switch k {
	case "polestar":
		return reactable.PolestarFieldKey
	case "swirl":
		return reactable.RadianceSwirlKey
	}
	if o.gearMount() != nil {
		return fmt.Sprintf("actor-%d-%s-%s", o.owner.Index(), o.port.id, k)
	}
	return fmt.Sprintf("actor-%d-%s", o.owner.Index(), k)
}

func setStrikeTags(ai *info.AttackInfo, p *LaunchSpec, reaction int) {
	h := p.Damage
	switch h.StrikeKind {
	case "slash":
		ai.StrikeType = attacks.StrikeTypeSlash
	case "spear":
		ai.StrikeType = attacks.StrikeTypeSpear
	case "pierce":
		ai.StrikeType = attacks.StrikeTypePierce
	}
	if p.Blunt {
		ai.StrikeType = attacks.StrikeTypeBlunt
	}
	if h.Beam {
		ai.AdditionalTags = []attacks.AttackTag{attacks.AttackTagSandroneBeam}
	}
	ai.PlungeImpact = h.PlungeImpact
	if h.Nightsoul {
		ai.AdditionalTags = append(ai.AdditionalTags, attacks.AttackTagNightsoul)
	}
	ai.ICDGroup = attacks.ICDGroupDefault
	switch p.ICD {
	case "pair":
		ai.ICDTag = strikeTagChoices[p.ICDTag].value
		ai.ICDGroup = strikeGroupChoices[p.ICDGroup].value
	case "projection":
		ai.ICDTag = attacks.ICDTagElementalArt
		ai.ICDGroup = attacks.ICDGroupAlhaithamProjectionAttack
	case "mirrorCharge":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupAlhaithamExtraAttack
	case "frostCharge":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupAyakaExtraAttack
	case "boltCharge":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupYaeCharged
	case "dash":
		ai.ICDTag = attacks.ICDTagDash
	case "cluster":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupTighnari
	case "lyneyHat":
		ai.ICDTag = attacks.ICDTagLyneyEndBoom
		ai.ICDGroup = attacks.ICDGroupLyneyExtra
	case "lyneyFire":
		ai.ICDTag = attacks.ICDTagLyneyEndBoomEnhanced
		ai.ICDGroup = attacks.ICDGroupLyneyExtra
	case "rain":
		ai.ICDTag = attacks.ICDTagElementalBurst
		ai.ICDGroup = attacks.ICDGroupAmber
	case "rangedAmber":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupAmber
	case "rangedSigewinne":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupSigewinne
	case "rangedVenti":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupVenti
	case "breakthrough":
		ai.ICDTag = attacks.ICDTagYelanBreakthrough
		ai.ICDGroup = attacks.ICDGroupYelanBreakthrough
	case "poleCharge":
		ai.ICDTag = attacks.ICDTagExtraAttack
		ai.ICDGroup = attacks.ICDGroupPoleExtraAttack
	case "normalExtra":
		ai.ICDTag = attacks.ICDTagNormalAttack
		ai.ICDGroup = attacks.ICDGroupPoleExtraAttack
	case "lisa":
		ai.ICDTag = attacks.ICDTagLisaElectro
	case "mona":
		ai.ICDTag = attacks.ICDTagMonaWaterDamage
	case "klee":
		ai.ICDTag = attacks.ICDTagKleeFireDamage
	case "normal":
		ai.ICDTag = attacks.ICDTagNormalAttack
	case "skill":
		ai.ICDTag = attacks.ICDTagElementalArt
	case "burst":
		ai.ICDTag = attacks.ICDTagElementalBurst
	case "sweep":
		ai.ICDTag = attacks.ICDTagSandroneExtraAttackSweepingFire
		ai.ICDGroup = attacks.ICDGroupSandroneSweepingFire
	case "beam":
		ai.ICDTag = attacks.ICDTagSandroneExtraAttackLaser
	case "charge":
		ai.ICDTag = attacks.ICDTagExtraAttack
	case "plunge":
		ai.ICDTag = attacks.ICDTagNone
	}
	switch reaction {
	case 1:
		ai.AttackTag = attacks.AttackTagDirectStellarConduct
	case 2:
		ai.AttackTag = attacks.AttackTagDirectStellarSwirl
	}
	if ai.AttackTag.IsStellarDirect() {
		if ai.AttackTag == attacks.AttackTagDirectStellarConduct {
			ai.Abil += "（星超导）"
		} else {
			ai.Abil += "（星扩散）"
		}
		if p.AlternatePoise > 0 {
			ai.PoiseDMG = p.AlternatePoise
		}
		ai.Durability = 0
		ai.IgnoreDefPercent = 1
	}
}
