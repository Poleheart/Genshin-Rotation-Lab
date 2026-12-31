// Anastasya / 安娜丝塔夏. Combat rules for version 7.3.
package anastasya

import (
	"fmt"
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/internal/template/starblessing"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/reactable"
	"math/bits"
)

func init() { core.RegisterCharFunc(keys.Anastasya, NewChar) }

type char struct {
	quick        bool // Optional fast cancels calibrated separately from the C0 trial.
	earlyVerdict bool // Separately opt into normal attacks during verdict recovery.
	*tmpl.Character
	steadyEnd                                  int
	crownUntil, crownID, gloryUntil            int
	loveUntil, nightUntil                      int
	sealEnd, sealID, sharedUntil, releaseUntil int
	sealed, available                          uint8
	removeGate                                 func()
	verdict                                    int
	loveArmed, wasGlory                        bool
	medalEnd, teamCritUntil, ownBoostUntil     int
	c6Ready, c6TeamEnd, c6SelfEnd              int
	c6Love, c6Glory                            bool
	fullMedalShot                              bool
	rawEnd, grants                             int
	nextStamp                                  map[damageStamp]struct{}
	stampFrame                                 int
	thirdLanceStart, thirdLanceLength          int
}

func NewChar(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := &char{Character: tmpl.NewWithWrapper(s, w), quick: p.Params["quick"] == 1,
		earlyVerdict: p.Params["early_verdict"] == 1}
	c.EnergyMax = 50
	c.NormalHitNum = 5
	c.SkillCon = 5
	c.BurstCon = 3
	w.Character = c
	return nil
}
func (c *char) Init() error {
	starblessing.Install(c.Character, true)
	if c.Base.Ascension >= 4 {
		flags := c.Core.Flags.Custom
		flags[reactable.PolestarPulseBonusKey] = 1
		flags[reactable.StellarVortexLevelKey] = 1
		flags[reactable.StellarSwirlMultiplierKey] = .1
	}
	c.installSupport()
	c.Core.Player.AddConditionalPoise(c.Index(), "anastasya-glory", .75, c.glory)
	c.Core.Player.AddConditionalPoise(c.Index(), "anastasya-command", 1, func() bool { return c.flag(c.steadyEnd) })
	c.Core.Events.Subscribe(event.OnCharacterSwap, c.swap, "anastasya-swap")
	c.Core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
		if c.sealed == 0 || c.wasGlory || args[2].(float64) <= 0 {
			return
		}
		ae := args[1].(*info.AttackEvent)
		if !ae.Info.AttackTag.IsStellar() {
			return
		}
		// One attack hitting several enemies advances the bar once.
		if c.stampFrame != c.Core.F || c.nextStamp == nil {
			c.stampFrame = c.Core.F
			c.nextStamp = map[damageStamp]struct{}{}
		}
		v := damageStamp{ae.Info.ActorIndex, ae.SourceFrame, ae.Info.Abil}
		if _, seen := c.nextStamp[v]; seen {
			return
		}
		c.nextStamp[v] = struct{}{}
		c.shorten(2)
	}, "anastasya-seal")
	return nil
}
func (c *char) flag(end int) bool { return end > 0 && c.Core.F < end }
func (c *char) remaining(end int) int {
	if end == 0 {
		return 0
	}
	return max(0, end-c.Core.F)
}
func (c *char) glory() bool   { return c.flag(c.gloryUntil) }
func (c *char) learned() bool { return c.Base.Ascension >= 1 }

func (c *char) NextQueueItemIsValid(k keys.Char, a action.Action, p map[string]int) error {
	if gap := p["restart_gap"]; a == action.ActionAttack && gap != 0 && !c.Core.Player.IsAnimationLocked(a) && !c.validRestart(gap) {
		return fmt.Errorf("枪击重起试验需接在第三枪后，间隔应大于该枪完整动作且不超过 600 帧")
	}
	// A blocked graph may receive a final attempt for its failure branch.
	// A forced native skill has no such branch. Reject it before OnSkill.
	if a == action.ActionSkill && p["special"] != 0 && !c.Core.Player.IsAnimationLocked(a) {
		if p["hold"] != 0 {
			return fmt.Errorf("安娜丝塔夏的长按战技与「裁灭」不能同时指定")
		}
		if !c.special() && !(c.sealed != 0 && c.wasGlory) {
			return fmt.Errorf("尚未获得「裁灭」或次数已用完，请在「荣耀」下施放元素爆发并解封队友")
		}
	}
	if c.glory() && (a == action.ActionAim || a == action.ActionCharge) {
		return fmt.Errorf("安娜丝塔夏持有「荣耀」时无法使用重击")
	}
	return c.Character.NextQueueItemIsValid(k, a, p)
}
func (c *char) ActionReady(a action.Action, p map[string]int) (bool, action.Failure) {
	if gap := p["restart_gap"]; a == action.ActionAttack && gap != 0 && !c.LabCanRestartNormal(gap) {
		if c.validRestart(gap) {
			return false, action.ActionInterval
		}
		return false, action.GraphBlocked
	}
	if a == action.ActionSkill && p["hold"] == 0 {
		if c.special() {
			return true, action.NoFailure
		}
		// A queued tap may become a special attack before the original skill
		// cooldown expires. A forced special cannot fall through to a normal cast.
		if p["special"] != 0 {
			if c.sealed != 0 && c.wasGlory {
				return false, action.SkillCD
			}
			return false, action.GraphBlocked
		}
	}
	return c.Character.ActionReady(a, p)
}
func (c *char) special() bool {
	return c.glory() && ((c.flag(c.releaseUntil) && c.available != 0 && c.verdict < 3) || (c.c6Glory && c.flag(c.c6SelfEnd)))
}
func (c *char) Cooldown(a action.Action) int {
	if a == action.ActionSkill && c.special() {
		return 0
	}
	return c.Character.Cooldown(a)
}
func (c *char) Charges(a action.Action) int {
	if a == action.ActionSkill && c.special() {
		return 1
	}
	return c.Character.Charges(a)
}

