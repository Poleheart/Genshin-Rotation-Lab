package character

import (
	"fmt"
	"math"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/player"
)

// ActionStam provides default implementation for stam cost for charge and dash
// character should override this though
func (c *Character) ActionStam(a action.Action, p map[string]int) float64 {
	switch a {
	case action.ActionCharge:
		// 20 sword (most)
		// 25 polearm
		// 40 per second claymore
		// 50 catalyst
		switch c.Weapon.Class {
		case info.WeaponClassSword:
			return 20
		case info.WeaponClassSpear:
			return 25
		case info.WeaponClassCatalyst:
			return 50
		case info.WeaponClassClaymore:
			return 0
		case info.WeaponClassBow:
			return 0
		default:
			return 0
		}
	case action.ActionDash:
		// 18 per
		return 18
	default:
		return 0
	}
}

func (c *Character) Dash(p map[string]int) (action.Info, error) {
	// Execute dash CD logic
	c.ApplyDashCD()

	// consume stamina at end of the dash
	c.QueueDashStaminaConsumption(p)

	length := c.DashLength()
	dashJumpLength := c.DashToJumpLength()
	return action.Info{
		Frames: func(a action.Action) int {
			switch a {
			case action.ActionJump:
				return dashJumpLength
			default:
				return length
			}
		},
		AnimationLength: length,
		CanQueueAfter:   dashJumpLength,
		State:           action.DashState,
	}, nil
}

// set the dash CD. If the dash was on CD when this dash executes, lockout dash
func (c *Character) ApplyDashCD() {
	var evt glog.Event

	if c.Core.Player.DashCDExpirationFrame > c.Core.F {
		c.Core.Player.DashLockout = true
		c.Core.Player.DashCDExpirationFrame = c.Core.F + 1.5*60
		evt = c.Core.Log.NewEvent("dash cooldown triggered", glog.LogCooldownEvent, c.Index())
	} else {
		c.Core.Player.DashLockout = false
		c.Core.Player.DashCDExpirationFrame = c.Core.F + 0.8*60
		evt = c.Core.Log.NewEvent("dash lockout evaluation started", glog.LogCooldownEvent, c.Index())
	}

	evt.Write("lockout", c.Core.Player.DashLockout).
		Write("expiry", c.Core.Player.DashCDExpirationFrame-c.Core.F).
		Write("expiry_frame", c.Core.Player.DashCDExpirationFrame)
}

func (c *Character) QueueDashStaminaConsumption(p map[string]int) {
	// consume stam at the end
	c.Core.Tasks.Add(func() {
		spec := c.Core.Player.AbilStaminaSpec(c.Index(), action.ActionDash, p)
		if spec.Consume > 0 {
			c.Core.Player.UseStam(spec.Consume, action.ActionDash)
		}
	}, c.DashLength()-1)
}

func (c *Character) DashLength() int {
	switch c.CharBody {
	case info.BodyBoy, info.BodyLoli:
		return 21
	case info.BodyMale:
		return 19
	case info.BodyLady:
		return 22
	default:
		return 20
	}
}

func (c *Character) DashToJumpLength() int {
	switch c.CharBody {
	case info.BodyGirl, info.BodyLoli:
		return 4
	case info.BodyBoy:
		return 2
	default:
		return 3
	}
}

func (c *Character) Jump(p map[string]int) (action.Info, error) {
	animLength := 60 // Upperbound for jump for high/low plunge

	// 4/8 for claymore/bow/catalyst and 5/9 for sword/polearm
	lowPlunge := 4
	highPlunge := 8
	switch c.Weapon.Class {
	case info.WeaponClassSword, info.WeaponClassSpear:
		lowPlunge = 5
		highPlunge = 9
	}

	// All assisted jumps use the weapon's existing low / high plunge tables.
	// Persistent assistance takes precedence and does not spend the vortex.
	aided := player.HasHighJump(c.CharWrapper)
	if aided || c.Core.Status.Duration(player.StellarSwirlAirborneBuff) > 0 {
		if aided {
			c.Core.Player.SetAirborne(player.AirborneXianyun)
		} else {
			c.Core.Player.SetAirborne(player.AirborneStellarSwirl)
			c.Core.Status.Delete(player.StellarSwirlAirborneBuff)
		}
		return action.Info{
			Frames: func(a action.Action) int {
				switch a {
				case action.ActionLowPlunge:
					return lowPlunge
				case action.ActionHighPlunge:
					return highPlunge
				default:
					return animLength
				}
			},
			AnimationLength: animLength, CanQueueAfter: lowPlunge, State: action.JumpState,
		}, nil
	}

	// The "normal" jump gets upgraded into a boosted jump when a Stellar Vortex explodes while the character is jumping upwards
	f := c.JumpLength()
	return action.Info{
		// TODO: The height you jump to varies based on when during your jump the SSW vortex explodes at.
		// If it's towards the end of the jump it only makes the jump last a bit longer
		// therefore we need a function that is duration_of_jump(frame_when_ssw_explodes), as well
		// as which frame the player can plunge at after the ssw explosion
		Frames: func(a action.Action) int {
			if c.Core.Player.Airborne() == player.AirborneStellarSwirl {
				switch a {
				case action.ActionLowPlunge:
					return lowPlunge
				case action.ActionHighPlunge:
					return highPlunge
				default:
					return animLength // This is expected to later lead to action error because no other action besides plunges can be done while AirborneStellarSwirl
				}
			}
			return f
		},
		AnimationLength: animLength,
		CanQueueAfter:   lowPlunge,
		State:           action.JumpState,
	}, nil
}

func (c *Character) JumpLength() int {
	if c.Core.Player.LastAction.Type == action.ActionDash {
		switch c.CharBody {
		case info.BodyGirl, info.BodyBoy:
			return 34
		default:
			return 37
		}
	}
	switch c.CharBody {
	case info.BodyBoy, info.BodyGirl:
		return 31
	case info.BodyMale:
		return 28
	case info.BodyLady:
		return 32
	case info.BodyLoli:
		return 29
	default:
		return 30
	}
}

func (c *Character) Walk(p map[string]int) (action.Info, error) {
	f, ok := p["f"]
	if !ok {
		f = 1
	}
	walk := action.Info{
		Frames:          func(action.Action) int { return f },
		AnimationLength: f,
		CanQueueAfter:   f,
		State:           action.WalkState,
	}
	period := p["orbit"]
	if period == 0 {
		return walk, nil
	}
	if f < 1 || period < -36000 || period > 36000 || (period > -2 && period < 2) {
		return action.Info{}, fmt.Errorf("绕行需要正数步行帧 f，每圈帧数 orbit 的绝对值须在 2 至 36000 之间")
	}
	// Positive periods move clockwise. This is an explicitly timed test
	// path, not a speed-scaled estimate. An interrupted walk owns no tasks.
	step := info.DegreesToDirection(360 / float64(period))
	reportDistance := !info.HasMovementOverride(p)
	h := c.Core.Combat
	walk.OnAdvance = func() {
		for _, enemy := range h.Enemies() {
			if enemy == nil || !enemy.IsAlive() || enemy.Key() != h.DefaultTarget {
				continue
			}
			pivot := enemy.Pos()
			offset := h.Player().Pos().Sub(pivot)
			if offset.MagnitudeSquared() == 0 {
				return
			}
			h.SetPlayerPos(pivot.Add(offset.Rotate(step)))
			h.Player().SetDirection(pivot)
			if reportDistance {
				c.Core.Events.Emit(event.OnMovement, offset.Magnitude()*2*math.Pi/math.Abs(float64(period)))
			}
			return
		}
	}
	return walk, nil
}
