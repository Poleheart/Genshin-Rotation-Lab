namespace Rotation;

sealed partial class IrResult {
  internal readonly Stack<(string Node,string Stage)> StrikeScopes=new();
  internal readonly Stack<string> SavedPanels=new();
  internal readonly HashSet<(BlueprintNode,string)> StrikePins=[];
  internal J StrikeSite(Obj part){
    J node=part["node"].Str();
    if(marks.TryGetValue(part,out var site))marks[node]=site;
    return node;
  }
}

static partial class SkillIr {
  // Resolve a typed wire where its input was authored. Parts are built fresh
  // for each consumer, so projections never steal JSON nodes or share state.
  static Obj StrikePart(BlueprintNode input,string port,Dictionary<string,BlueprintNode> nodes,
      Dictionary<string,BlueprintLink> links,IrResult r){
    if(!links.TryGetValue(input.Id+"\u0001"+port,out var wire)||!nodes.TryGetValue(wire.From.Node,out var n))return null;
    if(r.StrikePins.Count>64||!r.StrikePins.Add((input,port))){
      r.Issues.Add(new("launch.cycle",IssueLevel.Error,"攻击设置互相引用或嵌套超过 64 层。",input.Id,port));return null;
    }
    try{
      if(StrikeNodes.ChannelType(n.Type,out _))return r.Sockets?.Strike(n.Id);
      if(n.Type=="skillGroup"){
        var group=r.SkillDefinitions.FirstOrDefault(g=>g.Id==n.Key);
        var output=group?.Nodes.FirstOrDefault(x=>ClockNodes.Output(x.Type)&&ClockNodes.Port(x)==wire.From.Port);
        if(output!=null)return InCall(n,group,nodes,links,r,null,()=>StrikePart(output,"value",
          group.Nodes.ToDictionary(x=>x.Id),group.Links.GroupBy(x=>x.To.Node+"\u0001"+x.To.Port).ToDictionary(x=>x.Key,x=>x.First()),r));
      }
      void Error(string key,string text)=>r.Issues.Add(new("launch.part",IssueLevel.Error,text,n.Id,key));
      Obj Part(string key)=>StrikePart(n,key,nodes,links,r);
      J Value(string key,double v)=>Expr(n,key,v,nodes,links,r);
      var d=new Obj{["node"]=n.Id};
      void W(params string[] fields)=>Wired(d,n,nodes,links,r,fields);
      if(n.Type is "skillProbe" or "skillDamage" or "skillAura" && n.AttackVersion!=2)
        Error(wire.From.Port,"请先转换这份旧攻击图，保留延迟、附着和原有标签。");
      switch(n.Type){
        case "skillLoadPanel":
        case "skillCaptureStats":
        case "skillLaunch":return new Obj{["source"]=n.Id};
        case "skillProbe":{
          var area=AreaAt(n,"area",nodes,links,r);
          var objects=SharedNodes.Set(n,"objects",nodes,links,r);
          if(area==null&&objects==null)Error("area","命中判定需要空间范围或候选集合。");
          if(area==null){area=new Obj{["shape"]="circle",["width"]=120,["angle"]=360};d["setOnly"]=true;}
          if(objects!=null)d["targets"]=objects;
          if(SharedNodes.Set(n,"view",nodes,links,r) is Obj view){
            if(objects!=null||d["setOnly"]!=null||n.Text=="lock"||view["view"]?["profile"].Str()=="load")Error("view","取景名单需要命中时判定和备用空间范围，不能与候选集合或装填条件混用。");
            d["viewTargets"]=view;
          }
          area["pick"]="all";
          d["probe"]=n.Id;d["area"]=area;d["timing"]=n.Text;
          if(!StrikeNodes.Timings.Contains(n.Text))Error("timing","请选择判定时点。");
          W("timing");
          foreach(var k in new[]{"center","sort","max","pick"})if(Part(k) is Obj part)d[k]=part;
          break;
        }
        case "skillDamage":
          if(!SkillImpact.Elements.Contains(n.Element)||!StrikeNodes.DamageTags.Contains(n.HitTag))Error("element","伤害元素或类型无效。");
          d["mult"]=Value("value",n.Value);d["element"]=n.Element;d["tag"]=n.HitTag;
          if(!string.IsNullOrWhiteSpace(n.Text))d["label"]=n.Text.Trim();
          if(n.Flat!=0)d["flat"]=n.Flat;
          if(n.IgnoreDefense!=0)d["ignoreDefense"]=n.IgnoreDefense;
          if(n.Bonus!=0)d["bonus"]=n.Bonus;
          if(n.IgnoreInfusion)d["ignoreInfusion"]=true;
          if(n.SplitDamage)d["split"]=true;
          if(n.HitWeakPoint)d["weakPoint"]=true;
          if(n.Scaling is "hp" or "def" or "em")d["scaling"]=n.Scaling;
          else if(!string.IsNullOrEmpty(n.Scaling)&&n.Scaling!="atk")Error("scaling","未知的倍率属性。");
          if(n.Arkhe is "pneuma" or "ousia")d["arkhe"]=n.Arkhe;
          else if(!string.IsNullOrEmpty(n.Arkhe))Error("arkhe","未知的始基力。");
          if(n.Deployable)d["deployable"]=true;
          if(!string.IsNullOrEmpty(n.StrikeKind))d["strikeKind"]=n.StrikeKind;
          W("element","tag","flat","ignoreDefense","bonus","ignoreInfusion","strikeKind","split","deployable","weakPoint","arkhe","scaling");if(Part("labels") is Obj labels)d["labels"]=labels;break;
        case "skillAura":
          if(!n.Shared&&!SkillImpact.Elements[..7].Contains(n.Element))Error("element","附着元素无效。");
          if(n.Value<(n.Shared?0:.01)||n.Value>4)Error("units","元素量须大于 0 且不超过 4 U。");
          d["element"]=n.Shared?"damage":n.Element;d["units"]=n.Value;W("units","gadgetUnits");
          if(n.GadgetUnits<0||n.GadgetUnits>4)Error("gadgetUnits","扩散受击体的风元素量须在 0 至 4 U 之间。");
          if(n.GadgetUnits!=0)d["gadgetUnits"]=n.GadgetUnits;
          if(!n.Shared)W("element");
          if(Part("icd") is Obj icd)d["cooldown"]=icd;break;
        case "skillICD":
          if(n.Text=="custom"){
            if(n.Max is <1 or >1000||n.ICD is <0 or >36000)Error("frames","自定义附着间隔无效。");
            d["icd"]="custom";d["group"]=string.IsNullOrWhiteSpace(n.Key)?"node:"+n.Id:"group:"+n.Key.Trim();
            d["frames"]=n.ICD;d["every"]=n.Max;d["timerOnly"]=n.TimerOnly;W("frames","every","timerOnly");
          }else if(n.Text=="pair"){
            int tag=Array.IndexOf(StrikePairs.Tags,StrikePairs.Tag(n)),rule=Array.IndexOf(StrikePairs.Rules,StrikePairs.Rule(n));
            if(tag<0)Error("icdTag","请选择附着标签。");
            if(rule<0)Error("icdGroup","请选择冷却规则。");
            d["icd"]="pair";d["icdTag"]=tag;d["icdGroup"]=rule;W("icdTag","icdGroup");
          }else{
            if(n.Text!="native"||!StrikeNodes.Series.Contains(n.HitTag))Error("icd","请选择一种附着冷却。");
            d["icd"]=n.HitTag;W("icd");
          }
          break;
        case "skillCenter":d["center"]=n.Text;W("center");break;
        case "skillSort":d["order"]=n.Text;W("order");break;
        case "skillLimit":d["limit"]=n.Num;W("limit");break;
        case "skillRotate":{
          var index=Value("index",n.Num);
          if(index["query"]==null&&index["const"] is J raw&&(raw.D()<0||raw.D()>1e9||raw.D()!=Math.Truncate(raw.D())))
            Error("index","轮选序号必须是 0 至 10 亿的整数。");
          d["index"]=index;d["rotate"]=n.Rotate;W("rotate");break;
        }
        case "skillSnapshot":d["snapshot"]=n.Delay;if(n.SkipStats)d["skipStats"]=true;
          if(n.InheritStats)d["inheritStats"]=true;
          if(Part("stored") is Obj panel)d["storedStats"]=panel["source"].Str();
          W("snapshot","skipStats","inheritStats","snapshotElement","snapshotWhen","snapshotScale","snapshotCR","snapshotCD");
          if(d["inputs"]?["snapshotWhen"]!=null&&d["inputs"]?["snapshotElement"]==null)
            Error("snapshotWhen","请先连接「快照时覆盖元素」。");
          break;
        case "skillSweep":
          d["delay"]=n.Delay;
          d["window"]=new Obj{["duration"]=n.Duration,["step"]=n.Num,["lock"]=n.ICD,
            ["cap"]=n.Max,["swept"]=n.Shared,["cast"]=n.PerCast};
          W("delay","windowDuration","windowStep","windowLock","windowCap","windowSweep","windowCast");break;
        case "skillOrbit":
          d["delay"]=n.Delay;
          d["orbit"]=new Obj{["duration"]=n.Duration,["radius"]=n.BoxW,["period"]=n.Num,
            ["phase"]=n.Value,["lock"]=n.ICD,["reverse"]=n.Shared};
          W("delay","orbitRadius","orbitPhase","orbitPeriod","orbitDuration","orbitLock","orbitReverse");break;
        case "skillFlight":
          d["clock"]=n.Text;d["delay"]=n.Delay;if(n.BoundFlight)d["boundFlight"]=true;
          if(n.KeepCallbacks)d["keepCallbacks"]=true;
          W("clock","delay","boundFlight","keepCallbacks");
          if(n.BoundFlight&&n.KeepCallbacks&&d["inputs"]?["boundFlight"]==null&&d["inputs"]?["keepCallbacks"]==null)
            Error("keepCallbacks","随实例取消和退场后继续回调不能同时开启。");
          if(!string.IsNullOrEmpty(n.Key)){
            if(!ActionArguments.ValidKey(n.Key))Error("cfg.key","飞行参数需要有效的排轴参数名。");
            d["travel"]=n.Key;
          }
          break;
        case "skillReaction":d["reaction"]=Value("reaction",n.Num);break;
        case "skillHalt":d["hitlag"]=n.Value;d["factor"]=n.OffsetY;d["defenseHalt"]=n.Shared;if(n.HitWeakPoint)d["headshotOnly"]=true;
          W("hitlag","factor","defenseHalt","headshotOnly");break;
        case "skillBlunt":d["blunt"]=n.Shared;W("blunt");break;
        case "skillPoise":
          d["poise"]=n.Value;d["alternatePoise"]=n.OffsetY;
          if(n.NoImpulse)d["noImpulse"]=true;
          W("poise","alternatePoise","noImpulse");break;
        case "skillLabels":d["role"]=n.Shared?"follow":"main";d["nativeBeam"]=n.PerCast;d["beam"]=n.Beam;if(n.Nightsoul)d["nightsoul"]=true;
          if(n.PlungeImpact)d["plungeImpact"]=true;W("beam","nightsoul","plungeImpact");break;
        default:Error(wire.From.Port,"不支持此类型的攻击参数。");return null;
      }
      foreach(var arg in ParameterFields.For(n)){
        if(arg.Get()<arg.Min||arg.Get()>arg.Max||arg.Integer&&arg.Get()!=Math.Truncate(arg.Get()))
          Error(arg.Id,"「"+arg.Label+"」超出有效范围。");
      }
      return r.Mark(d,n.Id,wire.From.Port);
    }finally{r.StrikePins.Remove((input,port));}
  }

