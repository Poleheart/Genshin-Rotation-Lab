// RotationLab extension. AGPL-3.0-or-later.
package labtrace

// EnemyDecision is a snapshot at the first frame of an unchanged choice.
// It is intentionally separate from combat events: a diagnostic must not
// renumber hits, advance "next event", or break references into the log.
type EnemyDecision struct {
	Poise        *EnemyPoise      `json:"poise,omitempty"`
	Selection    *EnemySelection  `json:"selection,omitempty"`
	Targeting    *EnemyTargeting  `json:"targeting,omitempty"`
	Frame        int              `json:"frame"`
	Slot         int              `json:"slot"`
	Target       int              `json:"target"`
	Born         int              `json:"born"`
	Actor        int              `json:"actor"`
	Enemy        string           `json:"enemy"`
	State        string           `json:"state"`
	Why          string           `json:"why"`
	Focus        string           `json:"focus,omitempty"`
	FocusKey     int              `json:"focusKey,omitempty"`
	Distance     float64          `json:"distance"`
	HomeDistance float64          `json:"homeDistance"`
	HomeOffset   float64          `json:"homeOffset"`
	Sight        float64          `json:"sight"`
	Leash        float64          `json:"leash,omitempty"`
	Ready        int              `json:"ready,omitempty"`
	Node         string           `json:"node,omitempty"`
	Name         string           `json:"name,omitempty"`
	Previous     string           `json:"previous,omitempty"`
	Result       string           `json:"result,omitempty"`
	Ended        int              `json:"ended,omitempty"`
	Moves        []EnemyCandidate `json:"moves,omitempty"`
}

// A change to enemy poise is a decision diagnostic, not a second contact.
// Source is the attacking player slot (1..4), while Actor remains the active
// character. Full recovery events have no source.
type EnemyPoise struct {
	Source      int     `json:"source,omitempty"`
	Input       float64 `json:"input,omitempty"`
	Before      float64 `json:"before"`
	After       float64 `json:"after"`
	Limit       float64 `json:"limit"`
	Regen       float64 `json:"regen,omitempty"`
	RegenAt     int     `json:"regenAt,omitempty"`
	ArmorEnd    int     `json:"armorEnd,omitempty"`
	BrokenUntil int     `json:"brokenUntil,omitempty"`
	CooldownEnd int     `json:"cooldownEnd,omitempty"`
}

// Ordinal counts actual starts on this incarnation. A turn toward an
// otherwise ready move previews the same draw without reserving a cast.
type EnemySelection struct {
	Ordinal  int  `json:"ordinal"`
	Total    int  `json:"total"`
	Draw     int  `json:"draw"` // 1..total; zero if no tie needed a draw
	Fallback bool `json:"fallback,omitempty"`
}

type EnemyPolicy struct {
	Weight      int          `json:"weight"`
	Fallback    bool         `json:"fallback,omitempty"`
	AvoidRepeat bool         `json:"avoidRepeat,omitempty"`
	Filtered    bool         `json:"filtered,omitempty"`
	InPool      bool         `json:"inPool,omitempty"`
	History     EnemyHistory `json:"history"`
}

type EnemyHistory struct {
	Held        int    `json:"held"`
	LastAge     int    `json:"lastAge"` // -1 when no previous cast in this stage
	Age         int    `json:"age"`     // -1 when this move hasn't finished yet
	Consecutive int    `json:"consecutive"`
	Result      string `json:"result,omitempty"`
}

// The tracked subject can differ from the aim of a committed cast. Slots
// here are 1-based. An absent aimSlot in a cast denotes a lure, never a
// redirect of damage away from the real active player.
type EnemyTargeting struct {
	Status      string    `json:"status"`
	Reason      string    `json:"reason"`
	Since       int       `json:"since"`
	Ready       int       `json:"ready"`
	Leader      int       `json:"leader,omitempty"`
	Near        float64   `json:"near"`
	Far         float64   `json:"far"`
	MoveMargin  float64   `json:"moveMargin"`
	SightMargin float64   `json:"sightMargin"`
	Cast        *EnemyAim `json:"cast,omitempty"`
}

type EnemyAim struct {
	AimSlot  int  `json:"aimSlot,omitempty"`
	LockAt   int  `json:"lockAt"`
	StrikeAt int  `json:"strikeAt"`
	Locked   bool `json:"locked"`
}

// Sent is the leader's committed cast frame, or -1 if no signal is visible.
type EnemyCommand struct {
	Leader int    `json:"leader"`
	Name   string `json:"name"`
	Delay  int    `json:"delay"`
	Window int    `json:"window"`
	Sent   int    `json:"sent"`
	State  string `json:"state"`
}

type EnemyCandidate struct {
	Command      *EnemyCommand `json:"command,omitempty"`
	Strategy     *EnemyPolicy  `json:"strategy,omitempty"`
	FocusFrames  int           `json:"focusFrames,omitempty"`
	Held         int           `json:"held,omitempty"`
	RestFrames   int           `json:"restFrames,omitempty"`
	StreakLimit  int           `json:"streakLimit,omitempty"`
	StreakFrames int           `json:"streakFrames,omitempty"`
	Streak       int           `json:"streak,omitempty"`
	Used         bool          `json:"used,omitempty"`
	LastStart    int           `json:"lastStart,omitempty"`
	LastEnd      int           `json:"lastEnd,omitempty"`
	Skipped      bool          `json:"skipped,omitempty"`
	Node         string        `json:"node"`
	Name         string        `json:"name"`
	Why          string        `json:"why"`
	Priority     int           `json:"priority"`
	Min          float64       `json:"min"`
	Max          float64       `json:"max"`
	Home         bool          `json:"home,omitempty"`
	Ready        int           `json:"ready,omitempty"`
	After        string        `json:"after,omitempty"`
	Outcome      string        `json:"outcome,omitempty"`
	Window       int           `json:"window,omitempty"`
	Stage        int           `json:"stage,omitempty"`
	Gate         string        `json:"gate,omitempty"`
	HPBelow      float64       `json:"hpBelow,omitempty"`
}

// The budget is shared across all slots, including revived or replaced bodies.
// Draining a live reply releases its memory but does not renew the budget.
type EnemyLog struct {
	rows              []EnemyDecision
	count, candidates int
	cut               bool
}

const (
	MaxChoices    = 2048
	MaxCandidates = 8192
)

func (l *EnemyLog) Recording() bool { return l != nil && !l.cut }

func (l *EnemyLog) Append(row EnemyDecision) {
	if !l.Recording() {
		return
	}
	if l.count >= MaxChoices || l.candidates+len(row.Moves) > MaxCandidates {
		l.cut = true
		l.rows = append(l.rows, EnemyDecision{Frame: row.Frame, State: "记录上限", Why: "后续选招明细已省略，战斗继续结算"})
		return
	}
	l.count++
	l.candidates += len(row.Moves)
	l.rows = append(l.rows, row)
}

func (l *EnemyLog) Drain() []EnemyDecision {
	if l == nil {
		return nil
	}
	v := l.rows
	l.rows = nil
	return v
}
