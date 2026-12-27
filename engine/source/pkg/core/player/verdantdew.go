package player

import (
	"fmt"

	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"

	"github.com/genshinsim/gcsim/pkg/core/glog"
)

type VerdantDewRateModFunc func() (float64, bool)

type verdantDewRateMod struct {
	Key    string
	Amount VerdantDewRateModFunc
	Expiry int
	Event  glog.Event
}

const (
	MaxVerdantDew   = 3
	dewWindowFrames = 150 // Lunar-Bloom refreshes the 2.5 s generation window.
	maxPartialDew   = 146 // Observed consecutive HUD gains in 60 fps footage, before rate modifiers.
)

// this has to be checked after the animation handler, since the task is set by the handler
func (h *Handler) verdantDewTick() {
	if t := h.Trace; t != nil && h.verdantDew >= MaxVerdantDew && h.verdantDewExpiryFrame > 0 && h.verdantDewExpiryFrame == *h.F {
		t.Put(labtrace.Entry{Kind: "expire", Key: "草露生成窗口", Actor: -1, Address: labtrace.Address{Asset: "native/lunar"}, Node: "dew.end", Cause: h.dewSource, Note: "草露已满，计时结束，本帧未累计进度"})
	}
	if h.verdantDew >= MaxVerdantDew || h.verdantDewExpiryFrame <= 0 || h.verdantDewExpiryFrame < *h.F {
		return
	}
	h.verdantDewGen()
}

func (h *Handler) SetDewRule(window, cost int) { h.dewWindow = window; h.dewCost = cost }
func (h *Handler) generationCost() float64 {
	if h.dewCost > 0 {
		return float64(h.dewCost)
	}
	return maxPartialDew
}
func (h *Handler) verdantDewGen() {
	cost := h.generationCost()
	if h.verdantDewExpiryFrame == *h.F {
		if t := h.Trace; t != nil {
			t.Put(labtrace.Entry{Kind: "expire", Key: "草露生成窗口", Actor: -1, Address: labtrace.Address{Asset: "native/lunar"}, Node: "dew.end", Cause: h.dewSource, Note: "本帧仍累计，未再次触发月绽放则下一帧停止"})
		}
		h.Log.NewEvent("verdant dew generation stopped", glog.LogElementEvent, -1)
	}

	before := h.partialDewCount
	rate := 1.0 + h.VerdantDewRateMod()
	h.partialDewCount += rate
	if t := h.Trace; t != nil && t.Values() {
		t.Put(labtrace.Entry{Kind: "progress", Key: "草露生成进度", Actor: -1, Address: labtrace.Address{Asset: "native/lunar"}, Node: "dew.tick", Before: labtrace.N(before), After: labtrace.N(h.partialDewCount), Value: labtrace.N(rate), Unit: fmt.Sprintf("/%g", cost), Cause: h.dewSource, Note: fmt.Sprintf("每帧推进，达到 %g 时生成，最多 3 枚", cost)})
	}
	if h.partialDewCount >= cost {
		h.AddVerdantDew()
		raw := h.partialDewCount
		h.partialDewCount = max(0, h.partialDewCount-cost)
		if h.verdantDew == MaxVerdantDew {
			h.partialDewCount = 0
		}
		if t := h.Trace; t != nil && t.Values() {
			t.Put(labtrace.Entry{Kind: "progress", Key: "草露生成进度", Actor: -1, Address: labtrace.Address{Asset: "native/lunar"}, Node: "dew.carry", Before: labtrace.N(raw), After: labtrace.N(h.partialDewCount), Unit: fmt.Sprintf("/%g", cost), Cause: h.dewWrite[0], Note: "扣去生成消耗，满额后清空余量"})
		}
	}
}

