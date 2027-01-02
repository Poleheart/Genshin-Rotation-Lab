// RotationLab extension. AGPL-3.0-or-later.
package simulation

import (
	"github.com/genshinsim/gcsim/pkg/core/action"
	a "github.com/genshinsim/gcsim/pkg/core/attributes"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/keys"
	"github.com/genshinsim/gcsim/pkg/core/player/character"
	"maps"
	"math"
)

func labRound(x float64) float64 { return math.Round(x*1000) / 1000 }

// Called immediately before advancing the clock and once at the final boundary.
// The optimizer requests only selected frame boundaries. Never run extra actions to obtain stats.
func (s *Simulation) labFrame() {
	c := s.C
	if s.FrameBoundary != nil || s.LabFrames != nil {
		c.Combat.LabMisses = nil
		c.LabCancelled = nil
		c.LabRecasts = nil
	}
	if c.F < 0 {
		return
	}
	if s.LabFrames != nil {
		if _, ok := s.LabFrames[c.F]; !ok {
			return
		}
	}
	// Reading frame-end panels is not firing graph instructions.
	if c.Trace != nil {
		c.Trace.Reading = true
		defer func() { c.Trace.Reading = false }()
	}
	if view := c.Combat.Scene; view != nil && view.Boundary() {
		s.observeSpace(view)
	}
	p := c.Player
	team := make([]any, 0, len(p.Chars()))
	var targets, shields, motion []any
	self, _ := c.Combat.Player().(interface {
		CharacterAura(int, a.Element) info.Durability
	})
	for i, u := range p.Chars() {
		st := u.SelectStat(false, a.BaseHP, a.HPP, a.HP, a.BaseATK, a.ATKP, a.ATK, a.BaseDEF, a.DEFP, a.DEF, a.EM, a.ER, a.CR, a.CD, a.MoveSpeed, a.DamageTaken,
			a.PyroDurationReduction, a.HydroDurationReduction, a.ElectroDurationReduction, a.CryoDurationReduction)
		hp := st.MaxHP()
		row := make([]any, 0, 18)
		row = append(row, labRound(u.CurrentHPRatio()*hp), labRound(hp), labRound(u.Energy), labRound(u.EnergyMax), max(0, u.Cooldown(action.ActionSkill)), max(0, u.Cooldown(action.ActionBurst)), u.Charges(action.ActionSkill), labRound(u.CurrentHPDebt()), labRound(st.TotalATK()), labRound(st.TotalDEF()), labRound(st[a.EM]), labRound(st[a.ER]*100), labRound(st[a.CR]*100), labRound(st[a.CD]*100))
		mods := u.LabModsInto(s.labScratch)
		s.labScratch = mods
		var captions map[string]string
		if s.FrameBoundary != nil || s.LabFrames != nil || s.labLast[i] == nil || !maps.Equal(mods, s.labLast[i]) {
			// The recorded row takes ownership. Only unchanged dictionaries
			// may be refilled on the next character or frame.
			s.labScratch = nil
			row = append(row, mods)
			s.labLast[i] = mods
			if s.LabFrames == nil {
				captions = u.LabModTitles(mods)
			}
		}
		resource := labResource(u)
		if observers, ok := c.Blueprint.(interface {
			LabMountValues(int, map[string]float64) map[string]float64
		}); ok {
			resource = observers.LabMountValues(i, resource)
		}
		for _, v := range [...]struct {
			element a.Element
			label   string
		}{{a.Pyro, "火"}, {a.Hydro, "水"}, {a.Electro, "雷"}, {a.Cryo, "冰"}, {a.Dendro, "草"}} {
			var pct float64
			if stat := a.AuraDurationReduction(v.element); stat != a.NoStat {
				pct = st[stat]
			}
			var gauge info.Durability
			if self != nil {
				gauge = self.CharacterAura(i, v.element)
			}
			// Include the unmodified side of a gear comparison, too. Empty
			// frames need no extra data unless a reduction is being tracked.
			if pct == 0 && gauge <= info.ZeroDur {
				continue
			}
			if resource == nil {
				resource = map[string]float64{}
			}
			if pct != 0 {
				resource[v.label+"元素附着时间缩短%"] = labRound(pct * 100)
			}
			if self != nil {
				units := float64(max(0, gauge)) / 25
				if rounded := labRound(units); rounded > 0 || gauge <= info.ZeroDur {
					units = rounded
				}
				resource["自身"+v.label+"元素附着量 U"] = units
			}
		}
		if st[a.MoveSpeed] != 0 || st[a.DamageTaken] != 0 {
			if resource == nil {
				resource = map[string]float64{}
			}
			if st[a.MoveSpeed] != 0 {
				resource["移动速度加成%"] = labRound(st[a.MoveSpeed] * 100)
			}
			if st[a.DamageTaken] != 0 {
				resource["受到伤害变化%"] = labRound(st[a.DamageTaken] * 100)
			}
		}
		if s.cfg.HurtSettings.Poise > 0 || p.TracksPoise(i) {
			if resource == nil {
				resource = map[string]float64{}
			}
			resource["剩余韧性"] = labRound(p.PoiseLeft(i))
			resource["受到削韧降低%"] = labRound((1 - p.PoiseFactor(i)) * 100)
		}
		if p.Fallen(i) {
			if resource == nil {
				resource = map[string]float64{}
			}
			resource["无法战斗"] = 1
		}
		if resource != nil {
			if len(row) == 14 {
				row = append(row, nil)
			}
			row = append(row, resource)
		}
		if captions != nil {
			for len(row) < 16 {
				row = append(row, nil)
			}
			row = append(row, captions)
		}
		if s.FrameBoundary != nil || s.inputs != nil && s.LabFrames == nil {
			for len(row) < 17 {
				row = append(row, nil)
			}
			p.ByIndex(i).ObserveCombo(c.F, "timeout")
			row = append(row, s.ButtonState(i))
		}
		team = append(team, row)
	}
	for _, e := range c.Combat.Enemies() {
		if x, ok := e.(interface{ LabFrame() []any }); ok {
			targets = append(targets, x.LabFrame())
			if m, ok := e.(interface {
				PullWeight() int
				EnemyATKMultiplier() float64
				PetrifyRemaining() int
			}); ok {
				remain := m.PetrifyRemaining()
				if weight, attack := m.PullWeight(), m.EnemyATKMultiplier(); weight > 0 || attack != 1 || remain > 0 {
					pos := e.Pos()
					row := []any{e.Key(), labRound(pos.X), labRound(pos.Y), weight, labRound(attack)}
					if remain > 0 {
						row = append(row, remain)
					}
					motion = append(motion, row)
				}
			}
		}
	}
	for _, sh := range p.Shields.List() {
		shields = append(shields, []any{sh.Desc(), labRound(sh.CurrentHP()), sh.Expiry(), sh.ShieldTarget()})
	}
	var stellar []any
	for _, g := range c.Combat.Gadgets() {
		if obj, ok := g.(interface{ LabStellar() []any }); ok {
			stellar = append(stellar, obj.LabStellar())
		}
	}
	row := []any{p.Active(), labRound(p.Stam), p.SwapCD, p.CurrentState().String(), p.CurrentStateStart(), labRound(c.Combat.TotalDamage), team, targets, shields, stellar}
	if len(motion) > 0 {
		row = append(row, motion)
	}
	if s.LabFrames != nil {
		s.LabFrames[c.F] = row
		return
	}
	if s.FrameBoundary != nil {
		s.lastRow = row
		return
	}
	if s.LabDamageTrial {
		// Keep the same panel reads and their order. A DPS trial needs action
		// state, changes and target HP on every boundary, but never exports
		// party panels. Do not retain those vectors in the replay log.
		row[6] = []any{}
	}
	evt := c.Log.NewEvent("lab.frame", glog.LogDebugEvent, -1)
	if len(c.LabRecasts) > 0 {
		evt.Write("recasts", c.LabRecasts)
		c.LabRecasts = nil
	}
	if len(c.LabCancelled) > 0 {
		evt.Write("cancelled", c.LabCancelled)
		c.LabCancelled = nil
	}
	if len(s.actions.changes) > 0 {
		evt.Write("actions", s.actions.changes)
		s.actions.changes = nil
	}
	if len(s.C.Combat.LabMisses) > 0 {
		evt.Write("misses", s.C.Combat.LabMisses)
		s.C.Combat.LabMisses = nil
	}
	evt.Write("v", row)
}

