namespace Rotation;

// Stage 03B: compiles a character skill node graph to the character IR. Exec
// chains become rules; guards become rule conditions, branches execute in order
// at runtime and data nodes become value expressions.
static partial class SkillIr {
  sealed class Path {
    public List<Obj> Conds = new();
    public List<Obj> Actions = new();
    public bool Global, Overdrive;
    public int After, Every;
    public List<int> Intervals;
  }

  public static IrResult Compile(BlueprintDoc doc,AnalysisCache cache=null,bool exposeInputs=false) {
    var source=doc;
    var analysis=new GraphAnalysis(doc,cache:cache);
    bool mutedEntry=NodeMute.HasMutedEntry(doc);
    doc=analysis.Effective;
    var issues=analysis.Issues;
    foreach(var group in doc.Groups.Where(g=>!analysis.Groups.Contains(g.Id))){
      var view=new BlueprintDoc{Kind="skill", Nodes=group.Nodes, Links=group.Links};
      foreach(var issue in Blueprint.CheckRaw(view,doc.Groups))
        issues.Add(issue with {Level=IssueLevel.Warning,Message="未使用的组 · "+issue.Message});
    }
    if(!issues.Any(i=>i.Level==IssueLevel.Error))doc=analysis.Program();
    if(doc.Nodes.Any(StackBindings.Uses))doc=StackBindings.ForEngine(doc);
    var result = new IrResult { Issues = issues, SkillDefinitions=doc.Groups, ExposeInputs=exposeInputs };
    BehaviorGraph.Validate(doc,issues,false);
    StateTracks.Check(doc,issues);
    var ability = doc.Ability ?? new CharacterAbility();
    try { ability.Validate(); }
    catch (Exception e) { issues.Add(new Issue("skill.settings", IssueLevel.Error, e.Message)); }
    if (issues.Any(i => i.Level == IssueLevel.Error)) return result;

    var incoming = doc.Links.GroupBy(l => l.To.Node + "\u0001" + l.To.Port)
      .ToDictionary(g => g.Key, g => g.First());
    var nodes = doc.Nodes.ToDictionary(n => n.Id);
    var vars = doc.Nodes.Where(n => n.Type == "skillVar").ToList();
    var entries = doc.Nodes.Where(n => n.Type is "skillEntry" or "listen").ToList();
    if (!mutedEntry && entries.Count == 0 && !doc.Nodes.Any(n=>n.Type=="event") && !doc.Nodes.Any(n=>n.Type is "skillReadout" or "skillRealm") && !doc.Tracks.Any(t => !t.Disabled && t.Events.Count > 0))
      issues.Add(new Issue("skill.entry", IssueLevel.Error, "请添加技能入口或时间轴事件。"));
    foreach (var v in vars) {
      if (string.IsNullOrWhiteSpace(v.Key)) issues.Add(new Issue("skill.var", IssueLevel.Error, "技能变量缺少编号。", v.Id));
      if((v.Real||v.PerCast)&&v.Key is "decode" or "fagio" or "shots" or "maxBeams" or "casting")
        issues.Add(new("skill.real",IssueLevel.Error,"实数或每次施放变量不能使用内置编号。",v.Id));
      if(v.Real&&(v.Max>100000000||v.Value!=Math.Truncate(v.Value)||Math.Abs(v.Value)>v.Max))
        issues.Add(new("skill.real",IssueLevel.Error,"实数变量初值须为整数，绝对值不超过上限，上限至多一亿。",v.Id));
      if(v.Shared && (v.PerCast||v.Value<0||v.Value>v.Max||v.Max>100000000||v.Value!=Math.Truncate(v.Value)||v.Key is "decode" or "fagio" or "shots" or "maxBeams" or "casting"))
        issues.Add(new Issue("skill.scope",IssueLevel.Error,"共享变量的初值须为 0 至上限间的整数，上限至多一亿。不能每次施放重置或使用内置编号。",v.Id));
      if (v.Max < 1) issues.Add(new Issue("skill.var", IssueLevel.Error, $"变量「{v.Key}」的上限需大于 0。", v.Id));
    }

    var known = new HashSet<string>(vars.Select(v=>v.Key)){"decode","fagio","casting","maxBeams","shots"};
    void CheckVar(string key,string id) {
      if (!known.Contains(key))
        issues.Add(new Issue("skill.variable",IssueLevel.Error,"变量不存在或已改名 "+key,id));
    }
    foreach (var n in doc.Nodes.Concat(doc.Groups.SelectMany(g=>g.Nodes))) {
      if(n.Type=="skillConsume"){
        CheckVar(n.Stack,n.Id);
        if(n.Status!="")CheckVar(n.Status,n.Id);
        if(n.Stack==n.Status||n.Num<1||n.Delay is <0 or >36000)
          issues.Add(new("resource.request",IssueLevel.Error,"请输入正数消耗量，主资源与备用资源必须不同。",n.Id));
      }
      if (n.Type is "skillAdd" or "skillSet" or "skillWrite" or "varGet") CheckVar(n.Stack,n.Id);
      if (n.Type is "skillIf" or "skillBranch") CheckVar(n.Status,n.Id);
      foreach(var key in new[]{n.CondVar,n.CondVar2,n.CondVarB,n.CondVarB2})
        if(!string.IsNullOrWhiteSpace(key))CheckVar(key,n.Id);
      if (n.Type=="skillGroup" && !doc.Groups.Any(g=>g.Id==n.Key))
        issues.Add(new Issue("skill.group",IssueLevel.Error,"节点组引用已失效。",n.Id));
    }
    foreach(var track in doc.Tracks.Where(t=>!t.Disabled && t.Kind is "period" or "heat"))
      foreach(var ev in track.Events.Where(e=>string.IsNullOrEmpty(e.Group) && !string.IsNullOrEmpty(e.Stack)))
        CheckVar(ev.Stack,ev.Id);
    foreach (var group in doc.Groups) {
      var view = new BlueprintDoc { Kind="skill", Nodes=group.Nodes, Links=group.Links };
      issues.AddRange(Blueprint.CheckRaw(view,doc.Groups));
      if(group.Nodes.Count(n=>Blueprint.HasExecIn(n.Type)&&!group.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="in"))!=1)
        issues.Add(new Issue("skill.group",IssueLevel.Error,"节点组需要唯一执行起点。",group.Id));
      foreach(var e in doc.Tracks.SelectMany(t=>t.Events).Where(e=>e.Group==group.Id))
        GroupInterface.Overrides(GroupInterface.Exposed(group.Nodes),e.Overrides,e.Id,issues);
    }
    if (issues.Any(i => i.Level == IssueLevel.Error)) return result;
    var character = new Obj {
      ["firstTick"] = ability.FirstTick,
      ["overdriveFirstTick"] = ability.OverdriveFirstTick,
      ["windup"] = ability.Windup,
      ["beamRate"] = ability.BeamRate,
      ["maxBeams"] = ability.MaxBeams,
      ["maxBeamsC1"] = ability.MaxBeamsC1,
      ["variables"] = new Arr(vars.Select(v => (JsonNode)new Obj {
        ["id"] = v.Key, ["initial"] = (int)Math.Round(v.Value), ["max"] = v.Max
      }).ToArray()),
      ["rules"] = new Arr()
    };
    BlueprintIr.CompileStacks(doc,nodes,incoming,result,character);
    var hooks=new Arr();
    BlueprintIr.CompileHooks(doc,nodes,incoming,result,hooks,false);
    if(hooks.Count>0)character["hooks"]=hooks;
    BindMotion(doc,character,nodes,incoming,result);
    BindRealm(doc,character,nodes,incoming,result);
    var policies=doc.Nodes.Where(n=>n.Type=="skillPowerRules").ToList();
    foreach(var extra in policies.Skip(1))
      issues.Add(new("skill.policy",IssueLevel.Error,"只能定义一组功率过载条件。",extra.Id));
    if(policies.FirstOrDefault() is {} policy){
      foreach(var port in new[]{"enter","leave"})
        character[port]=Expr(policy,port,0,nodes,incoming,result);
    }
    for (int i=0; i<vars.Count; i++)
      {
        result.Mark(character["variables"][i],vars[i].Id);
        if (vars[i].Real) character["variables"][i]["real"] = true;
        if (vars[i].Shared&&!vars[i].Exposed) character["variables"][i]["hidden"] = true;
        if (vars[i].Shared) character["variables"][i]["shared"] = true;
        if (vars[i].PerCast) character["variables"][i]["perCast"] = true;
      }
    var rules = (Arr)character["rules"];
    foreach (var entry in entries) {
      bool lifecycle = entry.Type=="listen"||ActorOps.Events.ContainsKey(entry.Event)&&entry.Event is not ("start" or "global");
      if(entry.Event=="change")CheckVar(entry.Stack,entry.Id);
      if (!lifecycle && entry.Event is not ("start" or "global"))
        issues.Add(new Issue("skill.event", IssueLevel.Error, "无效的技能入口。", entry.Id));
      var paths = new List<Path> { new() { After = Math.Max(0, entry.Num), Global = entry.Event == "global" } };
      Walk(doc, Next(doc, entry, "then"), paths, nodes, incoming, result);
      foreach (var path in paths.Where(p => p.Actions.Count > 0)) {
        var rule = Rule(path);
        if (lifecycle) {
          rule["event"] = entry.Type=="listen"?"listen":entry.Event;
          if(entry.Type=="listen")rule["listen"]=SharedNodes.Listen(entry);
          if(entry.Event=="change")rule["key"]=entry.Stack;
          rule["after"] = 0;
          if (path.Every>0 || path.Intervals!=null)
            issues.Add(new Issue("skill.event",IssueLevel.Error,$"「{ActorOps.Events.GetValueOrDefault(entry.Event)??entry.Name}」不能连接旧「周期」。动作内重复请将技能入口改为「开始」，或使用「创建周期」的「周期触发」出口。",entry.Id));
        }
        rules.Add(result.Mark(rule,entry.Id));
      }
    }
    TimelineIr.Append(doc, character, result);
    SharedNodes.Exports(character,doc,nodes,incoming,result,source);
    BlueprintIr.CheckLiveCycles(character,result);
    CheckAreaContexts(character,result);
    result.Spec = new Obj {
      ["id"] = string.IsNullOrWhiteSpace(doc.Id) ? "bp_skill" : doc.Id,
      ["name"] = doc.Name,
      ["character"] = character
    };
    result.Issues = issues;
    return result;
  }

  internal static Arr Program(BlueprintDoc doc,BlueprintNode node,Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> incoming,IrResult result){
    var path=new Path();
    Walk(doc,node,[path],nodes,incoming,result);
    return Inline(path,result);
  }

  static void Walk(BlueprintDoc doc, BlueprintNode node, List<Path> paths,
    Dictionary<string, BlueprintNode> nodes, Dictionary<string, BlueprintLink> incoming, IrResult result) {
    if (node == null || paths.Count == 0) return;
    if(++result.StepCount>8192){
      if(result.StepCount==8193)result.Issues.Add(new("ir.budget",IssueLevel.Error,"执行路径展开超过 8192 步。",node.Id));
      return;
    }
    Obj Test()=>node.Type is "skillTest" or "skillDecide"
      ? new Obj{["predicate"]=Expr(node,"test",0,nodes,incoming,result)}:Cond(node);
    Obj Driven(Obj action)=>WiredNode(action,node,nodes,incoming,result);
    Arr Arm(string port) {
      var arm = new Path();
      // A later pulse or scheduled task has its own invocation context.
      bool separate=result.StrikeScopes.Count>0 && (node.Type=="timer"||node.Type=="skillAfterHit"&&port=="then"||node.Type=="skillDelay"&&port=="due"||
        node.Type is "skillGate" or "skillSwap" or "skillHost" or "skillCycle" or "skillZone" or "skillSpawn" or "skillField");
      var outer=separate?result.StrikeScopes.ToArray():null;
      if(separate)result.StrikeScopes.Clear();
      try{
        Walk(doc, Next(doc, node, port), [arm], nodes, incoming, result);
        return Inline(arm, result);
      }finally{
        if(separate)for(int i=outer.Length-1;i>=0;i--)result.StrikeScopes.Push(outer[i]);
      }
    }
    switch (node.Type) {
      case "bindMod" or "writeMod" or "revokeMod":
      case "createBuff" or "writeBuff" or "removeBuff" or "refreshBuff" or "extendBuff":
      case "timer" or "mount" or "unmount" or "cancelTask" or "addStack" or "resetStacks" or "condition": {
        foreach(var p in paths){
          Obj effect;
          if(node.Type=="timer"){
            effect=Driven(new Obj{["type"]="schedule",["ref"]=node.Id,["delay"]=Math.Max(0,node.Delay)});
          }else if(BuffClosure.Titles.ContainsKey(node.Type)){
            effect=BlueprintIr.ClosureAction(node,nodes,incoming,result);
            if(SharedNodes.Set(node,"objects",nodes,incoming,result) is Obj recipients)effect["targets"]=recipients;
          }else{
            effect=BlueprintIr.Step(node,nodes,incoming,result);
            if(node.Type=="condition")effect=new Obj{["type"]="guard",["guard"]=effect};
          }
          var op=new Obj{["type"]="effect",["node"]=node.Id,["effect"]=result.Mark(effect,node.Id)};
          if(node.Type=="timer")op["then"]=Arm("then");
          else if(BuffClosure.Titles.ContainsKey(node.Type))op["else"]=Arm("fail");
          p.Actions.Add(result.Mark(op,node.Id));
        }
        if(node.Type!="timer")Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      }
      case "equipBranch":
        foreach(var p in paths)p.Actions.Add(result.Mark(new Obj{["type"]="branch",["node"]=node.Id,
          ["test"]=new Arr(new Obj{["predicate"]=Expr(node,"test",0,nodes,incoming,result)}),
          ["then"]=Arm("then"),["else"]=Arm("else")},node.Id));
        return;
      case "skillSignalOut":
        foreach(var p in paths){
          var body=result.Sockets?.Signal(node.Id);
          if(body==null)continue;
          var items=body.OfType<Obj>().ToList();body.Clear();p.Actions.AddRange(items);
        }
        return;
      case "skillRelocate" or "skillConstruct" or "skillStorePanel" or "skillLoadPanel":
        foreach(var p in paths)p.Actions.Add(result.Mark(LinkedObject(node,nodes,incoming,result,Arm),node.Id));
        return;
      case "skillOrder" or "skillVitality" or "skillBodyAura" or "skillGate" or "skillOpenGate" or "skillSwap" or "skillHost" or "skillZone" or "skillCycle" or "skillEachMember" or "skillStopCycle":
        foreach(var p in paths)p.Actions.Add(result.Mark(ClockAction(node,nodes,incoming,result,Arm),node.Id));
        if(node.Type is not ("skillOrder" or "skillVitality" or "skillBodyAura" or "skillStopCycle" or "skillSwap" or "skillOpenGate"))Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "skillSpawn" or "skillField":
        foreach(var p in paths){
          var action=ObjectAction(node,nodes,incoming,result,Arm);
          p.Actions.Add(result.Mark(action,node.Id));
        }
        Walk(doc, Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "bindFieldModifier" or "skillFieldGrant" or "skillPurge" or "skillMove" or "skillTravel" or "skillPull" or "skillObjects":
        foreach(var p in paths)
          p.Actions.Add(result.Mark(AreaAction(node,nodes,incoming,result,Arm),node.Id));
        if(node.Type=="skillObjects")Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "skillRenew" or "skillDismiss" or "skillRetime":
        foreach(var p in paths)
          p.Actions.Add(result.Mark(ObjectAction(node,nodes,incoming,result,Arm),node.Id));
        return;
      case var shared when SharedNodes.Operation(shared):
        bool branches=shared is "publish" or "sharedWrite" or "startListener" or "stopListener";
        foreach(var p in paths){
          var op=SharedNodes.Command(node,nodes,incoming,result,k=>Expr(node,k,0,nodes,incoming,result));
          if(shared=="forObjects")op["then"]=Arm("each");
          if(branches){op["then"]=Arm("then");op["else"]=Arm("fail");}
          p.Actions.Add(op);
        }
        if(!branches)Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "skillCounterWrite":
        foreach(var p in paths){
          CheckCounter(node,result);
          p.Actions.Add(result.Mark(new Obj{["type"]="strikeWrite",["node"]=node.Id,["op"]=node.Text,["key"]=node.Key,
            ["amount"]=Expr(node,"value",node.Value,nodes,incoming,result)},node.Id));
        }
        Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);return;
      case "skillCaptureStats":{
        var source=StrikePart(node,"hit",nodes,incoming,result)?["source"].Str();
        if(incoming.ContainsKey(node.Id+"\u0001hit")&&(string.IsNullOrEmpty(source)||
            result.StrikeScopes.FirstOrDefault(x=>x.Node==source).Stage!="contact")){
          result.Issues.Add(new("strike.capture",IssueLevel.Error,"已结算命中必须来自对应攻击的「命中时」出口。延迟前请先保存面板。",node.Id,"hit"));
          return;
        }
        result.SavedPanels.Push(node.Id);
        try{
          foreach(var p in paths){
            var capture=new Obj{["type"]="captureStats",["node"]=node.Id,["then"]=Arm("then")};
            if(!string.IsNullOrEmpty(source))capture["op"]=source;
            p.Actions.Add(result.Mark(capture,node.Id));
          }
        }finally{result.SavedPanels.Pop();}
        return;
      }
      case "skillLaunch" when node.AttackVersion==2:
        foreach(var p in paths){
          var shot=Strike(node,nodes,incoming,result,Arm);
          if(shot!=null)p.Actions.Add(result.Mark(shot,node.Id));
        }
        return;
      case "skillLaunch":
        foreach(var p in paths){
          var launch=Launch(node,nodes,incoming,result,Arm("contact"));
          if(launch!=null)p.Actions.Add(result.Mark(launch,node.Id));
        }
        Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);return;
      case var op when ActorOps.Commands.ContainsKey(op):
        foreach(var p in paths){
          var command=ActorOps.Command(node,result,SharedNodes.Set(node,"objects",nodes,incoming,result));
          if(op=="skillHarmony"){
            command["contributors"]=SharedNodes.Set(node,"contributors",nodes,incoming,result);
            if(command["contributors"]==null)result.Issues.Add(new("skill.harmony",IssueLevel.Error,"请选择月笼谐奏的贡献角色。",node.Id,"contributors"));
          }
          var amount=Expr(node,"value",node.Value,nodes,incoming,result);
          if(op=="skillSetNormal"&&amount?["const"] is {} nextStep&&(nextStep.D()<1||nextStep.D()>6||nextStep.D()!=Math.Truncate(nextStep.D())))
            result.Issues.Add(new("attack.index",IssueLevel.Error,"普通攻击段数需要 1 至 6 的整数。",node.Id,"value"));
          if(op is "skillNightLimit" or "skillNightBegin" or "skillNightGive" or "skillNightSpend"&&amount?["const"] is {} ns&&ns.D() is <0 or >100000000)
            result.Issues.Add(new("night.amount",IssueLevel.Error,"夜魂值应为 0 至 100000000 的数值。",node.Id,"value"));
          if(op is "skillStamina" or "skillSpendStamina"&&amount?["const"] is {} points&&points.D() is <0 or >240)
            result.Issues.Add(new("stamina.points",IssueLevel.Error,"体力点数应为 0 至 240。",node.Id,"value"));
          if(op is "skillAddDew" or "skillAddMoonDew" or "skillSetMoonDew" or "skillConsumeDew"&&amount?["const"] is {} dew){
            int cap=op=="skillConsumeDew"?6:3;
            if(dew.D()<0||dew.D()>cap||dew.D()!=Math.Truncate(dew.D()))
              result.Issues.Add(new("dew.amount",IssueLevel.Error,$"数量应为 0 至 {cap} 的整数。",node.Id,"value"));
          }
          if(op is "skillSelfAura" or "skillSelfSwirl" or "skillSelfReact"&&amount?["const"] is {} literal&&literal.D() is <.01 or >4)
            result.Issues.Add(new("aura.units",IssueLevel.Error,"角色附着、自身反应或自身扩散的元素量应为 0.01 至 4 U。",node.Id,"value"));
          var executed=Driven(new Obj{["type"]="command",["node"]=node.Id,["command"]=command,["amount"]=amount});
          if(op is "skillHealScaled" or "skillHealPercent"&&incoming.ContainsKey(node.Id+"\u0001given")){
            executed["inputs"]??=new Obj();
            executed["inputs"]["given"]=Expr(node,"given",0,nodes,incoming,result);
          }
          if(op=="skillSelfReact"){executed["then"]=Arm("then");executed["else"]=Arm("else");}
          p.Actions.Add(result.Mark(executed,node.Id));
        }
        if(op!="skillSelfReact")Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "skillAfterHit":
        foreach(var path in paths){
          var after=Arm("then");
          if(after.Count==0)throw new InvalidOperationException("请连接本击结算后的操作。");
          path.Actions.Add(result.Mark(new Obj{["type"]="afterHit",["node"]=node.Id,["then"]=after,["else"]=Arm("else")},node.Id));
        }
        return;
      case "skillRepeat" or "skillHitFlat" or "skillHitRate" or "skillHitIgnore" or "skillHitTaken" or "skillHitStat" or "skillMitigate" or "skillSurvive" or "skillControlGuard":{
        foreach(var path in paths){
          string kind=node.Type switch{"skillRepeat"=>"repeat","skillHitFlat"=>"hitFlat","skillHitRate"=>"hitRate","skillHitTaken"=>"hitTaken","skillHitIgnore"=>"hitIgnore","skillHitStat"=>"hitStat","skillMitigate"=>"mitigate","skillSurvive"=>"survive",_=>"poise"};
          var step=new Obj{["type"]=kind,["node"]=node.Id};
          if(kind=="poise")step["key"]=SlotOf(node,nodes,incoming,result);
          else{
             bool loop=kind=="repeat";
             step["amount"]=Expr(node,loop?"count":"value",loop?node.Num:node.Value,nodes,incoming,result);
             if(loop)step["then"]=Arm("each");
             if(kind=="hitStat")step["key"]=node.Stat;
             if(kind is "hitFlat" or "hitStat" or "hitRate" or "hitIgnore" or "hitTaken"){step["then"]=Arm("then");step["else"]=Arm("else");}
             if(kind=="survive"){
               WiredNode(step,node,nodes,incoming,result,"capacity","rate","grace");
               if(node.Duration>0)step["value"]=node.Duration;
               if(incoming.ContainsKey(node.Id+"\u0001payer"))step["key"]=SlotOf(node,nodes,incoming,result,"payer");
               step["then"]=Arm("then");step["else"]=Arm("else");
             }
          }
          path.Actions.Add(result.Mark(step,node.Id));
        }
        if(node.Type is not ("skillSurvive" or "skillHitFlat" or "skillHitRate" or "skillHitIgnore" or "skillHitTaken" or "skillHitStat"))Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      }
      case "skillConsume":
        foreach(var p in paths)p.Actions.Add(result.Mark(Driven(new Obj{
          ["type"]="consume",["var"]=node.Stack,["second"]=node.Status,["value"]=node.Num,["delay"]=node.Delay,["node"]=node.Id,
          ["then"]=Arm("then"),["else"]=Arm("else")}),node.Id));
        return;
      case "skillTransition":
        foreach(var p in paths)p.Actions.Add(result.Mark(new Obj{["type"]="transition",["op"]=node.Text,["key"]=node.Key,["node"]=node.Id},node.Id));
        return;
      case "skillSequence":
        foreach(var p in paths){
          var first=Arm("first");
          // A failed guard or claim ends this arm only. Flattening it into the
          // parent action list also cancelled the independent second output.
          // In abilityOverride.actions only a failed effect or a failed
          // input sample can abort a list without invalidating the cast.
          // Other commands keep their original flat IR and source mapping.
          if(first.All(a=>a?["type"].Str()!="effect" && a?["inputs"]==null)){
            p.Actions.AddRange(first.OfType<Obj>().ToArray());
            first.Clear();
          }else if(first.Count>0)p.Actions.Add(result.Mark(new Obj{
            ["type"]="sequence",["node"]=node.Id,["then"]=first},node.Id));
        }
        Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      case "skillDelay": {
        if(node.Text=="independentEnemy"&&(!result.StrikeScopes.TryPeek(out var sourceHit)||!PerTarget(sourceHit.Stage))){
          result.Issues.Add(new("skill.delay.enemy",IssueLevel.Error,"按命中敌人计时需要从逐目标提交、命中时或附着结果触发。",node.Id,"in"));
          return;
        }
        if(node.Num<(node.Text=="recast"?0:1)||node.Num>36000 || !SkillFlow.Scopes.Contains(node.Text) ||
            node.Text is "owner" or "skill" or "ownerCharacter" && string.IsNullOrWhiteSpace(node.Key)){
          result.Issues.Add(new("skill.delay",IssueLevel.Error,"延迟帧应为 1 至 36000，直到重施的战斗帧也允许 0。角色任务需填写任务键并选择有效归属。",node.Id));
          return;
        }
        foreach(var p in paths){
          var due=Arm("due");
          if(due.Count>0){
            var task=new Obj{["type"]="wait",["op"]=node.Text,["var"]=node.Key,["delay"]=node.Num,["then"]=due};
            if(SharedNodes.Set(node,"landing",nodes,incoming,result) is Obj landing)task["targets"]=landing;
            if(node.Text is "recast" or "character" or "independent" or "independentCharacter" or "independentEnemy" or "contact")task["node"]=node.Id;
            p.Actions.Add(result.Mark(Driven(task),node.Id));
          }
          else result.Issues.Add(new("skill.delay.empty",IssueLevel.Warning,"到时执行未接入操作，不会创建任务。",node.Id,"due"));
        }
        Walk(doc,Next(doc,node,"then"),paths,nodes,incoming,result);
        return;
      }
      case "skillIf" or "skillTest" when paths.All(p => p.Actions.Count == 0 && p.Every == 0 && p.Intervals == null): {
        foreach (var p in paths) p.Conds.Add(result.Mark(Test(),node.Id));
        Walk(doc, Next(doc, node, "then"), paths, nodes, incoming, result);
        return;
      }
      case "skillIf":
      case "skillTest":
      case "skillDecide":
      case "skillBranch": {
        foreach (var p in paths)
          p.Actions.Add(result.Mark(new Obj { ["type"]="branch", ["test"]=new Arr(Test()),
            ["node"]=node.Id, ["then"]=Arm("then"), ["else"]=node.Type is "skillBranch" or "skillDecide" ? Arm("else") : new Arr() },node.Id));
        return;
      }
      case "skillPeriod": {
        var intervals = ParseIntervals(node.Text);
        if (!string.IsNullOrWhiteSpace(node.Text) && node.Text.Split(',').Any(x=>!int.TryParse(x,out var d)||d<1))
          result.Issues.Add(new Issue("skill.interval",IssueLevel.Error,"周期序列只能包含正整数。",node.Id));
        foreach (var p in paths) {
          p.Every = Math.Max(0, node.Num);
          p.Intervals = intervals;
          p.Overdrive = node.Overdrive;
        }
        Walk(doc, Next(doc, node, "then"), paths, nodes, incoming, result);
        return;
      }
      case "skillWrite":
      case "skillEnd":
      case "skillAdd":
      case "skillSet":
      case "skillState":
      case "skillHit":
      case "skillSubmit":
      case "skillWindow":
      case "skillCancel":
      case "skillCap":
      case "skillRelease":
      case "skillTimeline": {
        var action = Action(node, nodes, incoming, result);
        if (action != null) {
          Driven(action);
          if (doc.Kind=="eventGroup" || node.Type=="skillTimeline") action["node"]=node.Id;
          foreach (var p in paths) p.Actions.Add(result.Mark(action,node.Id));
        }
        Walk(doc, Next(doc, node, "then"), paths, nodes, incoming, result);
        return;
      }
      case "skillGroup": {
        var group = doc.Groups.FirstOrDefault(g => g.Id == node.Key);
        if (group == null) {
          result.Issues.Add(new Issue("skill.group", IssueLevel.Error, "引用的节点组不存在。", node.Id));
          return;
        }
        var start = group.Nodes.FirstOrDefault(n => Blueprint.HasExecIn(n.Type) &&
          !group.Links.Any(l => l.To.Node == n.Id && l.To.Port == "in"));
        if (start == null) {
          result.Issues.Add(new Issue("skill.group", IssueLevel.Error, "节点组没有可执行的起点。", node.Id));
          return;
        }
        if(++result.ExpandedGroups>1024){
          result.Issues.Add(new("group.limit",IssueLevel.Error,"展开的执行组数量超过上限。",node.Id));return;
        }
        var view = new BlueprintDoc { Kind=doc.Kind,Groups=doc.Groups,Nodes = group.Nodes, Links = group.Links };
        var groupNodes = group.Nodes.ToDictionary(n => n.Id);
        var groupIncoming = group.Links.GroupBy(l => l.To.Node + "\u0001" + l.To.Port)
          .ToDictionary(g => g.Key, g => g.First());
        InCall(node,group,nodes,incoming,result,Arm,()=>{
          Walk(view, start, paths, groupNodes, groupIncoming, result);return true;
        });
        Walk(doc, Next(doc, node, "then"), paths, nodes, incoming, result);
        return;
      }
      default:
        result.Issues.Add(new Issue("skill.node", IssueLevel.Error,
          $"「{Blueprint.Title(node.Type)}」不能放在技能执行链里。", node.Id));
        return;
    }
  }

  static Obj Rule(Path p) {
    var rule = new Obj();
    if (p.Global) rule["global"] = true;
    if (p.Overdrive) rule["overdrive"] = true;
    if (p.Intervals is { Count: > 0 })
      rule["intervals"] = new Arr(p.Intervals.Select(i => (JsonNode)JsonValue.Create(i)).ToArray());
    else if (p.Every > 0) rule["every"] = p.Every;
    rule["after"] = p.After;
    if (p.Conds.Count > 0) rule["while"] = new Arr(p.Conds.ToArray());
    rule["do"] = new Arr(p.Actions.ToArray());
    return rule;
  }

  static Obj Cond(BlueprintNode node) {
    var cond = new Obj { ["var"] = node.Status };
    int value = node.Num;
    switch (node.Check) {
      case "lt": cond["below"] = value; break;
      case "eq": cond["eq"] = value; break;
      default: cond["atLeast"] = value; break;
    }
    return cond;
  }

  static Arr Inline(Path path, IrResult result) {
    if (path.Every != 0 || path.Intervals != null)
      result.Issues.Add(new Issue("skill.period",IssueLevel.Error,"请在分支之前或时间轴事件上设置重复周期。"));
    var body = new Arr(path.Actions.ToArray());
    if (path.Conds.Count==0) return body;
    return new Arr(new Obj { ["type"]="branch", ["test"]=new Arr(path.Conds.ToArray()), ["then"]=body });
  }

  static List<int> ParseIntervals(string text) {
    if (string.IsNullOrWhiteSpace(text)) return null;
    var list = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(t => int.TryParse(t, out var n) ? n : 0).Where(n => n > 0).ToList();
    return list.Count > 0 ? list : null;
  }

  static Obj Action(BlueprintNode node, Dictionary<string, BlueprintNode> nodes,
    Dictionary<string, BlueprintLink> incoming, IrResult result) {
    var when = When(node);
    switch (node.Type) {
      case "skillWrite":
        return new Obj{["type"]="write",["var"]=node.Stack,["amount"]=Expr(node,"value",0,nodes,incoming,result)};
      case "skillEnd":return new Obj{["type"]="exit"};
      case "skillAdd":
        return WithWhen(new Obj {
          ["type"] = "add", ["var"] = node.Stack,
          ["amount"] = Expr(node, "value", node.Value, nodes, incoming, result)
        }, when);
      case "skillSet":
        return WithWhen(new Obj { ["type"] = "set", ["var"] = node.Stack, ["value"] = (int)Math.Round(node.Value) }, when);
      case "skillState":
        return WithWhen(new Obj { ["type"] = "state", ["state"] = node.Num }, when);
      case "skillSubmit":return Submit(node,nodes,incoming,result);
      case "skillWindow":
        if(!SkillImpact.Windows.Contains(node.Text)||node.Duration is <1 or >36000)
          result.Issues.Add(new("skill.window",IssueLevel.Error,"窗口类型无效或持续帧超出范围。",node.Id));
        return new Obj{["type"]="window",["op"]=node.Text,["value"]=node.Duration};
      case "skillCancel":return new Obj{["type"]="tryCancel"};
      case "skillHit":
        return WithWhen(new Obj {
          ["type"] = "hit",
          ["hit"] = new Obj {
            ["mult"] = Expr(node, "value", node.Value, nodes, incoming, result),
            ["element"] = string.IsNullOrWhiteSpace(node.Element) ? "cryo" : node.Element,
            ["tag"] = string.IsNullOrWhiteSpace(node.HitTag) ? "charge" : node.HitTag,
            ["beam"] = node.Beam,
            ["boxW"] = node.BoxW, ["boxL"] = node.BoxL, ["offsetY"] = node.OffsetY
          }
        }, when);
      case "skillCap":
        return WithWhen(new Obj { ["type"] = "finishCap", ["delay"] = Math.Max(0, node.Num) }, when);
      case "skillTimeline":
        return WithWhen(new Obj {
          ["type"] = "timeline",
          ["op"] = string.IsNullOrWhiteSpace(node.Text) ? "pause" : node.Text,
          ["value"] = (int)Math.Round(node.Value)
        }, when);
      case "skillRelease":
        return WithWhen(new Obj { ["type"] = "release", ["delay"] = Math.Max(0, node.Num) }, when);
    }
    return null;
  }

  static Obj WithWhen(Obj action, Arr when) {
    if (when != null && when.Count > 0) action["when"] = when;
    return action;
  }

  static Arr When(BlueprintNode node) {
    var list = new Arr();
    void Add(string name, string op, int value, string other) {
      if (string.IsNullOrWhiteSpace(name)) return;
      var cond = new Obj { ["var"] = name };
      if (!string.IsNullOrWhiteSpace(other)) cond["atLeastVar"] = other;
      else if (op == "lt") cond["below"] = value;
      else cond["atLeast"] = value;
      list.Add(cond);
    }
    Add(node.CondVar, node.CondOp, node.CondValue, node.CondVarB);
    Add(node.CondVar2, node.CondOp2, node.CondValue2, node.CondVarB2);
    return list;
  }

  internal static JsonNode Expr(BlueprintNode node, string port, double fallback,
    Dictionary<string, BlueprintNode> nodes, Dictionary<string, BlueprintLink> incoming, IrResult result, int depth = 0) {
    if(depth>24){
      result.Issues.Add(new("skill.expr",IssueLevel.Error,"数值计算嵌套超过 24 层。",node.Id,port));
      return 0;
    }
    // Track one expansion through group calls and argument boundaries. A
    // narrow chain is cheap, whereas even a few layers of fan-out may not be.
    if(result.ExpressionCalls==0)result.ExpressionTerms=0;
    if(++result.ProgramTerms>65536||++result.ExpressionTerms>4096){
      if(result.ProgramTerms==65537||result.ExpressionTerms==4097)
        result.Issues.Add(new("skill.expr.limit",IssueLevel.Error,result.ProgramTerms>65536?
          "当前源图数值展开超过 65,536 项。":"单个输入数值展开超过 4,096 项。",node.Id,port));
      return 0;
    }
    result.ExpressionCalls++;
    try{return Resolve();}
    finally{result.ExpressionCalls--;}
    JsonNode Resolve(){
      if (!incoming.TryGetValue(node.Id + "\u0001" + port, out var link)) return new Obj { ["const"] = fallback };
      if (!nodes.TryGetValue(link.From.Node, out var source)) return new Obj { ["const"] = fallback };
      if(source.Type=="input"&&source.Exposed&&result.Argument!=null)
        return result.Argument(source);
      return result.Mark(Build(source,link),source.Id,link.From.Port);
    }
    JsonNode Build(BlueprintNode source,BlueprintLink link){
      JsonNode Read(string key)=>Expr(source,key,0,nodes,incoming,result,depth+1);
      if(MenuCatalog.IsNode(source.Type))return MenuCatalog.Emit(source,incoming,Read);
      if(SharedNodes.Titles.ContainsKey(source.Type))return SharedNodes.Value(source,link.From.Port,nodes,incoming,result,Read);
      if(source.Type=="skillGroup")return ReturnValue(source,link.From.Port,nodes,incoming,result,depth);
      if(source.Type=="formulaGroup")
        return FormulaOps.Compile(source,id=>incoming.ContainsKey(source.Id+"\u0001arg."+id)?Read("arg."+id):null,result,link.From.Port);
      if(FormulaOps.All.ContainsKey(source.Type))return FormulaOps.Emit(source.Type,Read);
      switch (source.Type) {
        case "input" or "constant":
          if (source.Unit == "text") {
            result.Issues.Add(new Issue("skill.expr", IssueLevel.Error, "文本输入不能作为数值使用。", source.Id));
            return 0;
          }
          return result.InputValue(source,source.Id,source.Name,source.Value);
        case "add":
          return new Obj { ["add"] = new Arr(
            Expr(source, "a", 0, nodes, incoming, result, depth + 1),
            Expr(source, "b", 0, nodes, incoming, result, depth + 1)) };
        case "multiply":
          return new Obj { ["mul"] = new Arr(
            Expr(source, "a", 0, nodes, incoming, result, depth + 1),
            Expr(source, "b", 0, nodes, incoming, result, depth + 1)) };
        case "curve":return new Obj{["curve"]=new Arr(source.Table.Select(v=>(JsonNode)JsonValue.Create(v)).ToArray()),["sample"]=Read("value")};
        case "capture":return new Obj{["local"]="arg."+source.Id};
        case "buffContext":
          return link.From.Port=="frame"?new Obj{["frame"]=true}:new Obj{["local"]=link.From.Port};
        case "readMod":return new Obj{["readMod"]=BlueprintIr.ModReference(source,link.From.Port,nodes,incoming,result,depth)};
        case "readBuff" or "buffQuery":{
          var lookup=BlueprintIr.Selector(source,nodes,incoming,result);
          string field=link.From.Port;
          lookup["field"]=field is "initial" or "stored" or "final" or "remaining" or "available" or "spent" or "lastHit" or "lastFrame" or "lastTarget"?field+"."+source.Key:field;
          return new Obj{["lookup"]=lookup};
        }
        case "frame":return new Obj{["frame"]=true};
        case "pending":return new Obj{["pending"]=incoming[source.Id+"\u0001target"].From.Node};
        case "pieces":return new Obj{["pieces"]=true};
        case "mounted":return new Obj{["mounted"]="ref-"+incoming[source.Id+"\u0001target"].From.Node};
        case "refine":
          if(incoming.ContainsKey(source.Id+"\u0001bonus"))
            return new Obj{["add"]=new Arr(new Obj{["refinePlus"]=0},Read("bonus"))};
          return new Obj { ["refinePlus"] = Math.Max(0, source.Num) };
        case "stackCount":
          return result.GearParameters ? new Obj { ["stack"] = source.Stack } : new Obj {["query"]="layer",["key"]=source.Stack};
        case "stackGroup":
          return result.GearParameters ? new Obj { ["stack"] = source.Key } : new Obj {["query"]="layer",["key"]=source.Key};
        case "skillRead":
          if(!ActorOps.Queries.ContainsKey(source.Text)&&!source.Text.StartsWith("aura.")&&!(source.Text.StartsWith("selfAura.")&&ActorOps.SelfElements.ContainsKey(source.Text[9..])))result.Issues.Add(new("actor.read",IssueLevel.Error,"读取类型无效。",source.Id));
          if(source.Text=="worldStatus"){
            if(string.IsNullOrWhiteSpace(source.Key)||source.Key.IndexOfAny(['\r','\n'])>=0)
              result.Issues.Add(new("actor.world",IssueLevel.Error,"请输入全场状态的单行名称。",source.Id));
            return new Obj{["query"]="actor",["key"]="worldStatus."+source.Key};
          }
          if(source.Text=="hasInfusion"){
            if(string.IsNullOrWhiteSpace(source.Key)||source.Key.IndexOfAny(['\r','\n'])>=0)
              result.Issues.Add(new("actor.infusion",IssueLevel.Error,"请输入自己的单行附魔键。",source.Id));
            return new Obj{["query"]="actor",["key"]=source.Text+"."+source.Key};
          }
          if(source.Text is "shieldHP" or "shieldLeft"){
            if(string.IsNullOrWhiteSpace(source.Key)||source.Key.IndexOfAny(['\r','\n'])>=0)
              result.Issues.Add(new("actor.shield",IssueLevel.Error,"请输入自己的单行护盾名。",source.Id));
            return new Obj{["query"]="actor",["key"]=source.Text+"."+source.Key};
          }
          if(source.Text is "startArg" or "hasStartArg"){
            if(!ActionArguments.ValidKey(source.Key??""))
              result.Issues.Add(new("actor.startArg",IssueLevel.Error,"请填写有效的角色初始参数名。",source.Id));
            return new Obj{["query"]="actor",["key"]=source.Text+"."+source.Key};
          }
          if(source.Text is "priorAction" or "priorArg"){
            if(source.Text=="priorAction"?!ActorOps.ActionNames.ContainsKey(source.Key??""):!ActionArguments.ValidKey(source.Key??""))
              result.Issues.Add(new("actor.prior",IssueLevel.Error,"请选择上一动作或填写有效的动作参数名。",source.Id));
            return new Obj{["query"]="actor",["key"]=source.Text+"."+source.Key};
          }
          return source.Text is "status" or "hasStatus"?new Obj{["query"]=source.Text,["key"]=source.Key}:new Obj{["query"]="actor",["key"]=source.Text};
        case var read when StrikeNodes.Reader(read):return StrikeValue(source,link.From.Port,nodes,incoming,result);
        case "skillCounterRead":
          CheckCounter(source,result);
          return new Obj{["query"]="attack."+(source.Text=="target"?"byTarget":source.Text=="cast"?"byCast":"cursor"),["objectKind"]=source.Key};
        case "skillSurvive":return new Obj{["source"]=new Obj{["op"]="event",["field"]="field.absorbed"}};
        case "skillRepeat":return new Obj{["source"]=new Obj{["op"]="loopIndex",["ref"]=source.Id}};
        case "skillSwap":return new Obj{["source"]=new Obj{["op"]="event",["field"]=link.From.Port,["ref"]=source.Id}};
        case "skillGate":return new Obj{["source"]=new Obj{["op"]="entryRef",["ref"]=SlotOf(source,nodes,incoming,result)}};
        case var kind when kind=="skillCycle"||ClockNodes.ReadKinds.ContainsKey(kind):
          return new Obj{["query"]="object."+link.From.Port,["key"]=SlotOf(source,nodes,incoming,result),
            ["objectKind"]=kind=="skillCycle"?"cycle":ClockNodes.ReadKinds[kind]};
        case "skillObject":return new Obj{["query"]="object."+link.From.Port,["key"]=SlotOf(source,nodes,incoming,result)};
        case "skillParam" or "skillClock":{
          string query=source.Type=="skillParam"?"param":source.Text;
          var read=new Obj{["query"]=query,["key"]=source.Key,["const"]=source.Value};
          if(query=="param")result.RecordParameter(source);
          return read;
        }
        case "skillCons": return new Obj{["query"]="cons"};
        case "skillActive": return new Obj{["query"]="active"};
        case "skillHeld": return new Obj{["query"]="held"};
        case "varGet":
          return result.GearParameters ? new Obj { ["query"]="variable",["key"]=source.Stack } : new Obj { ["stack"] = source.Stack };
        case "talent": {
          var expr=new Obj { ["talent"] = new Arr(source.Table.Select(v => (JsonNode)JsonValue.Create(v)).ToArray()) };
          if(source.Table.Count is <1 or >64||source.Table.Any(x=>!double.IsFinite(x)))
            result.Issues.Add(new("talent.table",IssueLevel.Error,"倍率表需有 1 至 64 个有效数值。",source.Id));
          if(incoming.ContainsKey(source.Id+"\u0001level")){
            expr["sample"]=Read("level");
            if(expr["sample"]?["query"]==null&&expr["sample"]?["const"] is {} rank&&(rank.D() is <1 or >64||rank.D()!=Math.Truncate(rank.D())))
              result.Issues.Add(new("talent.level",IssueLevel.Error,"天赋等级须为 1 至 64 的整数。",source.Id,"level"));
          }
          return expr;
        }
        case "consPick":
          return new Obj {
            ["ifConsAtLeast"] = Math.Max(0, source.Num),
            ["then"] = Expr(source, "then", 0, nodes, incoming, result, depth + 1),
            ["else"] = Expr(source, "else", 0, nodes, incoming, result, depth + 1)
          };
        case "activePick":
          return new Obj {
            ["ifActive"] = Expr(source, "then", 0, nodes, incoming, result, depth + 1),
            ["ifOffField"] = Expr(source, "off", 0, nodes, incoming, result, depth + 1)
          };
        default:
          result.Issues.Add(new Issue("skill.expr", IssueLevel.Error,
            $"「{Blueprint.Title(source.Type)}」不能作为数值来源。", source.Id));
          return 0;
      }
    }
  }


  // Actions of a reusable group, with its guards attached as action conditions.
  // Used by timeline events that call a node group when they fire.
  public static Arr GroupActions(BlueprintDoc doc, TimelineEvent e, IrResult result) {
    string groupId=e.Group;
    var issues=result.Issues;
    var actions = new Arr();
    var group = doc.Groups.FirstOrDefault(g => g.Id == groupId);
    if (group == null) {
      issues.Add(new Issue("skill.group", IssueLevel.Error, "事件引用的节点组不存在。"));
      return actions;
    }
    var view = new BlueprintDoc { Kind="eventGroup", Groups=doc.Groups, Nodes = group.Nodes, Links = group.Links };
    var nodes = group.Nodes.ToDictionary(n => n.Id);
    var incoming = group.Links.GroupBy(l => l.To.Node + "\u0001" + l.To.Port)
      .ToDictionary(g => g.Key, g => g.First());
    var start = group.Nodes.FirstOrDefault(n => Blueprint.HasExecIn(n.Type) &&
      !group.Links.Any(l => l.To.Node == n.Id && l.To.Port == "in"));
    if (start == null) {
      issues.Add(new Issue("skill.group", IssueLevel.Error, "节点组没有可执行的起点。"));
      return actions;
    }
    var paths = new List<Path> { new() };
    result.Group=group.Id;
    result.Argument=p=>{
      var v=e.Overrides.GetValueOrDefault(p.Id,p.Value);
      return result.Mark(new Obj{["const"]=p.Unit=="percent"?v/100:v},p.Id,"value");
    };
    Walk(view, start, paths, nodes, incoming, result);
    result.Group=null;result.Argument=null;
    return Inline(paths.Single(),result);
  }
  static BlueprintNode Next(BlueprintDoc doc, BlueprintNode node, string port) {
    var link = doc.Links.FirstOrDefault(l => l.From.Node == node.Id && l.From.Port == port);
    return link == null ? null : doc.Nodes.FirstOrDefault(n => n.Id == link.To.Node);
  }
}
