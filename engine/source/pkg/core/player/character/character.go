package character

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/task"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/modifier"
)

type Character interface {
	HP

	Init() error // init function built into every char to setup any variables etc.

	Attack(p map[string]int) (action.Info, error)
	Aimed(p map[string]int) (action.Info, error)
	ChargeAttack(p map[string]int) (action.Info, error)
	HighPlungeAttack(p map[string]int) (action.Info, error)
	LowPlungeAttack(p map[string]int) (action.Info, error)
	Skill(p map[string]int) (action.Info, error)
	Burst(p map[string]int) (action.Info, error)
	Dash(p map[string]int) (action.Info, error)
	Walk(p map[string]int) (action.Info, error)
	Jump(p map[string]int) (action.Info, error)

	ActionStam(a action.Action, p map[string]int) float64

	ActionReady(a action.Action, p map[string]int) (bool, action.Failure)
	NextQueueItemIsValid(targetChar keys.Char, a action.Action, p map[string]int) error
	SetCD(a action.Action, dur int)
	Cooldown(a action.Action) int
	ResetActionCooldown(a action.Action)
	ReduceActionCooldown(a action.Action, v int)
	Charges(a action.Action) int

	Snapshot(a *info.AttackInfo) info.Snapshot

	AddEnergy(src string, amt float64)

	ApplyHitlag(factor, dur float64)
	AnimationStartDelay(info.AnimationDelayKey) int

	Condition([]string) (any, error)

	ResetNormalCounter()
	NextNormalCounter() int
}

type StaminaProvider interface {
	ActionStamina(a action.Action, p map[string]int) action.StaminaSpec
}

// Base contains basic information for a character
type Base interface {
	Data() *model.AvatarData
}

// HP contains info and helper for dealing with character hp
type HP interface {
	CurrentHPRatio() float64
	CurrentHP() float64
	CurrentHPDebt() float64
	CurrentHPDebtRatio() float64

	SetHPByAmount(float64)
	SetHPByRatio(float64)
	ModifyHPByAmount(float64)
	ModifyHPByRatio(float64)

	ModifyHPDebtByAmount(float64)
	ModifyHPDebtByRatio(float64)

	Heal(*info.HealInfo) (float64, float64) // return actual hp healed and amount of hp debt cleared
	Drain(*info.DrainInfo) float64

	ReceiveHeal(*info.HealInfo, float64) float64
}

// NightsoulPool is the same resource used by the character template,
// ability graphs, equipped effects and the frame observer.
type NightsoulPool interface {
	Points() float64
	Limit() float64
	SetLimit(float64)
	HasBlessing() bool
	EnterBlessing(float64)
	ExitBlessing()
	GeneratePoints(float64)
	ConsumePoints(float64)
	ClearPoints()
}

// EffectKey is used only for predicates such as "wielded by the Traveler".
// Registration, skill factories and party lookup always use Base.Key.
func (c *CharWrapper) EffectKey() keys.Char {
	if c.EffectIdentity != keys.NoChar {
		return c.EffectIdentity
	}
	return c.Base.Key
}

func (c *CharWrapper) IsTraveler() bool {
	switch c.EffectKey() {
	case keys.AetherAnemo, keys.AetherGeo, keys.AetherElectro, keys.AetherDendro, keys.AetherHydro, keys.AetherPyro, keys.AetherCryo,
		keys.LumineAnemo, keys.LumineGeo, keys.LumineElectro, keys.LumineDendro, keys.LumineHydro, keys.LuminePyro, keys.LumineCryo:
		return true
	}
	return false
}

// PoiseClass overrides the weapon default for melee catalysts and custom actors.
type PoiseClass string

const (
	PoiseByWeapon PoiseClass = ""
	PoiseMelee    PoiseClass = "melee"
	PoiseRanged   PoiseClass = "ranged"
)

type CharWrapper struct {
	PoiseClass     PoiseClass
	EffectIdentity keys.Char
	NightsoulPool  NightsoulPool
	HookScope      string
	WaiveBurstCost bool // only while starting an admitted sponsored burst
	index          int
	f              *int // current frame
	debug          bool // debug mode?
	Character
	events *event.Handler
	log    glog.Logger
	tasks  task.Tasker

	teamTalents     [3]int
	personalTalents [3]int
	actionLocks     map[action.Action][]actionLock

	// base characteristics
	Base      info.CharacterBase
	Weapon    info.WeaponProfile
	Talents   info.TalentProfile
	CharZone  info.ZoneType
	CharBody  info.BodyType
	NormalCon int
	SkillCon  int
	BurstCon  int
	HasArkhe  bool
	IsHexerei bool
	// Blueprint-authored memberships are local to this character and simulation.
	BlueprintTraits map[string]bool
	Moonsign        int

	Equip struct {
		Weapon info.Weapon
		Sets   map[keys.Set]info.Set
	}

	// current status
	ParticleDelay int // character custom particle delay
	Energy        float64
	EnergyMax     float64
	// needed so that start hp is not influenced by hp mods added during team initialization
	StartHP      int
	StartHPRatio int

	// Only populated in interactive samples. LabOrigin follows a queued strike.
	LabNormals *NormalHistory
	LabOrigin  *info.NormalAttempt

	// normal attack counter
	NormalHitNum      int // how many hits in a normal combo
	NormalCounter     int
	stamRecoveryHolds map[string]struct{}

	// tags
	Tags      map[string]int
	BaseStats [attributes.EndStatType]float64

	// mods
	mods      []modifier.Mod
	labClaims map[string]LabStatusClaim

	// dash cd: keeps track of remaining cd frames for off-field chars
	RemainingDashCD int
	DashLockout     bool

	// hitlag stuff
	tickFrame    int // frame for which TimePassed has already advanced
	TimePassed   int // how many frames have passed since start of sim
	frozenFrames int // how many frames are we still frozen for
	queue        *task.Handler
}