// Only read established numeric conditions. Do not poll abilities or consume resources.
func labResource(u *character.CharWrapper) map[string]float64 {
	var m map[string]float64
	if actor, ok := u.Character.(interface{ LabActorResources() map[string]float64 }); ok {
		m = actor.LabActorResources()
	}
	read := func(name string, fields ...string) {
		n, err := u.Condition(fields)
		if err != nil {
			return
		}
		if m == nil {
			m = map[string]float64{}
		}
		switch v := n.(type) {
		case int:
			m[name] = float64(v)
		case float64:
			m[name] = labRound(v)
		}
	}
	k := u.Base.Key.String()
	if x, ok := u.Character.(interface{ LabJourney() (string, int, int) }); ok {
		name, count, wait := x.LabJourney()
		if m == nil {
			m = map[string]float64{}
		}
		m[name], m["真月重击冷却帧"] = float64(count), float64(wait)
	}

	switch k {
	case "vodyanitsa":
		read("遥久之歌剩余帧", "song")
		read("领唱", "lead-vocal")
		read("重唱", "chorus")
		read("黑与白的双音剩余帧", "duet")
		read("流荡风旋引爆后剩余帧", "after-vortex")
		read("柔波摇漾的低诉层数", "c4-hp")
	case "cyno":
		read("启途誓使剩余帧", "pact")
		read("末途真眼剩余帧", "eye")
		read("豺祭", "jackal")
		read("巡仪回能次数", "restores")
		read("令仪雷伤层数", "electro")
		read("令仪星超导层数", "shining")
	case "layla":
		read("已凝聚晚星", "stars")
		read("深眠", "sleep")
		read("护盾吸收量", "shield")
	case "aethercryo", "luminecryo":
		read("寒辉", "frostglow")
		read("凝冰之刃", "icepoint")
		read("真月重击冷却帧", "ice-cd")
	case "aratakiitto":
		read("乱神之怪力", "strength")
		read("阿丑耐久", "ushi-hp")
	case "mavuika":
		read("战意", "fightingspirit")
	case "sandrone":
		if x, ok := u.Character.(interface {
			LabDecode() (float64, int, int, int, int)
		}); ok {
			power, mode, stacks, left, shots := x.LabDecode()
			m = map[string]float64{"解算功率": power, "改进战术": float64(stacks), "改进战术剩余帧": float64(left), "本轮冷凝射线": float64(shots), "功率过载": 0, "解算模式": 0}
			if mode == 1 {
				m["解算模式"] = 1
			}
			if mode >= 2 {
				m["功率过载"] = 1
			}
		}
	case "nefer":
		if x, ok := u.Character.(interface{ LabDew() (int, int, int, int) }); ok {
			dew, moon, veil, left := x.LabDew()
			m = map[string]float64{"草露": float64(dew), "山月草露": float64(moon), "剩余幻戏": float64(left), "伪秘之帷": float64(veil)}
		}
		if x, ok := u.Character.(interface{ LabDewProgress() (float64, int) }); ok && m != nil {
			progress, remaining := x.LabDewProgress()
			m["草露进度%"] = labRound(progress)
			m["草露生成剩余帧"] = float64(remaining)
		}
	case "raidenshogun":
		if x, ok := u.Character.(interface{ LabResolve() float64 }); ok {
			m = map[string]float64{"愿力": labRound(x.LabResolve())}
		}
		read("梦想一心剩余帧", "isshin")
		read("上次消耗愿力", "spent")
		read("梦想一心回能次数", "restores")
		read("负愿前行触发次数", "reductions")
	case "neuvillette":
		read("可吸收源水之滴", "droplets")
	case "furina":
		if _, ok := m["气氛值"]; !ok {
			read("气氛值", "fanfare")
		}
	case "alhaitham":
		read("琢光镜", "mirrors")
	case "skirk":
		read("蛇之狡谋", "serpents_subtlety")
		read("虚境裂隙", "void_rifts")
	case "navia":
		read("裂晶弹片", "shrapnel")
	case "yanfei":
		read("丹火印", "seal-count")
	case "wanderer":
		read("空居力", "skydweller-points")
	case "ningguang":
		read("星璇", "jadeCount")
	case "xianyun":
		read("仙力助推", "adeptal-assistance")
	case "sethos":
		read("热砂炫影剩余支数", "sand")
		read("寂秘纸草经层数", "stacks")
		read("巡日塔门书冷却", "refund-cd")
	case "chongyun":
		read("重华叠霜领域剩余帧", "frost-left")
		read("浮云霜天冷却帧", "frost-icd")
	case "bennett":
		read("本人鼓舞剩余帧", "inspiration-left")
		read("本人鼓舞攻击力剩余帧", "inspiration-atk")
	case "diluc":
		read("逆焰之刃接续剩余帧", "searing-left")
		read("已施放逆焰之刃段数", "searing-stage")
		read("流火焦灼就绪", "flame-ready")
		read("炙热余烬层数", "ember-count")
		read("六命强化普攻剩余次数", "sword-count")
		read("黎明附魔剩余帧", "dawn-left")
	case "xiao":
		read("夜叉傩面剩余帧", "mask-left")
		read("六命免冷却剩余帧", "free-left")
		read("风轮两立增伤层数", "wind-stacks")
	case "noelle":
		read("大扫除剩余帧", "sweep-left")
		read("六命延长秒数", "sweep-extra")
		read("干净利落 · 累计命中", "cleanup")
	case "aloy":
		read("线圈", "coil")
		read("冰驰剩余帧", "ice-left")
		read("冰驰 · 冰伤层数", "ice-bonus")
	case "gorou":
		read("大将旗指物剩余帧", "flag-left")
		read("大将威仪剩余帧", "glory-left")
		read("犬坐延长次数", "glory-extension")
	case "yoimiya":
		read("袖火百景图层数", "trick-stacks")
		read("琉金火光目标", "blaze-target")
		read("琉金火光剩余帧", "blaze-left")
		read("琉金火光引爆间隔", "blaze-icd")
	case "tighnari":
		read("通塞识可用次数", "suffusion")
		read("识蕴领域敌人数", "occupants")
		read("二命草伤加成%", "dendro-bonus")
	case "lyney":
		read("猫猫帽甲耐久", "hat-1")
		read("猫猫帽乙耐久", "hat-2")
		read("隐具余数", "propSurplusStacks")
	case "shikanoinheizou":
		read("变格", "declension")
	case "mualani":
		read("浪势充能", "momentum")
	case "columbina":
		read("引力", "gravity")
		read("月之领域增益剩余帧", "moon-blessing-left")
		if x, ok := u.Character.(interface{ LabMoonDew() (int, int) }); ok && m != nil {
			quota, reset := x.LabMoonDew()
			if reset > 0 {
				m["山月草露可生成"] = float64(quota)
				m["额度重置剩余帧"] = float64(reset)
			}
		}
	}
	switch k {
	case "kachina", "mavuika", "chasca", "citlali", "iansan", "ifa", "kinich", "mualani", "ororon", "varesa", "xilonen", "aetherpyro", "luminepyro":
		read("夜魂值", "nightsoul", "points")
	}
	if k == "kinich" {
		read("死角方向", "blind_spot")
	}
	if s := u.Equip.Sets[keys.EpochalAdvent]; s != nil && s.GetCount() >= 4 {
		if m == nil {
			m = map[string]float64{}
		}
		m["星火"] = float64(u.Tag("epochaladvent-sparks"))
	}
	if count, ok := u.Tags["danica-song"]; ok {
		if m == nil {
			m = map[string]float64{}
		}
		m["祝歌"] = float64(count)
	}
	if w, ok := u.Equip.Weapon.(interface{ LabWeaponStacks() (string, int) }); ok {
		if m == nil {
			m = map[string]float64{}
		}
		name, stacks := w.LabWeaponStacks()
		m[name] = float64(stacks)
	}
	return m
}
