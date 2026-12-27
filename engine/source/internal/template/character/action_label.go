package character

import "github.com/genshinsim/gcsim/pkg/core/glog"

// ActionLabel publishes the resolved move after an input branches. It does not
// affect the action type seen by artifact, weapon or talent listeners.
func (c *Character) ActionLabel(phase, short string) {
	if !c.Core.Flags.LogDebug {
		return
	}
	c.Core.Log.NewEvent("native action label", glog.LogCharacterEvent, c.Index()).
		Write("phase", phase).Write("short", short).Write("input_frame", c.Core.F)
}
