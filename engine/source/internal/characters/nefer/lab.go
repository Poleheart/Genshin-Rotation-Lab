// RotationLab extension. AGPL-3.0-or-later.
package nefer

import (
	"fmt"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
)

func (c *char) traceCharge(src int, phase string) labtrace.Entry {
	p := c.Core.Player
	return labtrace.Entry{Kind: "decision", Actor: c.Index(), Key: "幻戏判定", Address: labtrace.Address{Asset: "native/nefer"}, Node: "charge." + phase, Cast: fmt.Sprintf("%d/charge@%d", c.Index(), src), Local: labtrace.I(c.Core.F - src), State: phase, Value: labtrace.N(c.phantasmCharges), Note: fmt.Sprintf("草露 %d · 山月草露 %d · 剩余幻戏 %d · 影舞%s", p.VerdantDew(), p.MoonridgeDew(), c.phantasmCharges, map[bool]string{true: "生效", false: "未生效"}[c.StatusIsActive(shadowDanceKey)])}
}
func (c *char) traceCharges(src int, to int, reason string) {
	if t := c.Core.Trace; t != nil {
		line := c.traceCharge(src, "charges")
		line.Kind = "write"
		line.Key = "剩余幻戏"
		line.Before = labtrace.N(c.phantasmCharges)
		line.After = labtrace.N(to)
		line.Note = reason
		line.Value = nil
		if reason != "幻戏发动" {
			line.Cast = ""
			line.Local = nil
		}
		t.Put(line)
	}
}

// Record the branch actually taken. An input may turn into a different attack
// while held, and lingering hits can land during the next input.
func (c *char) labCharge(src int, phase string) {
	if !c.Core.Flags.LogDebug {
		return
	}
	if t := c.Core.Trace; t != nil {
		t.Put(c.traceCharge(src, phase))
	}
	c.Core.Log.NewEvent("nefer charge phase", glog.LogCharacterEvent, c.Index()).
		Write("input_frame", src).Write("phase", phase).
		Write("dew", c.Core.Player.VerdantDew()).Write("moon_dew", c.Core.Player.MoonridgeDew()).
		Write("remaining", c.phantasmCharges).Write("shadow_dance", c.StatusIsActive(shadowDanceKey))
}

func (c *char) LabDew() (int, int, int, int) {
	left := c.phantasmCharges
	if !c.StatusIsActive(shadowDanceKey) {
		left = 0
	}
	return c.Core.Player.VerdantDew(), c.Core.Player.MoonridgeDew(), c.currentVeilStacks(), left
}

func (c *char) LabDewProgress() (float64, int) { return c.Core.Player.DewProgress() }