  static J Take(Obj from,string key){
    if(from==null||!from.TryGetPropertyValue(key,out var value))return null;
    from.Remove(key);return value;
  }
  static Obj Strike(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,
    IrResult r,Func<string,Arr> arm){
    void Error(string key,string text,string node=null)=>r.Issues.Add(new("launch.invalid",IssueLevel.Error,text,node??n.Id,key));
    Obj Part(string key)=>StrikePart(n,key,nodes,links,r);
    var p=Part("probe");var h=Part("damage");var aura=Part("aura");
    if(p==null){Error("probe","发射攻击需要连接「判定命中」。");return null;}
    if(h==null&&aura==null){Error("damage","请连接伤害请求或附着请求，至少一项。");return null;}
    var sites=new Obj();
    p.Remove("node");p["version"]=2;
    // Move marked operands into their final IR positions. Each scalar has one
    // source regardless of whether it is a literal or a wire through a group.
    void Merge(Obj part,string name,Obj dst=null,Obj wires=null){
      if(part==null)return;
      dst??=p;wires??=dst;
      void Move(Obj from,Obj to){
        foreach(var k in from.Select(x=>x.Key).Where(x=>x!="node").ToArray()){
          if(to.ContainsKey(k))Error(name,"「"+k+"」被重复设置。");
          sites[k]=r.StrikeSite(part);to[k]=Take(from,k);
        }
      }
      if(Take(part,"inputs") is Obj values){
        wires["inputs"]??=new Obj();Move(values,wires["inputs"].AsObject());
      }
      Move(part,dst);
    }
    foreach(var k in new[]{"center","sort","max"})Merge(Take(p,k) as Obj,k);
    p["center"]??="owner";p["order"]??="native";
    if(p["inputs"]?["center"]==null&&p["center"].Str()=="ownerImpact"&&
       (p["setOnly"]!=null||p["inputs"]?["timing"]==null&&p["timing"].Str()=="lock"))
      Error("center","命中时的前台位置需要空间范围和命中时判定，不能预先锁定目标。",sites["center"].Str());
    if(Take(p,"pick") is Obj rotation){
      var area=p["area"].AsObject();
      area["pick"]=Take(rotation,"rotate")?.GetValue<bool>()==true?"rotate":"all";
      sites["index"]=r.StrikeSite(rotation);p["index"]=Take(rotation,"index");Merge(rotation,"pick",area);
    }
    if(h!=null){
      if(Take(h,"labels") is Obj labels){
        sites["role"]=r.StrikeSite(labels);p["role"]=Take(labels,"role");p["nativeBeam"]=Take(labels,"nativeBeam");Merge(labels,"labels",h);
      }
      p["damage"]=h;
    }
    if(aura!=null){
      if(Take(aura,"cooldown") is Obj cd){
        if(cd["icd"].Str()=="custom"){sites["icd"]=r.StrikeSite(cd);p["icd"]=Take(cd,"icd");Merge(cd,"icd",aura);}
        else Merge(cd,"icd");
      }
      p["aura"]=aura;
      if(h==null&&aura["element"].Str()=="damage")Error("element","默认使用伤害元素时需要连接伤害，纯附着请选择具体元素。",aura["node"].Str());
      if(h!=null&&aura["element"].Str()!="damage"&&aura["inputs"]?["element"]==null&&h["inputs"]?["element"]==null&&
        aura["element"].Str()!=h["element"].Str())Error("aura","伤害与附着必须是相同元素，不同元素请分开发射。");
    }
    p["icd"]??="none";
    foreach(var option in StrikeNodes.Options){
      if(option.Id is "payload" or "attacker" or "finalPulse"){Wired(p,n,nodes,links,r,option.Id);continue;}
      if(Part(option.Id) is not Obj setting)continue;
      if(h==null&&option.Id!="flight"){Error(option.Id,"纯附着不能使用「"+option.Label+"」设置。");continue;}
      if(option.Id=="poise"){h["poise"]=Take(setting,"poise");sites["poise"]=r.StrikeSite(setting);}
      Merge(setting,option.Id);
    }
    if(p["inputs"]?["snapshotElement"]!=null&&aura!=null&&aura["element"].Str()!="damage")
      Error("snapshotElement","快照时覆盖元素要求附着跟随伤害元素。",sites["snapshotElement"].Str());
    p["clock"]??="delay";p["delay"]??=0;
    double? Fixed(string key)=>p["inputs"]?[key] is Obj expr?expr["query"]==null&&expr["const"]!=null?expr["const"].D():null:p[key].D();
    if(p["window"]!=null||p["viewTargets"]!=null){
      var a=p["area"];bool sweep=p["window"]!=null;
      bool FixedField(J o,string k)=>o["inputs"]?[k]==null;
      if(h==null||p["nativeBeam"].Yes()||p["targets"]!=null||p["setOnly"]!=null||p["index"]!=null||p["orbit"]!=null||
        FixedField(p,"center")&&p["center"].Str()!="owner"&&(!sweep||p["center"].Str()!="ownerImpact")||
        FixedField(p,"timing")&&p["timing"].Str()!="impact"||
        FixedField(p,"order")&&p["order"].Str()!="native"||FixedField(p,"limit")&&p["limit"].D()!=0||
        FixedField(a,"limit")&&a["limit"].D()!=0||
        sweep&&(p["viewTargets"]!=null||FixedField(a,"shape")&&a["shape"].Str()!="box"||FixedField(h,"split")&&h["split"].Yes()))
        Error(sweep?"flight":"probe",sweep?"扫动攻击需要前台中心、命中时判定与矩形范围，不能同时指定集合、分摊或限定目标。":"取景名单需要前台中心、命中时判定和默认全部目标。",sites["window"].Str());
    }
    if(p["orbit"]!=null){
      var area=p["area"];
      bool Static(J obj,string key)=>obj["inputs"]?[key]==null;
      if(h==null||p["nativeBeam"]?.GetValue<bool>()==true||p["targets"]!=null||p["setOnly"]!=null||p["index"]!=null||
         Static(p,"center")&&p["center"].Str()!="owner"||Static(p,"timing")&&p["timing"].Str()!="impact"||
         Static(p,"order")&&p["order"].Str()!="native"||Static(p,"limit")&&p["limit"].D()!=0||
         Static(area,"shape")&&area["shape"].Str()!="circle"||Static(area,"limit")&&area["limit"].D()!=0||
         Static(area,"offsetX")&&area["offsetX"].D()!=0||Static(area,"offsetY")&&area["offsetY"].D()!=0)
        Error("flight","环绕攻击需要伤害请求、前台为中心、命中时判定、无偏移圆形和默认选取全部目标。");
    }
    if(p["storedStats"] is J panel){
      if(!r.SavedPanels.Contains(panel.Str()))Error("stored","请从「保存角色面板」的继续出口或「读取对象面板」的成功出口触发本次攻击，周期和延迟任务也可沿用。",sites["storedStats"].Str());
      if(new[]{"inheritStats","skipStats"}.Any(key=>p[key]?.GetValue<bool>()==true&&p["inputs"]?[key]==null))
        Error("stored","已保存面板与跳过面板、继承上次攻击快照不能同时使用。",sites["storedStats"].Str());
    }
    if(p["inheritStats"]?.GetValue<bool>()==true&&p["inputs"]?["inheritStats"]==null){
      if(p["skipStats"]?.GetValue<bool>()==true&&p["inputs"]?["skipStats"]==null)
        Error("inheritStats","不能同时跳过面板和继承快照。",sites["snapshot"].Str());
      if(!r.StrikeScopes.TryPeek(out var prior)||prior.Stage is "then" or "prepare" or "rejected")
        Error("inheritStats","继承快照需要上一次攻击的快照就绪或后续命中出口。",sites["snapshot"].Str());
    }
    if(p["clock"].Str()=="delay"&&p["inputs"]?["clock"]==null&&Fixed("snapshot")>Fixed("delay"))
      Error("snapshot","快照帧不能晚于命中帧。",sites["snapshot"].Str());
    if(p["reaction"] is Obj reaction&&reaction["query"]==null&&reaction["const"] is J raw&&(raw.D()<0||raw.D()>2||raw.D()!=Math.Truncate(raw.D())))
      Error("reaction","反应类型序号须为 0、1 或 2。",sites["reaction"].Str());
    if(sites.Count>0)p["sites"]=sites;
    var action=new Obj{["type"]="launch",["node"]=n.Id,["launch"]=p};
    foreach(var port in StrikeNodes.Outputs.Keys){
      r.StrikeScopes.Push((n.Id,port));
      Arr child;
      try{child=arm(port);}finally{r.StrikeScopes.Pop();}
      if(child.Count==0)continue;
      if(h==null&&port is "prepare" or "before" or "ready" or "submitted" or "contact")Error(port,"单独附着请使用「附着结果」或「全部结算完成」。");
      if(aura==null&&port=="applied")Error(port,"没有附着请求，不能使用「附着结果」。");
      if(port=="then")action["then"]=child;
      else{p["callbacks"]??=new Obj();p["callbacks"][port]=child;}
    }
    return action;
  }

