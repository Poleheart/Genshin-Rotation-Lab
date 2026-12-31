// Package core provides core functionality for a simulation:
//   - combat
//   - tasks
//   - event handling
//   - logging
//   - constructs (really should be just generic objects?)
//   - status
package core

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"math/rand"

	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/combat"
	"github.com/genshinsim/gcsim/pkg/core/construct"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"github.com/genshinsim/gcsim/pkg/core/status"
	"github.com/genshinsim/gcsim/pkg/core/task"
)

type Core struct {
	LabRecasts     []int
	LabCancelled   []int // sampled graph casts explicitly interrupted on this frame
	LabRequest     int   // executing input serial in a detailed sample, zero outside Exec
	Steering       *Steering
	views          *viewTape
	freeWindows    *Steering
	Sight          *rotation.Sight
	EncounterFrame func() // Timers and targeted interactions run before aiming or contact.
	Trace          *labtrace.Tape
	EnemyDecisions *labtrace.EnemyLog
	// Per simulation extension data. Never share mutable graph state between workers.
	Rules           *rules.Session
	Elements        *rules.ElementSession
	Blueprint       any
	teamSlots       map[string]teamField
	GraphErr        error
	F               int
	Flags           Flags
	radianceBonuses map[string]radianceGrant
	Seed            int64
	Rand            *rand.Rand
	// various functionalities of core
	Log        glog.Logger    // we use an interface here so that we can pass in a nil logger for all except 1 run
	Events     *event.Handler // track events: subscribe/unsubscribe/emit
	Status     *status.Handler
	Tasks      *task.Handler
	contacts   *task.Handler
	summons    *task.Handler
	Combat     *combat.Handler
	Constructs *construct.Handler
	Player     *player.Handler
}

// NotifyGrant publishes the activation time, without selecting recipients.
// Each receiver graph chooses its own set when granting a Buff.
func (c *Core) NotifyGrant(owner int, key string, limit, frames int, hold bool) {
	if receiver, ok := c.Blueprint.(interface {
		NativeGrant(int, string, int, int, bool)
	}); ok {
		receiver.NativeGrant(owner, key, limit, frames, hold)
	}
}

type Flags struct {
	ElectroResDelay      int  // Travel time for High Voltage particles, in frames (default instant).
	LogDebug             bool // Used to determine logging level
	DamageMode           bool // for hp mode
	DefHalt              bool // for hitlag
	EnableHitlag         bool // hitlag enabled
	IgnoreBurstEnergy    bool // for ignoring energy when using burst
	DisableSkillMovement bool
	Custom               map[string]float64
}

type Reactable interface {
	React(a *info.AttackEvent)
	AuraContains(e ...attributes.Element) bool
	Tick()
}

// type Enemy interface {
// 	AddResistMod(key string, dur int, ele attributes.Element, val float64)
// 	DeleteResistMod(key string)
// 	ResistModIsActive(key string) bool
// 	AddDefMod(key string, dur int, val float64)
// 	DeleteDefMod(key string)
// 	DefModIsActive(key string) bool
// }

type Opt struct {
	Seed                 int64
	Debug                bool
	EnableHitlag         bool
	DefHalt              bool
	DamageMode           bool
	IgnoreBurstEnergy    bool
	DisableSkillMovement bool
	Delays               info.Delays
}

func New(opt Opt) (*Core, error) {
	c := &Core{}
	c.Seed = opt.Seed
	c.Rand = rand.New(rand.NewSource(opt.Seed))
	c.Flags.Custom = make(map[string]float64)
	if opt.Debug {
		c.Log = glog.New(&c.F, 500)
		c.Flags.LogDebug = true
	} else {
		c.Log = &glog.NilLogger{}
	}

	c.Flags.DamageMode = opt.DamageMode
	c.Flags.DefHalt = opt.DefHalt
	c.Flags.EnableHitlag = opt.EnableHitlag
	c.Flags.IgnoreBurstEnergy = opt.IgnoreBurstEnergy
	c.Flags.DisableSkillMovement = opt.DisableSkillMovement
	c.Events = event.New()
	c.Status = status.New(&c.F, c.Log)
	c.Rules = rules.Open(c.Seed, c.Flags.LogDebug)
	c.Elements = rules.OpenElements(c.Flags.LogDebug)
	if s := c.Elements; s != nil {
		s.OnError = func(err error) {
			if c.GraphErr == nil {
				c.GraphErr = err
			}
		}
		if s.Debug {
			s.Log = func(row rules.ElementRecord) {
				c.Log.NewEvent("element rule", glog.LogElementEvent, row.Actor).Write("target", row.Target).Write("element_step", row)
			}
		}
	}
	c.Tasks = task.New(&c.F)
	c.Constructs = construct.New(&c.F, c.Log, c.Events)
	c.Player = player.New(
		player.Opt{
			F:            &c.F,
			Delays:       opt.Delays,
			Log:          c.Log,
			Events:       c.Events,
			Tasks:        c.Tasks,
			Debug:        opt.Debug,
			EnableHitlag: opt.EnableHitlag,
		},
	)
	if s := c.Elements; s.Original() != nil {
		c.Player.SetDewRule(s.Frames("dew", "window", 150), s.Frames("dew", "cost", 146))
	}
	c.Combat = combat.New(combat.Opt{
		Elements:     c.Elements,
		Events:       c.Events,
		Team:         c.Player,
		Rand:         c.Rand,
		Debug:        c.Flags.LogDebug,
		Log:          c.Log,
		DamageMode:   c.Flags.DamageMode,
		DefHalt:      c.Flags.DefHalt,
		EnableHitlag: c.Flags.EnableHitlag,
		Tasks:        c.Tasks,
	})

	return c, nil
}

