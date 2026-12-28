package shortcut

import "github.com/genshinsim/gcsim/pkg/core/keys"

func init() {
	for _, set := range []keys.Set{
		keys.Adventurer,
		keys.LuckyDog,
		keys.TravelingDoctor,
		keys.TinyMiracle,
		keys.PrayersForIllumination,
		keys.PrayersForDestiny,
		keys.PrayersForWisdom,
		keys.PrayersToSpringtime,
	} {
		SetNameToKey[set.String()] = set
	}
}
