package event

type Event int

const (
	OnEnemyHit     Event = iota // target, AttackEvent
	OnPlayerHit                 // char, AttackEvent, optional *IncomingHit before damage and shields
	OnGadgetHit                 // target, AttackEvent
	OnEnemyDamage               // target, AttackEvent, amount, crit
	OnGadgetDamage              // target, AttackEvent
	OnApplyAttack               // AttackEvent
	// reaction related
	// OnReactionOccured // target, AttackEvent
	// OnTransReaction   // target, AttackEvent
	// OnAmpReaction     // target, AttackEvent
	OnElementApplied         // target, AttackEvent
	OnAuraDurabilityAdded    // target, ele, durability
	OnAuraDurabilityDepleted // target, ele
	// OnReaction               // target, AttackEvent, ReactionType
	ReactionEventStartDelim
	OnOverload           // target, AttackEvent
	OnSuperconduct       // target, AttackEvent
	OnMelt               // target, AttackEvent
	OnVaporize           // target, AttackEvent
	OnFrozen             // target, AttackEvent
	OnElectroCharged     // target, AttackEvent
	OnSwirlHydro         // target, AttackEvent
	OnSwirlCryo          // target, AttackEvent
	OnSwirlElectro       // target, AttackEvent
	OnSwirlPyro          // target, AttackEvent
	OnCrystallizeHydro   // target, AttackEvent
	OnCrystallizeCryo    // target, AttackEvent
	OnCrystallizeElectro // target, AttackEvent
	OnCrystallizePyro    // target, AttackEvent
	OnAggravate          // target, AttackEvent
	OnSpread             // target, AttackEvent
	OnQuicken            // target, AttackEvent
	OnBloom              // target, AttackEvent
	OnHyperbloom         // target, AttackEvent
	OnBurgeon            // target, AttackEvent
	OnBurning            // target, AttackEvent
	OnLunarCharged       // target, AttackEvent
	OnLunarBloom         // target, AttackEvent
	OnLunarCrystallize   // target, AttackEvent
	OnStellarConduct     // target, AttackEvent
	OnStellarSwirl       // target, AttackEvent
	OnShatter            // target, AttackEvent; at the end to simplify all reaction event subs since it's normally not considered as an elemental reaction
	ReactionEventEndDelim
	OnDendroCore    // Gadget
	OnStellarVortex // embedded gadget, source character, live vortex
	// other stuff
	OnStamUse           // abil
	OnShielded          // shield, whether a shield of the same type and target was replaced
	OnShieldBreak       // shield break
	OnConstructSpawned  // construct.Construct
	OnCharacterSwap     // prev, next
	OnParticleReceived  // particle
	OnEnergyChange      // character_received, pre_energy, energy_change, src (post-energy available in character_received), is_particle (boolean)
	OnEnergyBurst       // character_drained, pre_energy, burst_cost
	OnTargetDied        // target, AttackEvent
	OnTargetMoved       // target
	OnCharacterHurt     // amount
	OnHPDebt            // target character, amount
	OnHeal              // src char, target character, amount, overheal, amount_before_debt
	OnPlayerPreHPDrain  // Draininfo to modify
	OnPlayerHPDrain     // DrainInfo
	OnNightsoulBurst    // target, AttackEvent
	OnNightsoulGenerate // char, amount
	OnNightsoulConsume  // char, amount
	OnMovement          // float64; distance moved
	// ability use
	OnActionFailed // ActiveCharIndex, action.Action, param, action.ActionFailure
	OnActionExec   // ActiveCharIndex, action.Action, param
	OnSkill        // nil
	OnBurst        // nil
	OnAttack       // nil
	OnChargeAttack // nil
	OnPlunge       // nil
	OnAimShoot     // nil
	OnDash
	OnSpecialReactionAttack // target, AttackEvent; event so predamagemods can be applied to the individual lunar/stellar contributions. Emitted once per contributor
	OnMoondriftHarmony      // target, AttackEvent;
	OnStellarVortexDetonate // src char, contribMap, AttackPattern, embedded gadget, vortex
	// sim stuff
	OnInitialize  // nil
	OnStateChange // prev, next, segmented
	OnEnemyAdded  // t
	OnTick
	OnSimEndedSuccessfully    // nil
	OnSwapDecision            // player.SwapNotice (admission and final result)
	OnCastOrigin              // actor, action before execution
	OnLossCheck               // *player.Loss, after shield and pre-drain effects
	OnLossSettled             // *player.Loss, committed
	OnSummonBorn              // owner index, slot, generation, eligible for memory counters
	OnSummonEnded             // owner index, slot, generation, memory, reason
	OnActorFallen             // actor index, once per defeat
	OnPhaseRetired            // old finite target, stable stats slot
	OnCharacterAura           // party index, element, applied durability
	OnActorRevived            // provider, recipient, actual HP restored outside the healing pipeline
	OnShardPickup             // actor who picked up the shard, resulting crystallize shield
	OnPlayerStruck            // active index, attack, damage before shields, absorbed damage, actual HP lost
	OnShieldHit               // shield.DamageReport, after mitigation by one shield, before HP drain
	OnStellarVortexDetonating // embedded gadget, source character, vortex before contributor sampling
	OnAbilityTargetAdded      // new targetable gadget, after registration and key assignment
	OnVerdantDew              // ordinary Verdant Dew gained, new team count
	OnRuleReaction            // target, attack, experimental aura ID
	OnShieldAdjusted          // existing shield duration or HP edited in place
	// Same arguments as OnEnemyDamage. Statistics receive only effective
	// loss here, including separate encounter feedback.
	OnDamageRecorded
	EndEventTypes             // elim
)

