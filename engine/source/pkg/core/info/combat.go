package info

import (
	"github.com/genshinsim/gcsim/pkg/core/attacks"
	"github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

// ContactReport exists only for attacks which request settlement details.
// Capturing these values at the original calculation avoids a second ICD,
// damage or reaction evaluation in graph callbacks.
type ContactReport struct {
	Applied, Reacted, HasHP bool
	HPDelta, Absorbed       float64
}

// A contact is opened after collision and before enemy-specific processing.
// The returned continuation runs immediately after submission, before the next
// enemy. A separate AttackCB receives dealt damage at the end of the frame.
type ContactHook func(Target, *AttackEvent) func()

// IncomingHit is local to a single player hit. Change is an additive
// fraction of damage, applied together with DamageTaken before shields.
// Pre-scaled loss, shield-only contacts and HP costs have no such preview.
type IncomingHit struct {
	Change float64
}

// HostileElement belongs to one successful enemy contact. Keep the source
// off outgoing reaction events and report the affected party slot separately.
type HostileElement struct {
	Units       float64 `json:"units,omitempty"`
	Cooldown    int     `json:"cooldown,omitempty"`
	Prior       string  `json:"prior,omitempty"`
	Before      float64 `json:"before,omitempty"`
	After       float64 `json:"after,omitempty"`
	Applied     float64 `json:"applied,omitempty"`
	Name        string  `json:"name,omitempty"`
	Amplify     float64 `json:"amplify,omitempty"`
	Frozen      int     `json:"frozen,omitempty"`
	Extra       float64 `json:"extra,omitempty"`
	ExtraLost   float64 `json:"extraLost,omitempty"`
	ExtraShield float64 `json:"extraShield,omitempty"`
}

// HostileReceipt is shared by the pre-contact attacker and the copy delivered
// to the player. Nested effects have their own receipt and cannot change it.
type HostileReceipt struct {
	DebtBefore, DebtAfter, DebtMultiplier float64
	Actor                                 int
	Reactive                              bool
	Element                               *HostileElement
	// Contact was already tested against the hollow centre by the source.
	// Pass the same radius to the recorded volume.
	InnerRadius            float64
	Amount, Absorbed, Lost float64
}

type AttackEvent struct {
	Normal *NormalAttempt `json:"-"` // original ordinary attack, independent of the damage tag
	// A barrier may display damage and trigger on-damage effects while
	// intercepting the entire hit. Never add it to effective HP damage.
	BarrierDamage                  float64               `json:"-"`
	Hostile                        *HostileReceipt       `json:"-"`
	Lab                            *LabDecision          `json:"-"`
	ElementRule                    *rules.ElementContact `json:"-"`
	ModLaunch                      rules.Launch          `json:"-"`
	ModPayload                     float64               `json:"-"` // Numeric data captured by the launching graph.
	ModAttack, ModContact, ModCast int                   `json:"-"`
	Contact                        ContactHook           `json:"-"`
	Report                         *ContactReport        `json:"-"`
	Order                          []Target              `json:"-"`
	Rule                           *rules.Record         `json:"-"`
	Info                           AttackInfo
	Pattern                        AttackPattern
	// Timing        AttackTiming
	Snapshot     Snapshot
	SourceFrame  int            // source frame
	ContactFrame int            `json:"-"` // frame the copied target received this attack, before the deferred damage event
	Callbacks    []AttackCBFunc `json:"-"`
	Reacted      bool           // true if a reaction already took place - for purpose of attach/refill
}

type AttackCB struct {
	Target      Target
	AttackEvent *AttackEvent
	Damage      float64
	IsCrit      bool
}

type AttackCBFunc func(AttackCB)

type AttackInfo struct {
	FinalPulse       bool      `json:"-"` // Natural last emission of a sustained action, never an early cancel.
	ActorIndex       int       // character this attack belongs to
	FromEnemy        bool      // DamageSrc is the attacking enemy, not a reaction origin.
	DamageSrc        TargetKey // source of this attack; should be a unique key identifying the target
	Abil             string    // name of ability triggering the damage
	AttackTag        attacks.AttackTag
	AdditionalTags   []attacks.AttackTag
	PlungeImpact     bool    // explicit landing when the damage category differs from the motion
	PoiseDMG         float64 // incoming poise damage to player or frozen gauge consumption on enemies
	ICDTag           attacks.ICDTag
	ICDGroup         attacks.ICDGroup
	Element          attributes.Element // element of ability
	Durability       Durability         // durability of aura, 0 if nothing applied
	GadgetGauge      Durability         // optional swirl gauge on infused gadgets, independent of enemy gauge
	NoImpulse        bool
	HitWeakPoint     bool
	Arkhe            Arkhe
	BaseDmgBonus     float64
	Elevation        float64
	Mult             float64 // ability multiplier. could set to 0 from initial Mona dmg
	StrikeType       attacks.StrikeType
	UseDef           bool    // we use this instead of flatdmg to make sure stat snapshotting works properly
	UseHP            bool    // we use this instead of flatdmg to make sure stat snapshotting works properly
	UseEM            bool    // we use this instead of flatdmg to differentiate between EM MVs and flat damage on direct lunar reactions
	FlatDmg          float64 // flat dmg;
	IgnoreDefPercent float64 // by default this value is 0; if = 1 then the attack will ignore defense; raiden c2 should be set to 0.6 (i.e. ignore 60%)
	IgnoreInfusion   bool
	// amp info
	Amped   bool         // new flag used by new reaction system
	AmpMult float64      // amplier
	AmpType ReactionType // melt or vape i guess
	// catalyze info
	Catalyzed     bool
	CatalyzedType ReactionType
	// special flag for sim generated attack
	SourceIsSim bool
	DoNotLog    bool
	// hitlag stuff
	HitlagHaltFrames     float64 // this is the number of frames to pause by
	HitlagFactor         float64 // this is factor to slow clock by
	CanBeDefenseHalted   bool    // for whacking ruin gaurds
	IsDeployable         bool    // if this is true, then hitlag does not affect owner
	HitlagOnHeadshotOnly bool    // if this is true, will only apply if HitWeakpoint is also true
}

// IsPlungeImpact excludes airborne collisions. Ordinary plunges use the
// original gauge convention. Alternate stances mark the landing explicitly.
func (a AttackInfo) IsPlungeImpact() bool {
	return a.PlungeImpact || a.AttackTag == attacks.AttackTagPlunge && a.Durability > 0
}

type Snapshot struct {
	Stats   attributes.Stats // total character stats including from artifact, bonuses, etc...
	CharLvl int

	SourceFrame int   // frame snapshot was generated at
	Logs        []any // logs for the snapshot
}

type Target interface {
	Key() TargetKey        // unique key for the target
	SetKey(k TargetKey)    // update key
	Type() TargettableType // type of target
	Shape() Shape          // info.Shape of target
	Pos() Point            // center of target
	SetPos(p Point)        // move target
	IsAlive() bool
	SetTag(key string, val int)
	GetTag(key string) int
	RemoveTag(key string)
	HandleAttack(*AttackEvent) float64
	AttackWillLand(a AttackPattern) (bool, string) // hurtbox collides with AttackPattern
	IsWithinArea(a AttackPattern) bool             // center is in AttackPattern
	Tick()                                         // called every tick
	Kill()
	// for collision check
	CollidableWith(TargettableType) bool
	CollidedWith(t Target)
	WillCollide(Shape) bool
	// direction related
	Direction() Point                  // returns viewing direction as a info.Point
	SetDirection(trg Point)            // calculates viewing direction relative to default direction (0, 1)
	SetDirectionToClosestEnemy()       // looks for closest enemy
	CalcTempDirection(trg Point) Point // used for stuff like Bow CA
}

type TargetWithAura interface {
	Target
	AuraContains(e ...attributes.Element) bool
}

type AttackPattern struct {
	ViewFrames  int `json:"-"`
	TargetLimit int `json:",omitempty"`
	Shape       Shape
	// Only skills explicitly anchored on the player at impact refresh
	// their shape. A queued projectile retains the original area.
	AtImpact    func(Target) AttackPattern `json:"-"`
	SkipTargets [TargettableTypeCount]bool
	IgnoredKeys []TargetKey
	// Optional immutable selection captured at launch. A nil map means native
	// collision only; an empty map is a deliberate miss. Never reuse a key
	// for a replacement that was not a member of the selected set.
	Selected      map[TargetKey]Target `json:"-"`
	SelectionOnly bool
}
