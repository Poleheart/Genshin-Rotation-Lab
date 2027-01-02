namespace Rotation;

static partial class Handbook {
  static readonly Lazy<Dictionary<string,string[]>> InspectorTips=new(()=>{
    using var src=typeof(Handbook).Assembly.GetManifestResourceStream("Rotation.HandbookTips.json");
    return JsonSerializer.Deserialize<Dictionary<string,string[]>>(src);
  });
  internal static IEnumerable<string> NodeTypes=>Blueprint.Types.Concat(EnemyGraph.Parts.Keys)
    .Concat(["summonGroup","fieldGroup",SocketInterfaces.Inputs,SocketInterfaces.Outputs]).Distinct(StringComparer.Ordinal);
  internal static BlueprintNode Prototype(string type){
    var doc=new BlueprintDoc{Kind=EnemyGraph.Parts.ContainsKey(type)?"enemy":"skill",Name="手册",Id="guide"};
    var n=BlueprintPane.DefaultNode(type,new(),ObjectGroups.Template(type)?"group":null,doc);
    if(type=="formulaGroup")n.Formula=new BlueprintDoc();
    if(type=="createBuff")n.Key="每个节点独立生成";
    if(type=="skillDelay")n.Key="当前节点";
    return n;
  }
  internal static string NodeId(BlueprintNode n)=>n.Rule!=null?"rule/"+n.Rule.Op:"node/"+n.Type;
  static string NodeTitle(BlueprintNode n)=>n.Rule?.Title??(n.Type switch{
    "summonGroup"=>"创建召唤物","fieldGroup"=>"创建领域",_=>Blueprint.Title(n.Type)});
  static string Examples(string t)=>t switch{
    "skillEntry" or "skillVar" or "skillAdd" or "skillSet" or "talent" or "consPick"=>"examples/03F/frost-plan.json",
    "skillRange" or "skillLaunch" or "skillProbe" or "skillDamage" or "skillAura" or "skillRetime"=>"examples/05C1/contact-plan.json",
    "skillCycle" or "skillStopCycle" or "skillCycleRead"=>"examples/05B1/cycle-plan.json",
    "skillZone" or "skillFieldGrant" or "skillMembers" or "fieldGroup"=>"examples/05B1/field-plan.json",
    "skillHost" or "summonGroup" or "skillSlot"=>"examples/05A/summon-plan.json",
    "skillRealm"=>"examples/05A/realms-plan.json",
    "listen" or "publish" or "objects" or "eventData"=>"examples/03F/signal-plan.json",
    "sharedRead" or "sharedWrite" or "createBuff" or "exposeBuff"=>"examples/接口/public-plan.json",
    _=>null
  };
  static string[] SeeNode(string t)=>t switch{
    EnemyActions.Memory=>["doc/敌人行动/14","doc/敌人行动/13","doc/敌人行动/4"],
    EnemyActions.Patrol or EnemyActions.Tempo or EnemyActions.Sense=>["doc/敌人行动/9","doc/敌人行动/4","doc/敌人行动/1"],
    EnemyActions.HitPower or EnemyActions.Impact=>["doc/敌人行动/11","doc/敌人行动/10","doc/敌人行动/4"],
    EnemyActions.Follow=>["doc/敌人行动/8","doc/敌人行动/4","doc/敌人行动/1"],
    _ when EnemyActions.Parts.ContainsKey(t)=>["doc/敌人行动/4","doc/敌人行动/3","doc/敌人行动/1"],
    "sharedRead" or "sharedWrite" or "exposeBuff" or "createBuff" or "bindMod" or "readMod" or "constructMod"=>["faq/slot","faq/mod"],
    "skillCycle" or "skillRetime" or "skillStopCycle" or "skillCycleRead" or "skillHost" or "skillZone" or "summonGroup" or "fieldGroup"=>["faq/time","faq/field"],
    "listen" or "publish" or "eventData" or "objects" or "filterSet" or "sampleObject"=>["faq/source","faq/field"],
    "skillDamage" or "skillAura" or "skillLaunch" or "skillProbe" or "skillSubmit" or "skillRange"=>["faq/hit","faq/noflow"],
    _=>["faq/noflow","keys/editor"]
  };
  static string InputInfo(PortDef port,bool input,ParameterOption setting){
    var type=Blueprint.PortLabel(port.Type);
    if(setting!=null)return type+(setting.Whole?" · 整数":"")+"   "+(setting.Fixed?"编译时读取":"使用时求值");
    if(port.Type==PortType.Exec)return input?"执行流 · 由上游触发":"执行流 · 连接下一步";
    return type+(input?(port.Required?" · 必须提供":" · 按节点设置"):" · 供下游读取");
  }
  static string ParamInfo(ParameterOption q,bool live){
    string value=q.Display??"";
    if(!live&&q.Type==PortType.Text)value=Regex.Replace(value,@"n_[a-f0-9]{16}","〈独立节点编号〉");
    string result=(live?"面板值  ":"初始值  ")+(value.Length==0?"空":value);
    if(q.Type is PortType.Integer or PortType.Number or PortType.Percent && (q.Min> -1e9||q.Max<1e9)){
      string min=q.Min> -1e9?Blueprint.Fmt(q.Min):"";
      string max=q.Max<1e9?Blueprint.Fmt(q.Max):"";
      result+="　"+(min.Length>0&&max.Length>0?min+" 至 "+max:min.Length>0?"至少 "+min:"至多 "+max);
    }
    if(q.Choices!=null)result+="\n"+string.Join("  ·  ",q.Choices.Select((t,i)=>i+" "+t));
    return result;
  }
  internal static GuidePage NodePage(BlueprintNode n,bool live=false,BlueprintDoc doc=null){
    string type=n.Type,caption=NodeTitle(n),legacy=LegacyNodes.Hint(n);
    if(type==SocketInterfaces.Inputs||type==SocketInterfaces.Outputs)caption=Blueprint.Title(type);
    var (ins,outs)=Blueprint.Ports(n);
    var options=ParameterFields.Options(n).DistinctBy(q=>q.Id).ToDictionary(q=>q.Id);
    string req=BehaviorGraph.Requirement(type);
    string category=n.Rule!=null?"战斗规则":EnemyGraph.Parts.ContainsKey(type)?"敌人蓝图":
      SharedNodes.Category(type)??FormulaOps.All.GetValueOrDefault(type)?.Category??(ClockNodes.Boundary(type)?"组接口":
      BuffClosure.Titles.ContainsKey(type)?"修正与 Buff":ObjectNodes.Titles.ContainsKey(type)?"对象与领域":
      ClockNodes.Titles.ContainsKey(type)?"对象与周期":ObjectGroups.Template(type)?"内置节点组":"蓝图");
    string summary=Overview(type,ins,outs,n.Rule?.Op);
    var p=new GuidePage(NodeId(n),caption,n.Rule!=null?"公式":"节点",summary,
      type+" "+category+" "+(legacy!=null?"兼容 旧版 ":"")+req,
      category+(live?"  /  当前选择":"  /  内置定义")){Related=SeeNode(type),Legacy=legacy!=null};
    if(live){
      var scope=doc==null?"":"　当前图「"+doc.Name+"」  v"+doc.Version;
      p.Add("当前节点",n.Name+(n.Muted?"　已禁用":"")+scope+
        "。列出本实例的端口，显示的面板值可能被外部接线覆盖。");
      if(!string.IsNullOrWhiteSpace(n.ParameterHint))
        p.Add("当前图作者填写的参数提示",n.ParameterHint.Length>3000?n.ParameterHint[..3000]+"…":n.ParameterHint);
    }
    if(EnemyActions.Parts.ContainsKey(type)){
      if(type==EnemyActions.Overlay)p.Add("如何应用","放在敌人蓝图顶层，保留一个方案入口。在「怪物工坊」应用到当前对手，再启用固定轴或自主行为。点「怪物 → 移除行动方案」恢复原有招式。");
      p.Add("远近选招练习","打开练习 16，先看 F89 的远距落雷，再看 F199 的近身横扫。在怪物工坊筛选「排轴快照」并打开方案源图，修改感知距离、招式条件或前摇后重新演练。");
      p.Files.Add("examples/交互排轴/16 蓝图远近选招.json");
      if(type is EnemyActions.Patrol or EnemyActions.Tempo or EnemyActions.Sense){
       p.Files.Add("examples/交互排轴/18 冰莲诱敌与范围判定.json");
       p.Add("诱敌练习","练习 18 中利亚姆瞄准冰莲。F79 仍会波及甘雨，横移后 F200 落空。把诱敌距离设为 0 再跑，观察 F179 的瞄准点。");
      }
      if(type is EnemyActions.HitPower or EnemyActions.Impact or EnemyActions.Tempo){
        p.Files.Add("examples/交互排轴/19 以索忒 · 猎杀与生命之契.json");
        p.Add("分段与生命之契","练习 19 的突刺在 F92、F178 和 F240 命中。用「从当前敌人复制行动」取出源图，将第二段倍率改为 0.8，原地等待复测。改动不影响第三段。关闭首段命中才追击时，规避第一段仍有后续判定。");
      }
      if(type is EnemyActions.Follow or EnemyActions.Move or EnemyActions.Schedule){
       p.Files.Add("examples/交互排轴/17 闪避后追雷.json");
       p.Add("衔接练习","练习 17 在 F65 冲刺。F70 规避，F125 接追雷。把冲刺换成等待，再看 F125 的选招。前置招式与衔接招式必须属于同一主体。");
      }
    }
    if(legacy!=null&&legacy!=summary)p.Add("兼容节点",legacy);
    if(type=="buffEnd")p.Add("接线示例","从「创建入口」取出存储值，按变化进度计算后接到此处对应槽位。若未列出效果入口，请先在外层创建 Buff 连接修正定义。");
    if(req!="")p.Add("需要的上下文",req+"。挂载位置必须提供这个上下文。");
    if(type=="listen"||type=="publish"){
      var signal=SharedNodes.Native.GetValueOrDefault(n.Event??"");
      if(signal!=null)p.Add("事件",signal.Name+"　"+signal.Id);
    }
    var listed=new HashSet<string>();
    foreach(bool input in new[]{true,false})foreach(var port in input?ins:outs){
      string prefix=input?"in/":"out/";
      string origin=input?port.Id:ParameterFields.Origin(port.Id);
      ParameterOption setting=origin==null?null:options.GetValueOrDefault(origin);
      if(setting!=null)listed.Add(setting.Id);
      string text=InputInfo(port,input,setting);
      if(setting!=null)text+="\n"+ParamInfo(setting,live);
      else if(MenuCatalog.Find(port.MenuId) is {} menu)text+="\n"+menu.Hint;
      if(PortNote(type,port.Id,input) is {} hint)text+="\n"+hint;
      if(live&&doc!=null&&doc.Links!=null){
        int count=doc.Links.Count(l=>input?l.To.Node==n.Id&&l.To.Port==port.Id:l.From.Node==n.Id&&l.From.Port==port.Id);
        text+=count>0?"\n已连接 "+count+" 处":"\n当前未接线";
      }
      p.Add(port.Label,text,prefix+port.Id,input?"输入":"输出");
    }
    foreach(var q in options.Values.Where(q=>!listed.Contains(q.Id)))
      p.Add(q.Label,Blueprint.PortLabel(q.Type)+(q.Fixed?" · 编译时读取":" · 使用时求值")+"\n"+ParamInfo(q,live),"opt/"+q.Id,"可展开");
    if(options.Count>0)
      p.Add("额外端口","节点属性中的「参数输入与输出」可显示更多端口。连接输入后接线优先。菜单值保留选项所属的类型。");
    if(type=="skillICD"){
      p.Add("命中与附着",AttachmentGuide.Rule+"\n"+AttachmentGuide.Example);
      foreach(var id in new[]{"key","frames","timerOnly","every"})p.Add("自定义冷却 · "+(id switch{
        "key"=>"冷却组","frames"=>"冷却帧","timerOnly"=>"仅按时间冷却",_=>"每几击"}),AttachmentGuide.Help(id),"custom/"+id,"自定义冷却");
    }
    if(type=="skillLaunch"&&StrikeNodes.Current(n)){
      p.Add("攻击附加设置","从空心 ＋ 接入需要的设置，已展开的输入按连线读取。");
      foreach(var port in StrikeNodes.Options.Where(o=>!ins.Any(i=>i.Id==o.Id)))
        p.Add(port.Label,Blueprint.PortLabel(port.Type)+" · 可选输入\n"+PortNote(type,port.Id,true),"opt/"+port.Id,"可展开");
    }
    if(NodeMute.Can(n)){
      var mute=NodeMute.Describe(n,port=>live&&doc!=null?doc.Links.Any(l=>l.To.Node==n.Id&&l.To.Port==port):true);
      p.Add("M 键禁用",live?mute:"输入均有连线时的参考路径　"+mute+"。实际连线会改变直通路径。");
    }
    BlueprintPane.ClockDocumentation(n,x=>p.Add("使用说明",x));
    if(InspectorTips.Value.TryGetValue(type,out var notes))
      foreach(var note in notes)p.Add("使用说明",note);
    if(Examples(type) is string file)p.Files.Add(file);
    return p;
  }
  static IEnumerable<GuidePage> NodeCards(){
    foreach(var type in NodeTypes){
      GuidePage result;
      try{
        result=NodePage(Prototype(type));
        if(ObjectGroups.Template(type))result=result with{
          Id="node/"+type,Title=type=="fieldGroup"?"创建领域":"创建召唤物",
          Keywords=type+" 节点组",Related=SeeNode(type),Files=[Examples(type)],
          Summary="可打开的内置节点组。进入组内可分别修改对象登记和周期的行为。"
        };
      }
      catch(Exception ex){throw new InvalidDataException("无法为 "+type+" 生成节点说明。",ex);}
      yield return result;
    }
    foreach(var (id,label) in FormulaNames.Ops){
      string[] args=FormulaNames.Inputs(id);
      string note=RuleHelp(id,label,args);
      var p=new GuidePage("rule/"+id,label,"公式",note,id+" 战斗规则 直伤","战斗规则  /  公式节点");
      foreach(var field in args)p.Add(field,"根据运算与连接推导单位。在当前节点上按 F1 可读取实际端口。",field,"输入");
      p.Add("查看数据","在战斗规则的命中记录中选择一次命中，检查该步骤的输入、输出和贡献来源。");
      if(id is "port" or "present" or "count")p.Files.Add("examples/03G/zone-plan.json");
      yield return p;
    }
    foreach(var (id,m) in MenuCatalog.All){
      var p=new GuidePage("menu/"+id,m.Name,"菜单","菜单值只有在同一类型内才能直接相连。要比较序号，可使用「序号」输出。",id,"蓝图  /  菜单选项");
      for(int i=0;i<m.Labels.Length;i++)p.Add(m.Labels[i],"序号 "+i+"　固定键 "+m.Keys[i],m.Keys[i],"选项");
      yield return p;
    }
    foreach(var (id,evt) in SharedNodes.Native){
      var p=new GuidePage("event/"+id,evt.Name,"事件","用「当事件发生」选择这项事件，再从输出读取行为来源、实际目标和可用字段。",id,"事件目录  /  版本 "+evt.Version){Related=["faq/source"]};
      p.Add("事件编号",id+"　作用域 "+evt.Scope);
      var events=SharedNodes.Ports(new(){Type="listen",Signal=evt}).Out.ToDictionary(f=>f.Id);
      foreach(var field in evt.Fields){
        var port=events["field."+field.Id];
        p.Add(port.Label,Blueprint.PortLabel(port.Type)+(field.Optional?"　按事件提供":"　事件字段")+"　"+field.Id,field.Id,"输出");
      }
      yield return p;
    }
  }
}
