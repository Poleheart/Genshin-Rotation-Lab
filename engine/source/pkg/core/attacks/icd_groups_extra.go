// RotationLab. AGPL-3.0-or-later.
package attacks

// Keep local timers separate from the generated catalogue. The timer alone
// resets the counter. Repeat the two-hit pattern for long, rapid sequences.
const (
	ICDGroupEveryOtherTwoSeconds ICDGroup = ICDGroupEveryOther + 1 + iota
	ICDGroupEveryOtherFiveSeconds
	ICDGroupOnceTwoSeconds
)

var extraTimers = map[ICDGroup]int{
	ICDGroupEveryOtherTwoSeconds:  120,
	ICDGroupEveryOtherFiveSeconds: 300,
	ICDGroupOnceTwoSeconds:        120,
}

func init() {
	for _, rule := range []ICDGroup{ICDGroupEveryOtherTwoSeconds, ICDGroupEveryOtherFiveSeconds, ICDGroupOnceTwoSeconds} {
		if int(rule) != len(ICDGroupResetTimer) {
			panic("unexpected end of ICD group table")
		}
		period := extraTimers[rule]
		applies := []float64{1, 0}
		if rule != ICDGroupOnceTwoSeconds {
			applies = make([]float64, period*2)
			for i := 0; i < len(applies); i += 2 {
				applies[i] = 1
			}
		}
		ICDGroupResetTimer = append(ICDGroupResetTimer, period)
		ICDGroupEleApplicationSequence = append(ICDGroupEleApplicationSequence, applies)
		ICDGroupDamageSequence = append(ICDGroupDamageSequence, []float64{1})
	}
}
