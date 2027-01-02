namespace Rotation;

// Kind describes the current mounting target and legacy file format. It is
// not a second list of behavior nodes. Only executable dependencies require
// host capabilities. Draft fragments may be moved between targets freely.
static class BehaviorGraph {
  internal static bool Supports(string kind)=>kind is "skill" or "weapon" or "set" or "modifier" or "formula";
  internal static bool RootOnly(string t)=>t is "event" or "listen" or "skillEntry" or "skillVar" or "skillRealm" or "skillPowerRules" or "skillMotion" or "skillReadout" or "stackGroup" or "exposeBuff";
  // Legacy top-level rules keep their serialized form and old replay addresses.
  // All new procedures, including any nested effects, use the common compiler.
  internal static bool ProgramNode(string t)=>!SharedNodes.Operation(t)&&t is not
    ("createBuff" or "writeBuff" or "removeBuff" or "refreshBuff" or "extendBuff" or "equipBranch" or
     "condition" or "addStack" or "resetStacks" or "buff" or "timer" or "cancelTask" or "mount" or "unmount" or "output");
  internal static bool NeedsAction(string t)=>t is
    "skillEntry" or "skillParam" or "skillHeld" or "talent" or "skillMotion" or "skillRealm" or "skillReadRealm"
    or "skillTimeline" or "skillPeriod" or "skillPowerRules" or "skillPhase" or "skillState" or "skillConsume"
    or "skillTransition" or "skillWindow" or "skillCancel" or "skillRelease" or "skillEnd" or "skillCap"
    or "skillTalent";
  internal static string Requirement(string t)=>NeedsAction(t)?"角色动作":t=="pieces"?"套装件数":t=="refine"?"装备精炼":"";
  internal static BlueprintDoc Target(BlueprintDoc source,string kind){
    if(!Supports(source.Kind)||!Supports(kind))throw new Exception("请选择可执行的行为蓝图。");
    var d=Blueprint.CopyGraph(source);
    d.Kind=kind;
    if(kind=="skill")d.Ability??=new();
    if(kind!=source.Kind)d.Gear=null;
    return d;
  }

  internal static void Validate(BlueprintDoc doc,List<Issue> issues,bool equipment){
    if(equipment&&doc.Tracks.Any(t=>!t.Disabled&&t.Events.Count>0))
      issues.Add(new("host.timeline",IssueLevel.Error,"动作时间轴需要角色动作。挂载到装备时，请改用事件、定时或周期。"));
    foreach(var n in doc.Nodes.Concat(doc.Groups.SelectMany(g=>g.Nodes))){
      if(n==null)continue;
      void Error(string message,string port=null)=>issues.Add(new("host.context",IssueLevel.Error,message,n.Id,port));
      if(equipment){
        if(NeedsAction(n.Type)||n.Type=="skillClock"&&n.Text!="frame")
          Error($"「{Blueprint.Title(n.Type)}」需要角色动作。装备可用「当事件发生」监听战技、爆发或命中。");
        else if(n.Type=="skillDelay"&&n.Text=="skill")
          Error("提前触发需要角色技能。请选择独立任务，或用周期依附对象。");
      }else{
        if(n.Type=="pieces" || n.Type=="condition"&&n.Check=="setCount" ||
           n.Type=="createBuff"&&n.SetCount>0 || n.Type=="event"&&n.Event is "equip" or "unequip" or "piecesChanged")
          Error($"「{Blueprint.Title(n.Type)}」当前设置需要装备。角色可用「当事件发生」的战斗开始入口及普通数值输入。");
      }
    }
    if(!equipment)return;
    foreach(var g in doc.Groups){
      var inner=new BlueprintDoc{Kind=doc.Kind,Nodes=g.Nodes,Links=g.Links};
      issues.AddRange(Blueprint.CheckRaw(inner,doc.Groups));
      if(g.Nodes.Count(n=>Blueprint.HasExecIn(n.Type)&&!g.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="in"))!=1)
        issues.Add(new("skill.group",IssueLevel.Error,"节点组需要唯一执行起点。",g.Id));
    }
  }

  internal static void MountVariables(BlueprintDoc doc,Obj spec,IrResult r){
    var vars=new Arr();
    var names=new HashSet<string>();
    foreach(var v in doc.Nodes.Where(n=>n.Type=="skillVar")){
      if(v.PerCast||string.IsNullOrWhiteSpace(v.Key)||!names.Add(v.Key)||v.Max<1||v.Max>100000000||
         v.Value!=Math.Truncate(v.Value)||v.Value<0||v.Value>v.Max)
        r.Issues.Add(new("host.variable",IssueLevel.Error,"挂载变量需要唯一编号、非负整数初值和 1 至 1 亿的上限，不支持每次施放重置。",v.Id));
      else {
        var cell=new Obj{["id"]=v.Key,["initial"]=(int)v.Value,["max"]=v.Max};
        if(v.Real)cell["real"]=true;
        if(v.Shared)cell["team"]=true;
        vars.Add(r.Mark(cell,v.Id));
      }
    }
    if(vars.Count>0)spec["variables"]=vars;
    foreach(var n in doc.Nodes.Concat(doc.Groups.SelectMany(g=>g.Nodes))){
      var key=n.Type switch{
        "skillWrite" or "skillAdd" or "skillSet" or "varGet"=>n.Stack,
        "skillIf" or "skillBranch"=>n.Status,_=>null};
      if(key!=null&&!names.Contains(key))
        r.Issues.Add(new("host.variable",IssueLevel.Error,"请先声明挂载变量「"+key+"」。",n.Id));
    }
  }
}

