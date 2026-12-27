using System.Text.Json.Nodes;

namespace Rotation;

// Stage 03D: timeline events are executed by the ability's timeline runtime, so
// nodes can pause, resume, jump or stop the instance and every event can call a
// node group. Frames are cast-relative (0 = F1).
static class TimelineIr {
  public static void Append(BlueprintDoc doc, Obj character, IrResult result) {
    var issues=result.Issues;
    var list = new Arr();
    foreach (var track in doc.Tracks) {
      if (track.Disabled) continue;
      foreach (var e in track.Events.OrderBy(e => e.Frame)) {
        result.Event=e.Id;
        void AppendEvent(Obj item) {
          if(track.Kind=="ownerCue")item["owner"]=true;
          if(track.Kind=="worldCue")item["world"]=true;
          item["id"]=e.Id; item["track"]=track.Id;
          if (!string.IsNullOrEmpty(e.Group)) item["group"]=e.Group;
          list.Add(result.Mark(item,e.Id));
        }
        if(track.Kind is "ownerCue" or "worldCue" or "cue" && (string.IsNullOrWhiteSpace(e.Group)||e.Phase is not ("" or "trigger"))){
          issues.Add(new("actor.cue",IssueLevel.Error,"定点轨道需要选择节点组和触发阶段。",e.Id));continue;
        }
        if(e.Clip!=null){character["stateVersion"]=1;AppendEvent(StateTracks.Emit(doc,track,e,result));continue;}
        if(string.IsNullOrEmpty(e.Group) && track.Kind is "cancelWindow" or "resist" or "vulnerable"){
          if(e.Duration<=0 || e.Phase is not ("" or "trigger" or "enter"))
            issues.Add(new("timeline.window",IssueLevel.Error,"动作窗口需要正数持续帧，阶段请选择触发或进入。",e.Id));
          AppendEvent(new Obj{["frame"]=e.Frame,["duration"]=e.Duration,["window"]=track.Kind=="cancelWindow"?"cancel":track.Kind});
          continue;
        }
        var phase = string.IsNullOrWhiteSpace(e.Phase) ? "trigger" : e.Phase;
        if (track.Kind == "period" && phase == "trigger") phase = "period";
        var actions = Actions(doc, track, e, result);
        if (actions.Count == 0) continue;
        int frame = phase == "exit" ? e.Frame + e.Duration : e.Frame;
        if (phase == "period") {
          var item = new Obj {
            ["frame"] = frame, ["phase"] = "period", ["duration"] = e.Duration,
            ["interval"] = e.Interval, ["actions"] = actions
          };
          var sequence = (e.Sequence ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => int.TryParse(t, out var n) && n > 0 ? n : 0).Where(n => n > 0).ToList();
          if (!string.IsNullOrWhiteSpace(e.Sequence) && sequence.Count!=e.Sequence.Split(',').Length)
            issues.Add(new Issue("timeline.sequence",IssueLevel.Error,"循环间隔序列只能包含正整数。",e.Id));
          if (sequence.Count > 0)
            item["sequence"] = new Arr(sequence.Select(n => (JsonNode)JsonValue.Create(n)).ToArray());
          if (e.Count>0) item["count"]=e.Count;
          if (!string.IsNullOrWhiteSpace(e.UntilVar)) {
            if (!doc.Nodes.Any(n=>n.Type=="skillVar" && n.Key==e.UntilVar) &&
                e.UntilVar is not ("decode" or "shots" or "casting" or "fagio" or "maxBeams"))
              issues.Add(new Issue("timeline.until",IssueLevel.Error,"循环终止变量不存在 "+e.UntilVar,e.Id));
            item["until"]=new Arr(new Obj { ["var"]=e.UntilVar, ["atLeast"]=e.UntilValue });
          }
          if (sequence.Count==0 && e.Interval<=0)
            issues.Add(new Issue("timeline.period",IssueLevel.Error,"周期事件需要正数间隔或间隔序列。",e.Id));
          AppendEvent(item);
        } else if (phase == "cancel") {
          AppendEvent(new Obj { ["phase"] = "cancel", ["actions"] = actions });
        } else {
          bool span=phase!="exit" && track.Kind=="state" && string.IsNullOrWhiteSpace(e.Group) && e.Duration>0;
          var item=new Obj { ["frame"]=frame, ["phase"]=phase, ["actions"]=actions };
          if(span){
            item["duration"]=e.Duration;
            actions[0]["op"]="span";
          }
          AppendEvent(item);
          // Mark both edges. Older snapshots keep their literal state writes.
          if(span){
            var end=State(0);end["op"]="spanEnd";
            AppendEvent(new Obj {["frame"]=e.Frame+e.Duration,["phase"]="exit",["actions"]=new Arr(end)});
          }
        }
      }
    }
    result.Event=null;
    if (list.Count > 0) character["timeline"] = list;
  }

  static Arr Actions(BlueprintDoc doc, TimelineTrack track, TimelineEvent e, IrResult result) {
    if (!string.IsNullOrWhiteSpace(e.Group)) return SkillIr.GroupActions(doc, e, result);
    var actions = new Arr();
    switch (track.Kind) {
      case "beam": actions.Add(Hit(e.Value, true)); break;
      case "sweep": actions.Add(Hit(e.Value, false)); break;
      case "heat": actions.Add(Add(e.Stack, e.Value)); break;
      case "state": actions.Add(State((int)Math.Round(e.Value))); break;
      case "tryCancel":actions.Add(new Obj{["type"]="tryCancel"});break;
      case "release": actions.Add(new Obj { ["type"] = "release", ["delay"] = 1 }); break;
      case "period": actions.Add(e.Stack == "" ? Hit(e.Value, false) : Add(e.Stack, e.Value)); break;
    }
    return actions;
  }

  static Obj Hit(double multiplier, bool beam) => new() {
    ["type"] = "hit",
    ["hit"] = new Obj {
      ["mult"] = new Obj { ["const"] = multiplier },
      ["element"] = "cryo", ["tag"] = "charge", ["beam"] = beam,
      ["boxW"] = SandroneBlueprint.ShotWidth, ["boxL"] = SandroneBlueprint.ShotLength(beam), ["offsetY"] = SandroneBlueprint.ShotOffsetY
    }
  };

  static Obj Add(string stack, double value) => new() {
    ["type"] = "add", ["var"] = string.IsNullOrWhiteSpace(stack) ? "decode" : stack,
    ["amount"] = new Obj { ["const"] = (int)Math.Round(value) }
  };

  static Obj State(int state) => new() { ["type"] = "state", ["state"] = state };
}