func (h *Handler) OnLunarBloom() {
	// Player.Tick precedes attacks. A bloom on F fuels ticks F+1 through F+150.
	before := h.verdantDewExpiryFrame
	window := h.dewWindow
	if window < 1 {
		window = dewWindowFrames
	}
	h.verdantDewExpiryFrame = *h.F + window
	if t := h.Trace; t != nil {
		cur := t.Current()
		note := fmt.Sprintf("从下一帧开始累计，刷新至本帧后 %d 帧", window)
		if h.verdantDew >= MaxVerdantDew {
			note = "已达 3 枚，刷新窗口但暂停累计"
		}
		h.dewSource = t.Put(labtrace.Entry{Kind: "window", Key: "草露生成截止帧", Actor: cur.Actor, Target: cur.Target, Address: labtrace.Address{Asset: "native/lunar"}, Node: "dew.window", Before: labtrace.N(before), After: labtrace.N(h.verdantDewExpiryFrame), Unit: "frame", Note: note})
	}
}

func (h *Handler) DewProgress() (float64, int) {
	return 100 * h.partialDewCount / h.generationCost(), max(0, h.verdantDewExpiryFrame-*h.F)
}

// sets verdant dew to an amt between 0 and 3, inclusive.
func (h *Handler) SetVerdantDew(amt int) {
	before := h.verdantDew
	h.verdantDew = max(min(amt, 3), 0)
	if h.Trace != nil {
		h.traceDew(0, before, h.verdantDew, "set")
	}
	h.Log.NewEvent(fmt.Sprintf("verdant dew set to %v", h.verdantDew), glog.LogElementEvent, -1)
}

func (h *Handler) AddVerdantDew() {
	if h.verdantDew >= MaxVerdantDew {
		return
	}
	h.verdantDew++
	if h.Trace != nil {
		h.traceDew(0, h.verdantDew-1, h.verdantDew, "gain")
	}

	h.Log.NewEvent(fmt.Sprintf("verdant dew gained: %v", h.verdantDew), glog.LogElementEvent, -1).Write("max", MaxVerdantDew)
	// Emit once after a successful gain. Overflow and Moonridge Dew
	// belong to different rules and must not grant a stack.
	if h.Events != nil {
		h.Events.Emit(event.OnVerdantDew, h.verdantDew)
	}
}

// returns the number of verdant and moonridge dew the player has
func (h *Handler) Dew() int {
	return h.verdantDew + h.moonridgeDew
}

func (h *Handler) ConsumeDew(amt int) int {
	if t := h.Trace; t != nil {
		choice := "草露优先"
		if h.verdantDew == 0 {
			choice = "草露不足，使用山月草露"
		}
		if h.Dew() == 0 {
			choice = "两种草露均不足"
		}
		defer t.Push(labtrace.Entry{Kind: "decision", Actor: h.Active(), Key: "草露消耗顺序", Node: "dew.pick", Address: labtrace.Address{Asset: "native/lunar"}, Before: labtrace.N(h.Dew()), Value: labtrace.N(amt), Note: fmt.Sprintf("%s · 草露 %d，山月草露 %d", choice, h.verdantDew, h.moonridgeDew)})()
	}
	consumed := 0

	if h.verdantDew > 0 {
		consumed += h.consumeVerdantDew(amt)
	}

	if amt == consumed {
		return consumed
	}

	if h.moonridgeDew > 0 {
		consumed += h.consumeMoonridgeDew(amt - consumed)
	}

	return consumed
}

// returns the number of verdant  dew the player has
func (h *Handler) VerdantDew() int {
	return h.verdantDew
}

func (h *Handler) consumeVerdantDew(amt int) int {
	consumed := min(amt, h.verdantDew)
	h.verdantDew -= consumed
	if h.Trace != nil {
		h.traceDew(0, h.verdantDew+consumed, h.verdantDew, "consume")
	}
	h.Log.NewEvent(fmt.Sprintf("%v verdant dew consumed: %v", consumed, h.verdantDew), glog.LogElementEvent, -1).Write("max", MaxVerdantDew)
	return consumed
}

// Moonridge Dew, Columbina A4 special resource for lunar bloom

// sets moonridge dew to an amt between 0 and 3, inclusive.
func (h *Handler) SetMoonridgeDew(amt int) {
	before := h.moonridgeDew
	h.moonridgeDew = max(min(amt, 3), 0)
	if h.Trace != nil {
		h.traceDew(1, before, h.moonridgeDew, "set")
	}
	h.Log.NewEvent(fmt.Sprintf("moonridge dew set to %v", h.moonridgeDew), glog.LogElementEvent, -1)
}