  static bool PerTarget(string stage)=>stage is "before" or "submitted" or "contact" or "applied";
  static void CheckCounter(BlueprintNode n,IrResult r){
    if(!StrikeNodes.Modes.Contains(n.Text)||string.IsNullOrWhiteSpace(n.Key))
      r.Issues.Add(new("strike.counter",IssueLevel.Error,"请填写计数编号并选择作用域。",n.Id,"cfg.key"));
    if(n.Text=="target"&&(!r.StrikeScopes.TryPeek(out var here)||!PerTarget(here.Stage)))
      r.Issues.Add(new("strike.target",IssueLevel.Error,"逐目标计数需要从「逐目标提交后」「命中时」或「附着结果」执行。",n.Id,"cfg.mode"));
  }
  static Obj StrikeValue(BlueprintNode n,string port,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r){
    var key=StrikePart(n,"ref",nodes,links,r)?["source"].Str();
    var stage=r.StrikeScopes.FirstOrDefault(x=>x.Node==key).Stage;
    string error=null;
    if(stage==null)error="请在所引用的发射攻击的执行出口内读取。";
    else if(stage=="rejected"&&port is not ("code" or "stage" or "frame" or "owner" or "cast" or "parent" or "generation"))error="拒绝时尚未发射攻击，请读取拒绝码。";
    else if(n.Type=="skillResultItem"){
      if(stage!="complete")error="按序读取结算需要连接「全部结算完成」。";
    }else if(port is "count" or "applications" or "total"){
      if(stage!="complete")error="汇总数据请从「全部结算完成」读取。";
    }else if(port is "damage" or "critical" or "lost" or "hpKnown" or "absorbed"){
      if(stage!="contact")error="伤害尚未结算，请从「命中时」读取。";
    }else if(n.Type!="skillAttackRead"&&!PerTarget(stage))error="请从逐目标回调读取本次命中。";
    else if(port=="code"&&stage!="rejected")error="拒绝码请从「拒绝」读取。";
    else if(port is "atk" or "hp" or "def" or "em" or "cr" or "cd" or "elementId" or "snapshot" && stage is "prepare" or "then" or "rejected")
      error="发射返回时快照可能尚未采样，请从「快照时」或之后的回调读取。";
    if(error!=null)r.Issues.Add(new("launch.scope",IssueLevel.Error,error,n.Id,port));
    var result=new Obj{["query"]="attack."+port,["key"]=key};
    if(n.Type=="skillResultItem"){
      var index=Expr(n,"index",n.Num,nodes,links,r);
      if(index["query"]==null&&index["const"] is {} idx&&(idx.D()<1||idx.D()>1e6||idx.D()!=Math.Truncate(idx.D())))
        r.Issues.Add(new("launch.index",IssueLevel.Error,"目标序号必须是 1 至 100 万的整数。",n.Id,"index"));
      result["resultIndex"]=index;
    }
    return result;
  }
}
