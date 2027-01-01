// RotationLab extension. One local process per live sample. Neither wall
// clock nor client refresh rate is consulted by the combat simulation.
package main

import (
	"bufio"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"math/rand/v2"
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/action"
	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"github.com/genshinsim/gcsim/pkg/core/spatial"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/gcs/eval"
	"github.com/genshinsim/gcsim/pkg/simulation"
	"github.com/genshinsim/gcsim/pkg/simulator"
)

var errLiveClosed = errors.New("会话已关闭")

type liveRequest struct {
	Gestures []rotation.Gesture `json:"gestures,omitempty"`
	ID       string             `json:"id"`
	Seq      int                `json:"seq"`
	From     int                `json:"from"`
	Count    int                `json:"count"`
	Until    string             `json:"until"`
	Next     string             `json:"next,omitempty"`
	Who      *int               `json:"who,omitempty"`
	Before   string             `json:"before,omitempty"`
	Actions  []rotation.Command `json:"actions,omitempty"`
	Detail   bool               `json:"detail,omitempty"`
}
type liveAvailability struct {
	Frames int    `json:"frames"`
	Block  string `json:"block,omitempty"`
}
type liveReply struct {
	EnemyDecisions []labtrace.EnemyDecision    `json:"enemyDecisions,omitempty"`
	EnemyActions   []any                       `json:"enemyActions,omitempty"`
	InputCounts    *rotation.Counts            `json:"inputCounts,omitempty"`
	Markers        []rotation.Marker           `json:"markers,omitempty"`
	ID             string                      `json:"id"`
	Seq            int                         `json:"seq"`
	Seed           string                      `json:"seed"`
	Frame          int                         `json:"frame"`
	End            bool                        `json:"end"`
	Error          string                      `json:"error,omitempty"`
	Stop           string                      `json:"stop,omitempty"`
	Row            []any                       `json:"row"`
	Rows           [][]any                     `json:"rows,omitempty"`
	Ready          map[string]liveAvailability `json:"ready"`
	NormalChanges  []liveNormalChange          `json:"normalChanges,omitempty"`
	Receipts       []simulation.Receipt        `json:"receipts,omitempty"`
	Heals          []liveHeal                  `json:"heals,omitempty"`
	Hits           [][]any                     `json:"hits,omitempty"`
	Bodies         []spatial.Track             `json:"bodies,omitempty"`
	Attacks        []*spatial.Attack           `json:"attacks,omitempty"`
	Trail          []spatial.Pose              `json:"trail,omitempty"`
}

// A checkpoint can span many swings. Keep a single up-to-date record per
// changed input, including older projectiles which land after two newer casts.
type liveNormalChange struct {
	Who int `json:"who"`
	*info.NormalSwing
}

type liveSession struct {
	normalIndex                        map[[2]int]int
	read                               *bufio.Scanner
	out                                *json.Encoder
	id                                 string
	seq, stopAt, lastLog, hits, attack int
	req                                liveRequest
	reply                              liveReply
}

func (l *liveSession) observeNormal(who int, v *info.NormalSwing) {
	key := [2]int{who, v.Frame}
	if index, ok := l.normalIndex[key]; ok {
		l.reply.NormalChanges[index].NormalSwing = v
		return
	}
	if l.normalIndex == nil {
		l.normalIndex = make(map[[2]int]int)
	}
	l.normalIndex[key] = len(l.reply.NormalChanges)
	l.reply.NormalChanges = append(l.reply.NormalChanges, liveNormalChange{Who: who, NormalSwing: v})
}

func labLive(config string, batch uint64, id string, in io.Reader, out io.Writer) error {
	if batch == 0 || len(id) > 96 {
		return fmt.Errorf("交互会话必须指定固定种子和有效编号")
	}
	text, err := simulator.ReadConfig(config)
	if err != nil {
		return err
	}
	file := ast.NewFile()
	cfg, graph, err := simulator.Parse(file, text)
	if err != nil {
		return err
	}
	seed := rand.NewPCG(batch, 0x524f544154494f4e).Uint64()
	c, err := simulation.NewCore(int64(seed), true, cfg)
	if err != nil {
		return err
	}
	c.EnemyDecisions = &labtrace.EnemyLog{}
	scene := c.Combat.RecordScene(seed, &c.F)
	ctrl := c.Log.(*glog.Ctrl)
	ctrl.Observe = func(raw, actor int, channel, name string) {
		if channel == "damage" {
			scene.Damage()
		}
	}
	ev, err := eval.NewEvaluator(file, graph, c)
	if err != nil {
		return err
	}
	s, err := simulation.New(cfg, ev, c)
	if err != nil {
		return err
	}
	live := &liveSession{id: id, read: bufio.NewScanner(in), out: json.NewEncoder(out)}
	live.read.Buffer(make([]byte, 4096), 4<<20)
	s.FrameBoundary = live.boundary
	_, err = s.Run()
	if errors.Is(err, errLiveClosed) {
		return nil
	}
	return err
}

