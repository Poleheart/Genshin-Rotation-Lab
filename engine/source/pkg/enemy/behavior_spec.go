// RotationLab extension. AGPL-3.0-or-later.
// The behavior document is immutable. Position, cooldowns and evasion belong
// to one target or one party in one iteration, never to the installed document.
package enemy

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
)

// BehaviorOptions is omitted entirely for old plans. Profiles are supplied by
// the encounter adapter or by an enemy graph, never merged by matching names.
type BehaviorOptions struct {
	OmitDecisions bool              `json:"omitDecisions,omitempty"`
	Mode          string            `json:"mode"`
	Damage        float64           `json:"damage"`
	DashStart     int               `json:"dashStart"`
	DashFrames    int               `json:"dashFrames"`
	BurstFrames   int               `json:"burstFrames"`
	Profiles      []BehaviorProfile `json:"profiles,omitempty"`
}

type BehaviorProfile struct {
	PoiseLimit      float64        `json:"poiseLimit,omitempty"`
	PoiseDelay      int            `json:"poiseDelay,omitempty"`
	PoiseRegen      float64        `json:"poiseRegen,omitempty"`
	PoiseBreak      int            `json:"poiseBreak,omitempty"`
	SightMargin     float64        `json:"sightMargin,omitempty"`
	MoveMargin      float64        `json:"moveMargin,omitempty"`
	ReacquireFrames int            `json:"reacquireFrames,omitempty"`
	TargetLeader    int            `json:"targetLeader,omitempty"`
	TauntRange      float64        `json:"tauntRange,omitempty"`
	Node            string         `json:"node"`
	Name            string         `json:"name"`
	Slot            int            `json:"slot,omitempty"` // 1-based. 0 is a shared default for primary targets only.
	Speed           float64        `json:"speed"`          // m/s
	Turn            float64        `json:"turn"`           // degrees/s
	Near            float64        `json:"near"`
	Far             float64        `json:"far"`
	Sight           float64        `json:"sight"`
	Leash           float64        `json:"leash"`
	Delay           int            `json:"delay"`
	StopOnBreak     bool           `json:"stopOnBreak,omitempty"`
	Interrupt       int            `json:"interrupt,omitempty"`
	RestStage       int            `json:"restStage,omitempty"`
	Defeat          *BehaviorField `json:"defeat,omitempty"`
	Moves           []BehaviorMove `json:"moves"`
}

// A detached field retains its source instance, position and damage scale.
// Attached to a strike, the first pulse follows it by one interval.
// Attached to defeat, the explosion is the first pulse.
type BehaviorField struct {
	Name         string             `json:"name"`
	Element      attributes.Element `json:"element"`
	Radius       float64            `json:"radius"`
	Power        float64            `json:"power"`
	Interval     int                `json:"interval"`
	Count        int                `json:"count"`
	Aura         float64            `json:"aura,omitempty"`
	Reactive     bool               `json:"reactive,omitempty"`
	AuraICD      int                `json:"auraICD,omitempty"`
	ReactionBase float64            `json:"reactionBase,omitempty"`
	FreezeFrames int                `json:"freezeFrames,omitempty"`
	Undodgeable  bool               `json:"undodgeable,omitempty"`
}

func hostileBounds(icd, freeze int, base float64) bool {
	return icd >= 0 && icd <= 10800 && freeze >= 0 && freeze <= 600 && phaseBound(base, 0, 999999)
}

func (z *BehaviorField) valid() bool {
	return z == nil || validPhaseName(z.Name) && z.Element >= attributes.Pyro && z.Element <= attributes.Physical &&
		phaseBound(z.Radius, .01, 400) && phaseBound(z.Power, 0, 100) && phaseBound(z.Aura, 0, 4) && hostileBounds(z.AuraICD, z.FreezeFrames, z.ReactionBase) &&
		z.Interval >= 1 && z.Interval <= 3600 && z.Count >= 1 && z.Count <= 120 && z.Interval*z.Count <= 10800
}

// Per-part overrides belong to the move, never to its shared damage node.
// A nil power is invalid. Zero is an explicit contact-only override.
type BehaviorPower struct {
	Part  int      `json:"part"`
	Power *float64 `json:"power"`
}