type Handler struct {
	scope  string
	events [][]ehook
	// argBufs[d] holds the args handed to hooks by an Emit nested d deep. Reusing them
	// means Emit doesn't let args escape, so callers keep the variadic slice on the stack
	// instead of allocating one per emit. Hooks must not keep args after returning.
	argBufs [][]any
	depth   int
}

// Hook handles an emitted event. args is a buffer Emit reuses for the next event, so a hook must
// not keep args, or a pointer into it, after returning: copy out the elements it needs instead.
// Assigning to an element doesn't reach the emitter, so hooks don't; modifying what an element
// points to is fine. TestHookArgs enforces this.
type Hook func(args ...any)

type Eventter interface {
	Subscribe(e Event, f Hook, key string)
	Unsubscribe(e Event, key string)
	Emit(e Event, args ...any)
}

// Scoped only wraps initialization and dispatch for native copies. Hook
// identities on the original actor and other copies remain independent.
func (h *Handler) Scoped(id string, fn func() error) error {
	old := h.scope
	h.scope = id
	defer func() { h.scope = old }()
	return fn()
}

type ehook struct {
	scope string
	f     Hook
	key   string
}

func New() *Handler {
	h := &Handler{
		events: make([][]ehook, EndEventTypes),
	}

	for i := range h.events {
		h.events[i] = make([]ehook, 0, 10)
	}

	return h
}

// Subscribe to an event
//
//	core.Events.Subscribe(event.OnEnemyDamage, func(args ...any) {
//		e, ok := args[0].(*enemy.Enemy);
//		if !ok {
//			return
//		}
//		atk, ok := args[1].(*info.AttackEvent)
//		if !ok {
//			return
//		}
//		if atk.Info.ActorIndex != char.Index() {
//			return
//		}
//		doSomething(e)
//	}, "subscription")
func (h *Handler) Subscribe(e Event, f Hook, key string) {
	a := h.events[e]
	key = h.scope + key
	evt := ehook{
		scope: h.scope,
		f:     f,
		key:   key,
	}

	// check if override first
	ind := -1
	for i, v := range a {
		if v.key == key {
			ind = i
		}
	}
	if ind > -1 {
		a[ind] = evt
	} else {
		a = append(a, evt)
	}
	h.events[e] = a
}

func (h *Handler) Unsubscribe(e Event, key string) {
	key = h.scope + key
	for i, v := range h.events[e] {
		if v.key == key {
			h.events[e][i].f = nil
		}
	}
}

// Unsubscribe leaves slots in place so dispatch keeps its ordering. A
// discarded subscription must not keep opt-in transaction handling active.
func (h *Handler) Observed(e Event) bool {
	for _, listener := range h.events[e] {
		if listener.f != nil {
			return true
		}
	}
	return false
}

func (h *Handler) Emit(e Event, args ...any) {
	hooks := h.events[e]
	if len(hooks) == 0 {
		return
	}
	// a hook may emit again, so each nesting depth gets its own buffer
	if h.depth == len(h.argBufs) {
		h.argBufs = append(h.argBufs, make([]any, 7))
	}
	buf := h.argBufs[h.depth]
	if len(args) > len(buf) {
		buf = make([]any, len(args))
		h.argBufs[h.depth] = buf
	}
	// cap == len so a hook's append(args, x) copies instead of writing into the spare capacity
	buf = buf[:len(args):len(args)]
	// element-wise rather than copy/clear: those are runtime calls on wasm, and args is short
	for i, a := range args { //nolint:staticcheck // S1001: see above
		buf[i] = a
	}
	h.depth++
	oldScope := h.scope
	for _, v := range hooks {
		if v.f != nil {
			h.scope = v.scope
			v.f(buf...)
		}
	}
	h.scope = oldScope
	h.depth--
	for i := 0; i < len(buf); i++ { // not `range`, which compiles to a memclr call
		buf[i] = nil
	}
}
