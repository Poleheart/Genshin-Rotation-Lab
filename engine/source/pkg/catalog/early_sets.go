package catalog

import (
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/model"
)

// Some scanner sets are not present in the upstream catalog. These numeric IDs
// identify the set, not an individual roll. No game files are needed.
func init() {
	for key, id := range map[keys.Set]uint32{
		keys.Adventurer:             10010,
		keys.LuckyDog:               10011,
		keys.TravelingDoctor:        10013,
		keys.TinyMiracle:            10004,
		keys.PrayersForIllumination: 15009,
		keys.PrayersForDestiny:      15010,
		keys.PrayersForWisdom:       15011,
		keys.PrayersToSpringtime:    15013,
	} {
		ArtifactMap[key] = &model.ArtifactData{SetId: id, Key: key.String(), ImageNames: &model.ArtifactImageData{}}
	}
}