func New(
	p info.CharacterProfile,
	f *int, // current frame
	debug bool, // are we running in debug mode
	log glog.Logger, // logging, can be nil
	events *event.Handler, // event emitter
	tasker task.Tasker,
) (*CharWrapper, error) {
	c := &CharWrapper{
		Base:          p.Base,
		Weapon:        p.Weapon,
		Talents:       p.Talents,
		ParticleDelay: 100, // default particle delay
		log:           log,
		events:        events,
		tasks:         tasker,
		Tags:          make(map[string]int),
		mods:          make([]modifier.Mod, 0, 20),
		f:             f,
		debug:         debug,
	}
	c.queue = task.New(c.f)
	if q, ok := tasker.(*task.Handler); ok && q != nil {
		c.queue.TraceTask = q.TraceTask
	}
	s := (*[attributes.EndStatType]float64)(p.Stats)
	c.BaseStats = *s
	c.Equip.Sets = make(map[keys.Set]info.Set)

	// set to -1 by default and let each char specify normal/skill/burst cons
	c.NormalCon = -1
	c.SkillCon = -1
	c.BurstCon = -1

	// check talents
	if c.Talents.Attack < 1 || c.Talents.Attack > 10 {
		return nil, fmt.Errorf("invalid talent lvl: attack - %v", c.Talents.Attack)
	}
	if c.Talents.Skill < 1 || c.Talents.Skill > 10 {
		return nil, fmt.Errorf("invalid talent lvl: skill - %v", c.Talents.Skill)
	}
	if c.Talents.Burst < 1 || c.Talents.Burst > 10 {
		return nil, fmt.Errorf("invalid talent lvl: burst - %v", c.Talents.Burst)
	}

	return c, nil
}

func (c *CharWrapper) SetIndex(index int) {
	c.index = index
}

func (c *CharWrapper) Index() int {
	return c.index
}

func (c *CharWrapper) SetWeapon(w info.Weapon) {
	c.Equip.Weapon = w
}

func (c *CharWrapper) SetArtifactSet(key keys.Set, set info.Set) {
	c.Equip.Sets[key] = set
}

func (c *CharWrapper) Tag(key string) int {
	return c.Tags[key]
}

func (c *CharWrapper) SetTag(key string, val int) {
	c.Tags[key] = val
}

func (c *CharWrapper) RemoveTag(key string) {
	delete(c.Tags, key)
}

func (c *CharWrapper) consCheck() {
	consUnset := 0
	if c.NormalCon < 0 {
		consUnset++
	}
	if c.SkillCon < 0 {
		consUnset++
	}
	if c.BurstCon < 0 {
		consUnset++
	}
	if consUnset != 1 {
		panic(fmt.Sprintf("cons not set properly for %v, please set two out of three values:\nNormalCon: %v\nSkillCon: %v\nBurstCon: %v", c.Base.Key.String(), c.NormalCon, c.SkillCon, c.BurstCon))
	}
}

// SetPersonalTalent records a non-stacking adjustment to a single talent.
// Object queries and other characters must see the same rank as its owner.
func (c *CharWrapper) SetPersonalTalent(slot string, amount int) {
	value := max(0, min(14, amount))
	switch slot {
	case "attack":
		c.personalTalents[0] = value
	case "skill":
		c.personalTalents[1] = value
	case "burst":
		c.personalTalents[2] = value
	}
}

// GrantTeamTalent applies a permanent party-wide rank bonus. Repeated
// grants of the same kind use the largest value, including native grants.
// Personal constellation ranks are added separately.
func (c *CharWrapper) GrantTeamTalent(slot string, amount int) {
	var i int
	switch slot {
	case "attack":
		i = 0
	case "skill":
		i = 1
	case "burst":
		i = 2
	default:
		return
	}
	c.teamTalents[i] = max(c.teamTalents[i], min(4, amount))
}

// Combat talent tables are indexed from zero. Native team bonuses (such
// as Master of Weaponry) share the same non-stacking slot as graph grants.
func (c *CharWrapper) talentIndex(rank, constellation, team int, native bool) int {
	c.consCheck()
	bonus := c.teamTalents[team]
	if native {
		bonus = max(1, bonus)
	}
	if constellation > 0 && c.Base.Cons >= constellation {
		bonus += 3
	}
	return min(14, rank-1+bonus+c.personalTalents[team])
}

func (c *CharWrapper) TalentLvlAttack() int {
	return c.talentIndex(c.Talents.Attack, c.NormalCon, 0, c.Tags[keys.ChildePassive] > 0)
}

func (c *CharWrapper) TalentLvlSkill() int {
	return c.talentIndex(c.Talents.Skill, c.SkillCon, 1, c.Tags[keys.SkirkPassive] > 0)
}

func (c *CharWrapper) TalentLvlBurst() int {
	return c.talentIndex(c.Talents.Burst, c.BurstCon, 2, false)
}

type Particle struct {
	Source string
	Num    float64
	Ele    attributes.Element
}