sealed partial class BlueprintPane {
  void BehaviorTargets(){
    var section=InspectorSection(FocusedInspector?"挂载目标":"行为蓝图  ·  挂载目标",s.Doc.Kind is "formula" or "skill");
    bool skill=s.Doc.Kind=="skill";
    bool registered=s.Doc.Gear!=null;
    section.Children.Add(Wrap(
      Btn(registered?"复制为角色动作":"角色动作",()=>SetBehaviorTarget("skill"),skill,
        "保留当前节点和连线，启用角色动作入口和时间轴"),
      Btn("装备节点组",()=>SetBehaviorTarget("modifier"),!skill&&s.Doc.Kind!="formula",
        "检查装备、圣遗物与节点组所需的执行上下文")));
    Button open=null;
    open=Btn("挂到角色…",async()=>{
      open.IsEnabled=false;
      try{
        var graph=Blueprint.CopyGraph(s.Doc);
        var menu=w.ActorMountMenu(await ActorLibrary.New(),graph,message=>Tell(message,Gold));
        if(open.IsLoaded){menu.PlacementTarget=open;menu.IsOpen=true;}
      }catch(Exception e){Tell(e.Message,Gold);}
      finally{open.IsEnabled=true;}
    },true,"选择新角色或已注册的角色，指定动作、天赋或命之座。保存前可取消。");
    section.Children.Add(open);
    section.Children.Add(Para(registered?"挂到角色或切换目标会创建独立副本，原装备注册与配装保持不变。":
      "选择角色和动作、天赋或命之座，在角色工坊预览后保存。也可在下方注册为装备。"));
  }
  internal void SetBehaviorTarget(string kind){
    if(s.Embedded||s.Fragment||!BehaviorGraph.Supports(s.Doc.Kind))return;
    if(kind=="skill"&&s.Doc.Kind=="skill"||kind=="modifier"&&SocketInterfaces.Gear(s.Doc.Kind))return;
    if(kind!="skill"&&timelineMode)SetTimeline(false);
    if(s.Doc.Gear!=null){
      var copy=BehaviorGraph.Target(s.Doc,kind);
      copy.Id=Blueprint.NewObjectId();copy.Name+=" · 角色动作";
      if(!w.MayReplaceBlueprint(s))return;
      s.LoadTemplate(copy);selected.Clear();Fit();
    }else{
      s.Edit(()=>{s.Doc.Kind=kind;if(kind=="skill")s.Doc.Ability??=new();});
    }
    Tell(kind=="skill"?"已切到角色动作。可在角色工坊中挂载此图。":"已切到装备节点组。可先校验，再注册武器、套装或节点组。");
  }
}

partial class MainWin {
  // Copy into a private package first. Only the actor workshop's Save
  // command can replace a previously registered version.
  internal ContextMenu ActorMountMenu(J fresh,BlueprintDoc source,Action<string> error){
    var menu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
    void Add(J pkg,bool create){
      var actor=pkg["actor"];
      var host=new MenuItem{Header=create?"新建独立角色":actor["name"].Str(),ToolTip=create?"保存后加入角色图鉴":actor["id"].Str()};
      var passive=new MenuItem{Header="天赋与命之座"};
      foreach(string slot in ActorLibrary.MountSlots(pkg)){
        string old=pkg["sources"][slot]?["name"].Str()??"";
        var choice=new MenuItem{Header=ActorLayout.Label(pkg,slot)+(old!=""?"  ·  已挂载":""),ToolTip=old!=""?"将替换 "+old:"打开角色工坊预览，保存后生效"};
        choice.Click+=(_,_)=>{
          try{
            var copy=pkg.Copy();
            ActorLibrary.Attach(copy,slot,source);
            EditActor(this,copy,RefreshActors,slot);
          }catch(Exception e){error(e.Message);}
        };
        (ActorLayout.IsTrait(pkg,slot)?passive:host).Items.Add(choice);
      }
      if(host.Items.Count>0)host.Items.Add(new Separator());
      host.Items.Add(passive);menu.Items.Add(host);
    }
    Add(fresh,true);
    if(actors.Packages.Count>0)menu.Items.Add(new Separator());
    foreach(var pkg in actors.Packages.Values.OrderBy(x=>x["actor"]["name"].Str()))Add(pkg,false);
    return menu;
  }
}
