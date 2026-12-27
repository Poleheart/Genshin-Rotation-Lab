package construct

import (
	"slices"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
)

const destroyedMsg = "construct destroyed: "

type Handler struct {
	constructs  []Construct
	consNoLimit []Construct
	log         glog.Logger
	f           *int
	evt         *event.Handler
}

func New(f *int, log glog.Logger, evt *event.Handler) *Handler {
	return &Handler{
		constructs:  make([]Construct, 0, 3),
		consNoLimit: make([]Construct, 0, 3),
		f:           f,
		log:         log,
		evt:         evt,
	}
}

func (h *Handler) New(c Construct, refresh bool) {
	h.NewConstruct(c, refresh, &h.constructs, true)
}

func (h *Handler) NewNoLimitCons(c Construct, refresh bool) {
	h.NewConstruct(c, refresh, &h.consNoLimit, false)
}

func (h *Handler) NewConstruct(c Construct, refresh bool, constructs *[]Construct, hasLimit bool) {
	// Commit the new list before invoking destruction callbacks: an authored
	// exit may add, dismiss or query other constructs synchronously.
	var outgoing []Construct
	ind := -1
	if refresh {
		for i, v := range *constructs {
			if v.Type() == c.Type() {
				ind = i
			}
		}
	}
	if ind > -1 {
		h.log.NewEventBuildMsg(glog.LogConstructEvent, -1, "construct replaced - new: ", c.Type().String()).
			Write("key", (*constructs)[ind].Key()).
			Write("prev type", (*constructs)[ind].Type()).
			Write("next type", c.Type())
		outgoing = append(outgoing, (*constructs)[ind])
		*constructs = slices.Delete(*constructs, ind, ind+1)
		(*constructs) = append((*constructs), c)
	} else {
		// add this one to the end
		(*constructs) = append((*constructs), c)
		h.log.NewEventBuildMsg(glog.LogConstructEvent, -1, "construct created: ", c.Type().String()).
			Write("key", c.Key()).
			Write("type", c.Type())
	}

	if exceed := len(*constructs) - 3; hasLimit && exceed > 0 {
		for _, old := range (*constructs)[:exceed] {
			h.log.NewEventBuildMsg(glog.LogConstructEvent, -1, destroyedMsg+old.Type().String()).
				Write("key", old.Key()).Write("type", old.Type())
			outgoing = append(outgoing, old)
		}
		*constructs = slices.Delete(*constructs, 0, exceed)
	}
	for _, old := range outgoing {
		old.OnDestruct()
	}
	if len(outgoing) == 0 || h.Has(c.Key()) {
		h.evt.Emit(event.OnConstructSpawned, c)
	}
}

// Remove the whole matching batch first. Callbacks may mutate both lists.
func (h *Handler) remove(list *[]Construct, match func(Construct) bool) bool {
	var outgoing []Construct
	*list = slices.DeleteFunc(*list, func(v Construct) bool {
		if !match(v) {
			return false
		}
		outgoing = append(outgoing, v)
		return true
	})
	for _, v := range outgoing {
		v.OnDestruct()
		h.log.NewEventBuildMsg(glog.LogConstructEvent, -1, destroyedMsg+v.Type().String()).
			Write("key", v.Key()).Write("type", v.Type())
	}
	return len(outgoing) > 0
}

// Tick runs every frame; with no constructs there is nothing to expire, and the check inlines.
func (h *Handler) Tick() {
	if len(h.constructs) > 0 || len(h.consNoLimit) > 0 {
		h.tick()
	}
}

func (h *Handler) tick() {
	expired := func(v Construct) bool { return v.Expiry() == *h.f }
	h.remove(&h.constructs, expired)
	h.remove(&h.consNoLimit, expired)
}

func (h *Handler) ConstructsByType(t GeoConstructType) ([]Construct, []Construct) {
	var match []Construct
	var notMatch []Construct
	for _, v := range h.constructs {
		if v.Type() == t {
			match = append(match, v)
		} else {
			notMatch = append(notMatch, v)
		}
	}
	for _, v := range h.consNoLimit {
		if v.Type() == t {
			match = append(match, v)
		} else {
			notMatch = append(notMatch, v)
		}
	}
	return match, notMatch
}

// how many of the given
// Visit enumerates the live registrations without exposing either backing slice.
func (h *Handler) Visit(fn func(Construct)) {
	for _, v := range h.constructs {
		fn(v)
	}
	for _, v := range h.consNoLimit {
		fn(v)
	}
}

func (h *Handler) Count() int {
	count := 0
	for _, v := range h.constructs {
		count += v.Count()
	}
	for _, v := range h.consNoLimit {
		count += v.Count()
	}
	return count
}

func (h *Handler) CountByType(t GeoConstructType) int {
	count := 0
	for _, v := range h.constructs {
		if v.Type() == t {
			count++
		}
	}
	for _, v := range h.consNoLimit {
		if v.Type() == t {
			count++
		}
	}
	return count
}

func (h *Handler) Has(key int) bool {
	for _, v := range h.constructs {
		if v.Key() == key {
			return true
		}
	}
	for _, v := range h.consNoLimit {
		if v.Key() == key {
			return true
		}
	}
	return false
}

func (h *Handler) Expiry(t GeoConstructType) int {
	expiry := -1
	for _, v := range h.constructs {
		if v.Type() == t {
			if expiry == -1 {
				expiry = v.Expiry()
			} else if expiry > v.Expiry() {
				expiry = v.Expiry()
			}
		}
	}
	for _, v := range h.consNoLimit {
		if v.Type() == t {
			if expiry == -1 {
				expiry = v.Expiry()
			} else if expiry > v.Expiry() {
				expiry = v.Expiry()
			}
		}
	}

	expiry -= *h.f

	if expiry < 0 {
		return 0
	}

	return expiry
}

// destroy key if exist, return true if destroyed
func (h *Handler) Destroy(key int) bool {
	match := func(v Construct) bool { return v.Key() == key }
	return h.remove(&h.constructs, match) || h.remove(&h.consNoLimit, match)
}