// Resolve the first press of a released teammate's key without performing
// a swap. This query must remain pure while the evaluator waits for recovery.
func (c *char) SwapSkill(target int) (map[string]int, bool) {
	if !c.glory() || !c.wasGlory || !c.flag(c.releaseUntil) || c.available&(1<<target) == 0 {
		return nil, false
	}
	return map[string]int{"release": target + 1, "special": 1}, true
}
func (c *char) Condition(fields []string) (any, error) {
	if len(fields) > 0 {
		switch fields[0] {
		case "honor", "glory":
			return c.remaining(c.gloryUntil), nil
		case "crown":
			return c.remaining(c.crownUntil), nil
		case "seal":
			return c.remaining(c.sealEnd), nil
		case "verdict":
			return c.verdict, nil
		}
	}
	return c.Character.Condition(fields)
}
func (c *char) LabActorResources() map[string]float64 {
	x := map[string]float64{}
	for k, end := range map[string]int{"苍星圣冕剩余帧": c.crownUntil, "荣耀剩余帧": c.gloryUntil, "致新世界剩余帧": c.loveUntil, "永夜将明剩余帧": c.nightUntil, "荣勋剩余帧": c.medalEnd, "封存剩余帧": c.sealEnd, "解封战技剩余帧": c.releaseUntil} {
		if end > 0 {
			x[k] = float64(c.remaining(end))
		}
	}
	if c.sealed != 0 {
		cap := 100
		if c.wasGlory {
			cap = 120
		}
		x["解封进度"] = float64(cap) - float64(c.remaining(c.rawEnd))/12
		x["解封进度上限"] = float64(cap)
	}
	if c.flag(c.releaseUntil) && c.wasGlory {
		x["裁灭已施放段数"] = float64(c.verdict)
		x["裁灭剩余次数"] = float64(bits.OnesCount8(c.available))
	}
	if c.Base.Cons >= 6 {
		x["六命额外裁灭就绪"] = 0
		x["六命额外凯旋就绪"] = 0
		if c.glory() && c.c6Glory && c.flag(c.c6SelfEnd) {
			x["六命额外裁灭就绪"] = 1
		}
		if c.c6Love && c.flag(c.c6TeamEnd) {
			x["六命额外凯旋就绪"] = 1
		}
		x["六命圣敕冷却帧"] = float64(c.remaining(c.c6Ready))
		x["六命荣耀擢升剩余帧"] = float64(c.remaining(c.c6SelfEnd))
		x["六命慈爱擢升剩余帧"] = float64(c.remaining(c.c6TeamEnd))
	}
	if c.flag(c.releaseUntil) && !c.wasGlory && c.available != 0 {
		x["凯旋就绪"] = 1
	}
	if c.glory() {
		x["荣耀"] = 1
	} else {
		x["慈爱"] = 1
	}
	return x
}

// Stellar-Conduct has priority if both types of Radiance overlap.
func (c *char) stellar(hit *info.AttackInfo, conduct, swirl float64, force bool) {
	if c.StatusIsActive(reactable.PolestarFieldKey) {
		hit.Mult, hit.AttackTag = conduct, attacks.AttackTagDirectStellarConduct
	} else if c.StatusIsActive(reactable.RadianceSwirlKey) {
		hit.Mult, hit.AttackTag = swirl, attacks.AttackTagDirectStellarSwirl
	} else if force {
		hit.Mult, hit.AttackTag = conduct, attacks.AttackTagDirectStellarConduct
	} else {
		return
	}
	hit.Element = attributes.Cryo
	hit.Durability = 0
	hit.ICDTag = attacks.ICDTagNone
	hit.IgnoreDefPercent = 1
	hit.IgnoreInfusion = true
}
func (c *char) boost() float64 {
	if c.flag(c.ownBoostUntil) {
		return 1.30
	}
	return 1
}