func (l *liveSession) handleInput(s *simulation.Simulation) error {
	for l.read.Scan() {
		var in liveRequest
		problem := ""
		if err := json.Unmarshal(l.read.Bytes(), &in); err != nil {
			problem = "无法读取命令"
		} else if in.ID != l.id || in.Seq != l.seq+1 || in.From != s.C.F {
			problem = "会话、序号或起始帧已过期"
		} else if in.Until == "cancel" {
			return errLiveClosed
		} else if in.Count < 1 || in.Count > 36000 || in.Detail && in.Count > 600 {
			problem = "普通推进最多 36000 帧，逐帧明细每批最多 600 帧"
		} else if in.Next != "" && (action.StringToAction(in.Next) < action.ActionSkill || action.StringToAction(in.Next) > action.ActionWalk) {
			problem = "下一动作无效"
		} else if in.Who != nil && (*in.Who < 0 || *in.Who >= len(s.C.Player.Chars())) {
			problem = "候选队员无效"
		} else {
			switch in.Until {
			case "", "hit", "ready", "cast", "event", "enemy":
				if err := s.AppendInputs(in.Actions, in.Gestures, in.Before); err != nil {
					problem = err.Error()
				}
			default:
				problem = "未知的停止条件"
			}
		}
		if problem != "" {
			if err := l.out.Encode(liveReply{ID: l.id, Seq: l.seq, Frame: s.C.F, Error: problem}); err != nil {
				return err
			}
			continue
		}
		l.seq = in.Seq
		l.stopAt = s.C.F + in.Count
		l.req = in
		return nil
	}
	if err := l.read.Err(); err != nil {
		return err
	}
	return errLiveClosed
}

func availability(s *simulation.Simulation, k action.Action, who int) liveAvailability {
	p := s.C.Player
	block := s.InputStatus(k, who)
	frames := 0
	if k == action.ActionAttack {
		frames = p.NormalRecoveryFrames()
	} else {
		frames = p.RecoveryFrames(k)
	}
	switch k {
	case action.ActionSwap:
		if who != p.Active() {
			frames = max(frames, p.SwapCD)
		}
	case action.ActionSkill:
		v := s.ButtonState(who)
		if v.Charges < 1 || v.SkillBlock != "" {
			frames = max(frames, v.NextCharge)
		}
		if block == "" {
			block = v.SkillBlock
		}
	case action.ActionBurst:
		v := s.ButtonState(who)
		frames = max(frames, v.BurstCD)
		if block == "" {
			block = v.BurstBlock
		}
	case action.ActionDash:
		if p.DashLockout && p.DashCDExpirationFrame > s.C.F {
			frames = max(frames, p.DashCDExpirationFrame-s.C.F)
			if block == "" {
				block = "冲刺冷却中"
			}
		}
	}
	return liveAvailability{Frames: frames, Block: block}
}

var liveActions = []action.Action{action.ActionSkill, action.ActionBurst, action.ActionAttack, action.ActionCharge, action.ActionDash, action.ActionJump, action.ActionAim, action.ActionWalk}

func (l *liveSession) ready(s *simulation.Simulation) bool {
	who := s.C.Player.Active()
	if l.req.Who != nil {
		who = *l.req.Who
	}
	if who != s.C.Player.Active() || l.req.Next == "swap" {
		return availability(s, action.ActionSwap, who).Block == ""
	}
	if l.req.Next != "" {
		return availability(s, action.StringToAction(l.req.Next), who).Block == ""
	}
	for _, k := range liveActions[:6] {
		if availability(s, k, who).Block == "" {
			return true
		}
	}
	return false
}