func (m *BehaviorMove) partPower(part int) float64 {
	for i := range m.PartPowers {
		v := &m.PartPowers[i]
		if v.Part == part {
			return *v.Power
		}
		if v.Part > part {
			break
		}
	}
	return m.Power
}

type BehaviorMove struct {
	ContinuousCharge bool `json:"continuousCharge,omitempty"` // one locked path for all contiguous contact windows
	HaltOnHit        bool `json:"haltOnHit,omitempty"`        // auto only, keep the original recovery clock
	ContactFrames    int  `json:"contactFrames,omitempty"`    // count contacts instead of scheduled parts for power

	Command      *BehaviorCommand   `json:"command,omitempty"`
	ArmorFrames  int                `json:"armorFrames,omitempty"`
	Strategy     *BehaviorStrategy  `json:"strategy,omitempty"`
	PartPowers   []BehaviorPower    `json:"partPowers,omitempty"`
	ConfirmFirst bool               `json:"confirmFirst,omitempty"`
	DebtPct      float64            `json:"debtPct,omitempty"`
	BleedFrames  int                `json:"bleedFrames,omitempty"`
	DebtMulti    float64            `json:"debtMulti,omitempty"`
	Retarget     bool               `json:"retarget,omitempty"`
	After        string             `json:"after,omitempty"`
	FollowOn     string             `json:"followOn,omitempty"`
	FollowWindow int                `json:"followWindow,omitempty"`
	FocusFrames  int                `json:"focusFrames,omitempty"`
	RestFrames   int                `json:"restFrames,omitempty"`
	StreakLimit  int                `json:"streakLimit,omitempty"`
	StreakFrames int                `json:"streakFrames,omitempty"`
	Ram          bool               `json:"ram,omitempty"`
	Leap         bool               `json:"leap,omitempty"` // move the actor onto the locked site on impact in auto mode
	Field        *BehaviorField     `json:"field,omitempty"`
	Node         string             `json:"node"`
	Name         string             `json:"name"`
	Shape        string             `json:"shape"`
	Element      attributes.Element `json:"element"`
	Reach        float64            `json:"reach"`
	Width        float64            `json:"width,omitempty"`
	Angle        float64            `json:"angle,omitempty"`
	Offset       float64            `json:"offset,omitempty"`
	Min          float64            `json:"min,omitempty"`
	Max          float64            `json:"max"`
	Windup       int                `json:"windup"` // ticks after start until the first active frame
	Lock         int                `json:"lock"`   // last tick that can sample the target
	Active       int                `json:"active"`
	Hits         int                `json:"hits"`
	Gap          int                `json:"gap,omitempty"`
	Recovery     int                `json:"recovery"`
	Cooldown     int                `json:"cooldown"`
	First        int                `json:"first"` // fixed schedule, relative to spawn
	Every        int                `json:"every"`
	Power        float64            `json:"power"`
	Poise        float64            `json:"poise,omitempty"`
	Aura         float64            `json:"aura,omitempty"`
	Reactive     bool               `json:"reactive,omitempty"`
	AuraICD      int                `json:"auraICD,omitempty"`
	ReactionBase float64            `json:"reactionBase,omitempty"`
	FreezeFrames int                `json:"freezeFrames,omitempty"`
	Priority     int                `json:"priority,omitempty"`
	Stage        int                `json:"stage,omitempty"`
	Gate         string             `json:"gate,omitempty"`
	HPBelow      float64            `json:"hpBelow,omitempty"`
	Reaim        bool               `json:"reaim,omitempty"`
	Undodgeable  bool               `json:"undodgeable,omitempty"`
	Home         bool               `json:"home,omitempty"`
	// Optional expression, evaluated once at candidate selection.
	When *PhaseValue `json:"when,omitempty"`
}

func (m *BehaviorMove) length() int {
	return m.Windup + (m.Hits-1)*m.Gap + m.Active + m.Recovery
}

var installedBehavior *BehaviorOptions

func InstallBehavior(opts *BehaviorOptions, graph *PhaseProgram) {
	installedBehavior = opts
	if opts != nil && graph != nil && len(graph.Behaviors) > 0 {
		x := *opts
		x.Profiles = graph.Behaviors
		installedBehavior = &x
	}
}