// returns the number of moonridge dew the player has
func (h *Handler) MoonridgeDew() int {
	return h.moonridgeDew
}

func (h *Handler) AddMoonridgeDew() {
	if h.moonridgeDew >= MaxVerdantDew {
		return
	}
	h.moonridgeDew++
	if h.Trace != nil {
		h.traceDew(1, h.moonridgeDew-1, h.moonridgeDew, "gain")
	}
	h.Log.NewEvent(fmt.Sprintf("moonridge dew gained: %v", h.moonridgeDew), glog.LogElementEvent, -1).Write("max", MaxVerdantDew)
}

func (h *Handler) consumeMoonridgeDew(amt int) int {
	consumed := min(amt, h.moonridgeDew)
	h.moonridgeDew -= consumed
	if h.Trace != nil {
		h.traceDew(1, h.moonridgeDew+consumed, h.moonridgeDew, "consume")
	}
	h.Log.NewEvent(fmt.Sprintf("%v moonridge dew consumed: %v", consumed, h.moonridgeDew), glog.LogElementEvent, -1).Write("max", MaxVerdantDew)
	return consumed
}

func (h *Handler) traceDew(which, before, after int, op string) {
	t := h.Trace
	name, asset := "草露", "native/lunar"
	actor := -1
	cause := h.dewWrite[which]
	if which == 1 {
		name = "山月草露"
		asset = "native/columbina"
		actor = t.Current().Actor
	}
	if op == "consume" {
		actor = h.Active()
	}
	if op == "gain" && which == 0 {
		cause = h.dewSource
	}
	note := "上限 3 枚"
	if which == 1 && op == "set" && after == 0 {
		op = "expire"
		note = "最近一次获得后 3600 帧到期"
	}
	h.dewWrite[which] = t.Put(labtrace.Entry{Kind: op, Actor: actor, Key: name, Address: labtrace.Address{Asset: asset}, Node: name + "." + op, Before: labtrace.N(before), After: labtrace.N(after), Value: labtrace.N(after - before), Unit: "count", Cause: cause, Note: note})
}
func (h *Handler) VerdantDewRateMod() float64 {
	n := 0
	amt := 0.0
	for _, mod := range h.verdantDewRateMods {
		if mod.Expiry > *h.F || mod.Expiry == -1 {
			x, done := mod.Amount()
			amt += x
			if !done {
				h.verdantDewRateMods[n] = mod
				n++
			}
		}
	}
	h.verdantDewRateMods = h.verdantDewRateMods[:n]
	return amt
}

func (h *Handler) AddVerdantDewRateMod(key string, dur int, f VerdantDewRateModFunc) {
	mod := verdantDewRateMod{
		Key:    key,
		Amount: f,
	}
	if dur == -1 {
		mod.Expiry = -1
	} else {
		mod.Expiry = *h.F + dur
	}
	ind := -1
	for i, v := range h.verdantDewRateMods {
		if v.Key == mod.Key {
			ind = i
		}
	}

	if ind == -1 {
		mod.Event = h.Log.NewEvent("verdant dew rate mod added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
		mod.Event.SetEnded(mod.Expiry)
		h.verdantDewRateMods = append(h.verdantDewRateMods, mod)
		return
	}

	if h.verdantDewRateMods[ind].Expiry > *h.F || h.verdantDewRateMods[ind].Expiry == -1 {
		h.Log.NewEvent("verdant dew rate mod refreshed", glog.LogStatusEvent, -1).
			Write("overwrite", true).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
		mod.Event = h.verdantDewRateMods[ind].Event
	} else {
		mod.Event = h.Log.NewEvent("verdant dew rate mod added", glog.LogStatusEvent, -1).
			Write("overwrite", false).
			Write("key", mod.Key).
			Write("expiry", mod.Expiry)
	}
	mod.Event.SetEnded(mod.Expiry)
	h.verdantDewRateMods[ind] = mod
}