func (l *liveSession) boundary(s *simulation.Simulation, row []any, done bool) error {
	c := s.C
	scene := c.Combat.Scene
	if scene.Cut != nil || scene.Invalid != 0 {
		return fmt.Errorf("F%d 战场记录达到上限或几何无效，请缩短录制", c.F)
	}
	if c.F == 0 {
		for i, u := range c.Player.Chars() {
			if u.LabNormals != nil {
				u.LabNormals.OnChange = func(v *info.NormalSwing) { l.observeNormal(i, v) }
			}
		}
	}
	b := &l.reply
	l.lastLog = c.Log.(*glog.Ctrl).DrainFrame(l.lastLog, func(e *glog.LogEvent) {
		if move, ok := e.Logs["enemyAction"]; ok {
			b.EnemyActions = append(b.EnemyActions, move)
			if (l.req.Until == "event" || l.req.Until == "enemy") && b.Stop == "" {
				b.Stop = l.req.Until
			}
		}
		if e.Msg == "lab.marker" {
			if m, ok := e.Logs["marker"].(rotation.Marker); ok {
				b.Markers = append(b.Markers, m)
				if m.Kind == "pause" {
					b.Stop = "target"
				} else if l.req.Until == "event" && b.Stop == "" {
					b.Stop = "event"
				}
			}
		}
		if e.Event == glog.LogHealEvent {
			before, ok := e.Logs["previous_hp"].(float64)
			after, valid := e.Logs["current_hp"].(float64)
			if ok && valid && after > before {
				pos := c.Combat.Player().Pos()
				b.Heals = append(b.Heals, liveHeal{e.Frame, e.CharIndex, after - before, pos.X, pos.Y})
			}
		}
		if e.Event.String() == "damage" {
			l.hits++
			a := e.Logs
			b.Hits = append(b.Hits, []any{e.Frame, e.CharIndex, e.Msg, a["ele"], a["crit"], a["target"], a["damage"], l.hits, liveHitDetail(a)})
		}
	})
	if l.req.Detail {
		b.Rows = append(b.Rows, row)
	}
	for _, t := range scene.Tracks {
		if t.Kind == "player" && t.End == c.F && len(t.Steps) > 0 {
			if pose := t.Steps[len(t.Steps)-1]; pose.Frame == c.F {
				b.Trail = append(b.Trail, pose)
			}
			break
		}
	}
	for _, r := range s.TakeReceipts() {
		b.Receipts = append(b.Receipts, r)
		switch r.Status {
		case "rejected", "expired":
			if l.req.Until != "" {
				b.Stop = r.Status
			}
		case "executed", "noop":
			if l.req.Until == "cast" {
				b.Stop = "cast"
			}
		}
	}
	switch {
	case done:
		b.Stop = "end"
		b.InputCounts = s.InputCounts()
	case c.F == 0:
		b.Stop = "start"
	case b.Stop != "": // target loss and rejections take priority over readiness
	case l.req.Until == "cast" && s.SequentialCastThisFrame():
		b.Stop = "cast"
	case l.req.Until == "hit" && len(b.Hits) > 0:
		b.Stop = "hit"
	case l.req.Until == "event" && (len(scene.Attacks) > l.attack || len(b.Receipts) > 0):
		b.Stop = "event"
	case l.req.Until == "ready" && l.ready(s):
		b.Stop = "ready"
	case c.F >= l.stopAt && b.Stop == "":
		b.Stop = "count"
	}
	if b.Stop == "" {
		return nil
	}
	b.ID, b.Seq, b.Frame, b.End, b.Row, b.Seed = l.id, l.seq, c.F, done, row, strconv.FormatUint(uint64(c.Seed), 10)
	b.Ready = map[string]liveAvailability{}
	for _, k := range liveActions {
		b.Ready[k.String()] = availability(s, k, c.Player.Active())
	}
	for idx := range c.Player.Chars() {
		b.Ready["swap"+strconv.Itoa(idx)] = availability(s, action.ActionSwap, idx)
	}
	for _, t := range scene.Tracks {
		if t.End == c.F && len(t.Steps) > 0 {
			v := *t
			v.Steps = v.Steps[len(v.Steps)-1:]
			b.Bodies = append(b.Bodies, v)
		}
	}
	b.EnemyDecisions = c.EnemyDecisions.Drain()
	b.Attacks = scene.Attacks[l.attack:]
	l.attack = len(scene.Attacks)
	if err := l.out.Encode(b); err != nil {
		return err
	}
	clear(l.normalIndex)
	l.reply = liveReply{}
	if done {
		return nil
	}
	return l.handleInput(s)
}