func ValidateBehavior(opts *BehaviorOptions, graph *PhaseProgram) error {
	if opts == nil {
		return nil
	}
	if opts.Mode != "auto" && opts.Mode != "fixed" || !phaseBound(opts.Damage, 0, 999999) ||
		opts.DashStart < 0 || opts.DashStart > 60 || opts.DashFrames < 0 || opts.DashFrames > 120 ||
		opts.BurstFrames < -1 || opts.BurstFrames > 600 {
		return fmt.Errorf("敌人行为模式、攻击基数或闪避设置无效")
	}
	if graph != nil && len(graph.Behaviors) > 0 {
		if len(opts.Profiles) > 0 {
			return fmt.Errorf("不能同时使用两份敌人行为定义")
		}
		return nil // already checked by ValidatePhase
	}
	if len(opts.Profiles) == 0 {
		return fmt.Errorf("没有可用的敌人行为定义")
	}
	// Native encounters can include a boss and five summoned ducklings.
	return validateProfileSlots(opts.Profiles, devices+1)
}

// The existing phase graph contract still has five authored slots.
func validateProfiles(profiles []BehaviorProfile) error {
	return validateProfileSlots(profiles, 5)
}

func validateProfileSlots(profiles []BehaviorProfile, limit int) error {
	if len(profiles) > limit {
		return fmt.Errorf("敌人行动配置最多 %d 组", limit)
	}
	slots := map[int]bool{}
	nodes := map[string]bool{}
	unique := func(s string) bool {
		if !validPhaseName(s) || nodes[s] {
			return false
		}
		nodes[s] = true
		return true
	}
	budget := 2048
	for i := range profiles {
		p := &profiles[i]
		if !unique(p.Node) || !validPhaseName(p.Name) || p.Slot < 0 || p.Slot > limit || slots[p.Slot] {
			return fmt.Errorf("敌人行为 %q 的名称、编号或成员槽重复或无效", p.Node)
		}
		if !p.Defeat.valid() {
			return fmt.Errorf("敌人行为 %s 的退场区域名称、元素、范围、倍率、间隔或次数无效", p.Node)
		}
		slots[p.Slot] = true
		if len(p.Moves) < 1 || len(p.Moves) > 24 || !phaseBound(p.Speed, 0, 60) || !phaseBound(p.Turn, 1, 3600) ||
			!phaseBound(p.Near, 0, 200) || !phaseBound(p.Far, p.Near, 200) || !phaseBound(p.Sight, max(.1, p.Far), 400) ||
			!phaseBound(p.Leash, 0, 400) || p.Delay < 0 || p.Delay > 10800 || p.RestStage < 0 || p.RestStage > 9999 || p.Interrupt < 0 || p.Interrupt > 3600 {
			return fmt.Errorf("敌人行为 %s 的速度、转速、接近距离、警戒或招式数量无效", p.Node)
		}
		if !phaseBound(p.TauntRange, 0, 100) {
			return fmt.Errorf("敌人行为 %s 的诱敌距离应为 0 到 100 米", p.Node)
		}
		if err := p.validateTargeting(profiles, limit); err != nil {
			return err
		}
		if err := validateFollows(p); err != nil {
			return err
		}
		if err := p.validateStrategy(&budget); err != nil {
			return err
		}
		if err := p.validatePoise(); err != nil {
			return err
		}
		for j := range p.Moves {
			m := &p.Moves[j]
			if err := m.validateMemory(); err != nil {
				return err
			}
			if !unique(m.Node) || !validPhaseName(m.Name) || m.Element < attributes.Pyro || m.Element > attributes.Physical {
				return fmt.Errorf("敌人招式 %q 的名称、编号或元素无效", m.Node)
			}
			if !phaseBound(m.Min, 0, 400) || !phaseBound(m.Max, max(.01, m.Min), 400) || !phaseBound(m.Reach, .01, 400) ||
				!phaseBound(m.Width, 0, 200) || !phaseBound(m.Angle, 0, 360) || !phaseBound(m.Offset, -100, 100) {
				return fmt.Errorf("敌人招式 %s 的选招距离或攻击范围无效", m.Node)
			}
			lastPart := 0
			for _, v := range m.PartPowers {
				if v.Part <= lastPart || v.Part > m.Hits || v.Power == nil || !phaseBound(*v.Power, 0, 100) {
					return fmt.Errorf("敌人招式 %s 的分段倍率无效。段号需按升序排列、在段数内且不重复，倍率须为 0 到 100", m.Node)
				}
				lastPart = v.Part
			}
			if !phaseBound(m.DebtPct, 0, 1000) || !phaseBound(m.DebtMulti, 0, 100) || m.BleedFrames < 0 || m.BleedFrames > 3600 || m.BleedFrames > 0 && m.DebtPct <= 0 {
				return fmt.Errorf("敌人招式 %s 的生命之契、流失间隔或有契倍率无效", m.Node)
			}
			if m.Ram && m.Shape != "charge" {
				return fmt.Errorf("敌人招式 %s 需要突进形状才能触发成员碰撞", m.Node)
			}
			if m.ContinuousCharge && (m.Shape != "charge" || m.Hits < 2 || m.Reaim || m.Active != m.Gap) {
				return fmt.Errorf("敌人招式 %s 的连续突进要求突进形状、至少两段、段间隔等于有效帧且关闭每段重瞄", m.Node)
			}
			if m.HaltOnHit && !m.ContinuousCharge {
				return fmt.Errorf("敌人招式 %s 的命中停判需要开启连续突进", m.Node)
			}
			if m.ContactFrames < 0 || m.ContactFrames > 10800 || m.ContactFrames > 0 && len(m.PartPowers) == 0 {
				return fmt.Errorf("敌人招式 %s 的连击计时须为 0 至 10800 帧，启用时需要指定段倍率", m.Node)
			}
			if m.Leap && m.Shape != "site" {
				return fmt.Errorf("敌人招式 %s 需要锁定落点形状才能跳跃至落点", m.Node)
			}
			if !m.Field.valid() || m.Field != nil && m.Shape != "site" && m.Shape != "circle" {
				return fmt.Errorf("敌人招式 %s 的留场区域参数无效，或未使用圆形、锁定落点", m.Node)
			}
			switch m.Shape {
			case "box", "shot", "charge", "ring":
				if m.Width <= 0 {
					return fmt.Errorf("敌人招式 %s 的宽度必须大于 0", m.Node)
				}
			case "fan", "sweep":
				if m.Angle <= 0 || m.Shape == "sweep" && m.Width <= 0 {
					return fmt.Errorf("敌人招式 %s 的扇形或扫射参数无效", m.Node)
				}
			case "circle", "site":
			default:
				return fmt.Errorf("敌人招式 %s 的攻击形状不受支持", m.Node)
			}
			if m.Windup < 0 || m.Windup > 3600 || m.Lock < 0 || m.Lock > m.Windup || m.Active < 1 || m.Active > 3600 ||
				m.Hits < 1 || m.Hits > 60 || m.Gap < 0 || m.Gap > 3600 || m.Hits > 1 && m.Gap < m.Active ||
				m.Recovery < 0 || m.Recovery > 10800 || m.Cooldown < 0 || m.Cooldown > 10800 || m.First < 0 || m.First > 10800 ||
				m.Every < 0 || m.Every > 10800 || m.length() > 10800 || m.Every > 0 && m.Every < m.length() {
				return fmt.Errorf("敌人招式 %s 的锁定、判定、连击或固定行动轴时间无效", m.Node)
			}
			if !phaseBound(m.Power, 0, 100) || !phaseBound(m.Poise, 0, 1000) || !phaseBound(m.Aura, 0, 4) || !hostileBounds(m.AuraICD, m.FreezeFrames, m.ReactionBase) ||
				!phaseBound(m.HPBelow, 0, 100) || m.Stage < 0 || m.Stage > 9999 || m.Priority < 0 || m.Priority > 9999 {
				return fmt.Errorf("敌人招式 %s 的倍率、削韧、附着或条件无效", m.Node)
			}
			switch m.Gate {
			case "", "any", "shield", "clear", "mechanism", "normal", "weak":
			default:
				return fmt.Errorf("敌人招式 %s 的机制条件无效", m.Node)
			}
			if m.When != nil && !m.When.check(0, &budget) {
				return fmt.Errorf("敌人招式 %s 的判断表达式无效", m.Node)
			}
		}
	}
	return validateCommands(profiles)
}
