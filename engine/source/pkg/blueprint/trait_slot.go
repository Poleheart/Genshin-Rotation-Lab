package blueprint

import (
	"fmt"
	"regexp"
	"strings"
	"unicode/utf8"
)

// A missing list is the legacy nine-slot layout. An explicit empty list
// means that the author removed every passive and constellation.
type TraitSlot struct {
	ID, Name        string
	Ascension, Cons int
}

var traitID = regexp.MustCompile("^(innate|a1|a4|p[0-9a-f]{12}|c[1-6])$")

func (a Avatar) traitKeys() []string {
	if a.TraitSlots == nil {
		return legacyTraits
	}
	ids := make([]string, 0, len(a.TraitSlots))
	for _, s := range a.TraitSlots {
		ids = append(ids, s.ID)
	}
	return ids
}

func (s TraitSlot) active(ascension, cons int) bool {
	return ascension >= s.Ascension && cons >= s.Cons
}

func (a Avatar) validateSlots() error {
	found := make(map[string]bool)
	for _, s := range a.TraitSlots {
		if !traitID.MatchString(s.ID) || found[s.ID] || strings.TrimSpace(s.Name) == "" || utf8.RuneCountInString(s.Name) > 80 {
			return fmt.Errorf("天赋或命之座的编号、名称无效或重复 %q", s.ID)
		}
		found[s.ID] = true
		if s.ID[0] == 'c' {
			if s.Cons != int(s.ID[1]-'0') || s.Ascension != 0 {
				return fmt.Errorf("命之座 %s 的层级不匹配", s.ID)
			}
		} else if s.Cons != 0 || s.Ascension < 0 || s.Ascension > 6 {
			return fmt.Errorf("天赋 %s 需要突破 0 到 6 阶", s.ID)
		}
	}
	return nil
}
