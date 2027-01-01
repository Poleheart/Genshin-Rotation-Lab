// RotationLab. AGPL-3.0-or-later.
// Limited models for planning. Talent multipliers are tabulated. Timings,
// particle yields, optional follow-ups and periodic hit counts are approximations.
package labextra

import (
	"fmt"
	tmpl "github.com/genshinsim/gcsim/internal/template/character"
	"github.com/genshinsim/gcsim/internal/template/polearm"
	"github.com/genshinsim/gcsim/pkg/core"
	"github.com/genshinsim/gcsim/pkg/core/action"
	t "github.com/genshinsim/gcsim/pkg/core/attacks"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
)

type model struct {
	*tmpl.Character
	id                  string
	el                  a.Element
	next, stage, points int
	lohenState
	vesnaState
	artilleryState
	detectorState
}

func init() {
	for _, k := range []keys.Char{keys.Lohen, keys.Mitya, keys.Valeriy, keys.Vesna} {
		core.RegisterCharFunc(k, create)
	}
}
func create(s *core.Core, w *character.CharWrapper, p info.CharacterProfile) error {
	c := &model{Character: tmpl.NewWithWrapper(s, w), id: w.Base.Key.String()}
	c.EnergyMax = 60
	c.NormalHitNum = 3
	c.SkillCon = 3
	c.BurstCon = 5
	switch c.id {
	case "lohen":
		enabled, ok := p.Params["hexerei"]
		c.IsHexerei = !ok || enabled != 0
		c.el = a.Cryo
		c.NormalHitNum = 5
	case "vesna":
		c.el = a.Anemo
		c.NormalHitNum = 6
	case "valeriy":
		c.el = a.Electro
		c.NormalCon = 3
		c.SkillCon = 5
		c.BurstCon = -1
	case "mitya":
		c.el = a.Electro
		c.NormalCon = 5
		c.BurstCon = -1
	}
	w.Character = c
	return nil
}
func (c *model) Init() error {
	if c.id == "lohen" {
		c.initStratagem()
	} else if c.id == "vesna" {
		c.initFormation()
	} else if c.id == "valeriy" {
		c.initArtillery()
	} else if c.id == "mitya" {
		c.initDetector()
	}
	return nil
}
func (c *model) LabActorResources() map[string]float64 {
	if c.id == "lohen" {
		return c.stratagemResources()
	} else if c.id == "vesna" {
		return c.formationResources()
	} else if c.id == "valeriy" {
		return c.artilleryResources()
	} else if c.id == "mitya" {
		return c.detectorResources()
	}
	return nil
}
func (c *model) value(kind, n int) float64 {
	level := []int{c.TalentLvlAttack(), c.TalentLvlSkill(), c.TalentLvlBurst()}[kind]
	if c.id == "lohen" && kind == 1 && c.StatusDuration(rideHigh) > 0 {
		level++
	}
	vals := values[c.id][kind][n]
	return vals[min(level, len(vals)-1)]
}
func motion(state action.AnimationState, length int) action.Info {
	return action.Info{Frames: func(action.Action) int { return length }, AnimationLength: length, CanQueueAfter: length - 1, State: state}
}
func (c *model) hit(label string, tag t.AttackTag, el a.Element, mult, flat float64, delay int) {
	icd := t.ICDTagNone
	switch tag {
	case t.AttackTagNormal:
		icd = t.ICDTagNormalAttack
	case t.AttackTagExtra:
		icd = t.ICDTagExtraAttack
	case t.AttackTagElementalArt:
		icd = t.ICDTagElementalArt
	case t.AttackTagElementalBurst:
		icd = t.ICDTagElementalBurst
	}
	hit := info.AttackInfo{ActorIndex: c.Index(), Abil: label, AttackTag: tag, ICDTag: icd, ICDGroup: t.ICDGroupDefault, StrikeType: t.StrikeTypeDefault, Element: el, Mult: mult, FlatDmg: flat}
	if el != a.Physical {
		hit.Durability = 25
		hit.IgnoreInfusion = true
	}
	var onContact info.AttackCBFunc
	if c.id == "lohen" && el == a.Cryo && (tag == t.AttackTagNormal || tag == t.AttackTagExtra) {
		hit.ICDTag, hit.ICDGroup = t.ICDTagNormalAttack, t.ICDGroupEveryOtherFiveSeconds
		onContact = c.stratagemNormal
	}
	c.Core.QueueAttack(hit, combat.NewCircleHitOnTarget(c.Core.Combat.PrimaryTarget(), nil, 2.5), delay, delay, onContact)
}
func (c *model) stance() (a.Element, int) {
	if c.id == "mitya" {
		return c.el, 0
	}
	if c.StatusIsActive(strategy) {
		return c.el, 1
	}
	if c.StatusIsActive(formation) {
		return c.el, 0
	}
	return a.Physical, 0
}
func (c *model) Attack(_ map[string]int) (action.Info, error) {
	el, kind := c.stance()
	i := c.NormalCounter + 1
	if c.id == "vesna" && c.StatusDuration(shiftWindow) > 0 {
		c.vesnaShift()
		c.AdvanceNormalIndex()
		return motion(action.NormalAttackState, 31), nil
	}
	seq := []int{i}
	if c.id == "lohen" {
		if i == 3 {
			seq = []int{3, 3, 3}
		}
		if i == 5 {
			seq = []int{5, 6}
		}
	}
	if c.id == "vesna" && i == 3 {
		seq = []int{3, 3}
	}
	for j, v := range seq {
		c.hit(fmt.Sprintf("普通攻击 %d", i), t.AttackTagNormal, el, c.value(kind, v), 0, 11+j*5)
	}
	if c.id == "vesna" && el == a.Anemo {
		c.windFeathers([]int{1, 1, 2, 1, 1, 3}[i-1], 18)
	}
	c.AdvanceNormalIndex()
	return motion(action.NormalAttackState, 28+len(seq)*3), nil
}
func (c *model) ActionStam(act action.Action, p map[string]int) float64 {
	if act == action.ActionCharge {
		if c.canDetonate() {
			return 0
		}
		_, kind := c.stance()
		return c.value(kind, map[string]int{"mitya": 5, "valeriy": 6, "vesna": 8, "lohen": 8}[c.id])
	}
	return c.Character.ActionStam(act, p)
}
func (c *model) ChargeAttack(p map[string]int) (action.Info, error) {
	el, kind := c.stance()
	n := 7
	if c.id == "valeriy" || c.id == "mitya" {
		n = 4
	}
	if c.id == "valeriy" && c.momentum >= 40 {
		c.fireMortar()
		return motion(action.ChargeAttackState, 48), nil
	}
	if c.canDetonate() {
		return c.detonate(p), nil
	}
	c.hit("重击", t.AttackTagExtra, el, c.value(kind, n), 0, 24)
	if c.id == "vesna" && el == a.Anemo {
		c.windFeathers(2, 27)
	}
	if c.id == "lohen" {
		c.hit("重击", t.AttackTagExtra, el, c.value(kind, n), 0, 30)
	}
	return motion(action.ChargeAttackState, 48), nil
}
func (c *model) plunge(hi int) (action.Info, error) {
	el, kind := c.stance()
	n := map[string]int{"lohen": 10, "vesna": 10, "valeriy": 12, "mitya": 7}[c.id]
	c.hit("下落攻击", t.AttackTagPlunge, el, c.value(kind, n+hi), 0, 27)
	if c.id == "vesna" && el == a.Anemo {
		c.windFeathers(1, 30)
	}
	m := motion(action.PlungeAttackState, 44)
	if c.id == "lohen" && hi == 0 && kind == 0 {
		m = polearm.ApplyDash(m, c.CharBody, 27)
	}
	return m, nil
}
func (c *model) HighPlungeAttack(_ map[string]int) (action.Info, error) { return c.plunge(1) }
func (c *model) LowPlungeAttack(_ map[string]int) (action.Info, error)  { return c.plunge(0) }
func (c *model) special() bool {
	return (c.id == "lohen" && c.StatusIsActive(strategy) && c.joy >= 100 && c.stage < c.maxSlashes()) || (c.id == "vesna" && c.canWindSlash())
}
func (c *model) Charges(act action.Action) int {
	if act == action.ActionSkill && (c.special() || c.mayToggle()) {
		return 1
	}
	return c.Character.Charges(act)
}
func (c *model) Cooldown(act action.Action) int {
	if act == action.ActionSkill && c.mayToggle() {
		return max(0, c.nextToggle-c.Core.F)
	}
	if act == action.ActionSkill && c.special() {
		return max(c.next-c.Core.F, 0)
	}
	return c.Character.Cooldown(act)
}
func (c *model) ActionReady(act action.Action, p map[string]int) (bool, action.Failure) {
	if act == action.ActionSkill && c.LabSkillToggle(p) {
		if c.Core.F < c.nextToggle {
			return false, action.SkillCD
		}
		return true, action.NoFailure
	}
	if act == action.ActionSkill && c.special() {
		if c.Core.F < c.next {
			return false, action.SkillCD
		}
		return true, action.NoFailure
	}
	return c.Character.ActionReady(act, p)
}
func (c *model) Skill(p map[string]int) (action.Info, error) {
	switch c.id {
	case "vesna":
		return c.vesnaSkill(), nil
	case "valeriy":
		c.Rush(p, c.SkillDistance(p, "rush_cm", 0, 1000), 0, 18, .4)
		c.artillerySkill()
		return motion(action.SkillState, 43), nil
	case "mitya":
		return c.detectorSkill(p), nil
	}
	if c.special() {
		c.stage++
		c.next = c.Core.F + 60
		c.slash(p["points"])
		return motion(action.SkillState, 45), nil
	}
	c.stage = 0
	c.next = c.Core.F + 60
	c.enterStrategy()
	c.SetCD(action.ActionSkill, int(60*c.value(1, 19)))
	return motion(action.SkillState, 43), nil
}

func (c *model) Burst(p map[string]int) (action.Info, error) {
	q := func(i int) float64 { return c.value(2, i) }
	cd := 3
	switch c.id {
	case "lohen":
		c.verdict(p["points"])
	case "vesna":
		c.vesnaBurst()
	case "mitya":
		cd = 4
		c.detectorBurst()
	case "valeriy":
		cd = 4
		c.artilleryBurst(p["shells"])
	}
	c.ConsumeEnergy(5)
	c.SetCD(action.ActionBurst, int(60*q(cd)))
	return motion(action.BurstState, 85), nil
}
