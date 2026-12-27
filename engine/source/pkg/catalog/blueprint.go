// RotationLab extension. AGPL-3.0-or-later.
package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
	"google.golang.org/protobuf/proto"
)

// All blueprint weapons share one catalog entry (Tome base curve). The item's
// own Init replaces the base stats with the values from the IR, so different
// blueprints can still have different ATK and substats.
func init() {
	w := proto.Clone(WeaponMap[keys.TomeOfTheEternalFlow]).(*model.WeaponData)
	w.Id = 14599
	w.Key = keys.LabBlueprint.String()
	w.ImageName = "UI_EquipIcon_Catalyst_Blueprint"
	WeaponMap[keys.LabBlueprint] = w
}