func (c *Core) Init() error {
	var err error
	// setup list
	//	- resonance
	//	- on hit energy
	//	- base stats
	//	- char inits
	//	- init call backs
	c.SetupOnNormalHitEnergy()
	err = c.Player.InitializeTeam()
	if err != nil {
		return err
	}
	c.Events.Emit(event.OnInitialize)
	return c.GraphErr
}

// ContactTasks groups deferred collision and pickup checks at the beginning
// of the battle frame, before decay, player updates and ordinary timers.
func (c *Core) ContactTasks() *task.Handler {
	if c.contacts == nil {
		c.contacts = task.New(&c.F)
		c.contacts.TraceTask = c.Tasks.TraceTask
	}
	return c.contacts
}

// SummonTasks resolves world-clock summon pulses after target updates and
// before the player processes hitlag and action tasks. No queue for idle sims.
func (c *Core) SummonTasks() *task.Handler {
	if c.summons == nil {
		c.summons = task.New(&c.F)
		c.summons.TraceTask = c.Tasks.TraceTask
	}
	return c.summons
}

func (c *Core) Tick() error {
	// things to tick:
	//	- targets
	//	- constructs
	//	- player (stamina, swap, animation, etc...)
	//		- character
	//		- shields
	//		- animation
	//		- stamina
	//		- swap
	//	- tasks
	// TODO: check for errors here?
	if c.contacts != nil {
		c.contacts.Run()
		if c.GraphErr != nil {
			return c.GraphErr
		}
	}
	c.Combat.Tick()
	if c.summons != nil {
		c.summons.Run()
		if c.GraphErr != nil {
			return c.GraphErr
		}
	}
	c.Constructs.Tick()
	c.Player.Tick()
	if c.Trace != nil {
		c.Trace.Tick()
	}
	c.Tasks.Run()
	if c.Steering != nil {
		c.Steering.AdvanceWindows()
	}
	if c.freeWindows != nil {
		c.freeWindows.AdvanceWindows()
	}
	if c.GraphErr == nil {
		c.Player.FlushSwapRequests()
	}
	return c.GraphErr
}

func (c *Core) AddChar(p info.CharacterProfile) (int, error) {
	var err error

	// initialize character
	char, err := character.New(p, &c.F, c.Flags.LogDebug, c.Log, c.Events, c.Tasks)
	if err != nil {
		return -1, err
	}

	f, ok := NewCharFuncMap[p.Base.Key]
	if !ok {
		return -1, fmt.Errorf("invalid character: %v", p.Base.Key.String())
	}
	err = f(c, char, p)
	if err != nil {
		return -1, err
	}
	if CharacterOverrideFn != nil {
		if override := CharacterOverrideFn(c, char); override != nil {
			char.Character = override
		}
	}
	if delay, ok := p.Params["particle_delay"]; ok {
		if delay < 0 || delay > 600 {
			return -1, fmt.Errorf("particle_delay must be in [0,600]")
		}
		char.ParticleDelay = delay
	}
	index := c.Player.AddChar(char)

	// get starting hp
	char.StartHP = -1
	if hp, ok := p.Params["start_hp"]; ok {
		char.StartHP = hp
	}
	char.StartHPRatio = -1
	if hpRatio, ok := p.Params["start_hp%"]; ok {
		char.StartHPRatio = hpRatio
	}

	// set the energy
	char.Energy = char.EnergyMax
	if e, ok := p.Params["start_energy"]; ok {
		char.Energy = float64(e)
		// some sanity check in case user decide to set energy = 10000000
		if char.Energy > char.EnergyMax {
			char.Energy = char.EnergyMax
		}
	}

	// initialize weapon
	wf, ok := weaponMap[p.Weapon.Key]
	if !ok {
		return -1, fmt.Errorf("unrecognized weapon %v for character %v", p.Weapon.Key, p.Base.Key.String())
	}
	weap, err := wf(c, char, p.Weapon)
	if err != nil {
		return -1, err
	}
	char.SetWeapon(weap)

	// set bonus
	total := 0
	for key, count := range p.Sets {
		total += count
		af, ok := setMap[key]
		if ok {
			s, err := af(c, char, count, p.SetParams[key])
			if err != nil {
				return -1, err
			}
			char.SetArtifactSet(key, s)
		} else {
			return -1, fmt.Errorf("character %v has unrecognized artifact: %v", p.Base.Key.String(), key)
		}
	}
	// TODO: this should be handled by parser
	if total > 5 {
		return -1, fmt.Errorf("total set count cannot exceed 5, got %v", total)
	}

	if equipmentEffects != nil {
		equipmentEffects(c, char, p.Weapon)
	}
	return index, nil
}
