namespace Rotation;

static class ModifierNodes {
  internal static readonly Dictionary<string,string> Owners=new(){
    ["mount"]="本次挂载",["timer"]="独立计时",["cast"]="本次施放",["attack"]="本次攻击",
    ["hit"]="本次命中",["member"]="领域成员",["buff"]="指定 Buff 实例"
  };
  internal static readonly Dictionary<string,string> Receivers=new(){
    ["self"]="自身",["team"]="队伍全员",["active"]="当前场上角色"
  };
  internal static bool UsesRef(string t)=>t is "readMod" or "revokeMod" or "writeMod";
  internal static bool Handles(string t)=>t=="bindMod"||UsesRef(t);
  internal static string AddSlot(BlueprintNode n,string label=null){
    string id=n.Allowed.Count==0&&!n.FirstSlotRetired?"first":"n_"+Guid.NewGuid().ToString("N")[..12];
    n.Allowed.Add(id);
    if(!string.IsNullOrWhiteSpace(label)&&label is not ("修正定义" or "构造修正"))
      {var names=n.SlotLabels??=new();names[id]=SocketInterfaces.Unique(names.Values,label);}
    return id;
  }
  internal static void Move(BlueprintNode n,string id,int delta){
    int i=n.Allowed.IndexOf(id),to=i+delta;
    if(i<0||to<0||to>=n.Allowed.Count)return;
    (n.Allowed[i],n.Allowed[to])=(n.Allowed[to],n.Allowed[i]);
  }
  internal static BlueprintNode Declaration(BlueprintDoc d,BlueprintNode node){
    var a=PublicEffects.Input(d,node,"target");
    if(a?.Type=="buffQuery")a=PublicEffects.Input(d,a,"target");
    return a?.Type is "bindMod" or "createBuff"?a:null;
  }
  internal static void Validate(BlueprintDoc d,BlueprintNode n,List<Issue> issues){
    void Fail(string message,string port)=>issues.Add(new("modifier.binding",IssueLevel.Error,message,n.Id,port));
    if(n.Type=="bindMod"){
      var ids=BuffClosure.Slots(n).ToArray();
      if(n.ProviderScope&&n.Text is not ("mount" or "timer"))Fail("施加者取值需要挂载或独立计时。","in");
      if(!Owners.ContainsKey(n.Text??"")||!Receivers.ContainsKey(n.Who??""))Fail("请选择有效的来源及接收方式。","in");
      if(n.Allowed==null||ids.Length is <1 or >16||ids.Length!=n.Allowed.Count||ids.Any(v=>v.Contains('.')||v is "in" or "objects" or "target" or "duration" or "bindings"))
        Fail("在末端空心 ＋ 接入 1 到 16 条修正。槽编号须唯一。","in");
      if(n.Text=="timer"&&n.Duration is <0 or >36000)Fail("独立计时需在 0 至 36000 帧之间。","duration");
      foreach(string id in ids)if(PublicEffects.Input(d,n,id) is {Type:"buffEffect" or "ruleEffect"})Fail("独立绑定请使用「构造修正」。旧图可以先预览迁移副本。",id);
      return;
    }
    if(Declaration(d,n) is not {} source)return;
    if(!BuffClosure.Slots(source).Contains(n.Key))Fail("修正槽已失效，请按编号重新选择。","target");
    if(n.Type!="readMod")return;
    if(d.Links.Any(l=>l?.From?.Node==n.Id&&l.From.Port=="left")){
      var state=source.Type=="bindMod"&&source.Text=="buff"?BuffClosure.Declaration(d,source):source;
      if(state==null||state.Type=="bindMod"&&state.Text!="timer"||state.Duration<=0&&!d.Links.Any(l=>l?.To?.Node==state.Id&&l.To.Port==ParameterFields.Input(state,"duration")))
        Fail("所选来源没有有限时钟。可改用已持续帧，或绑定独立计时与有期限的 Buff。","left");
    }
  }
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
    PortDef exec=new("in","执行",PortType.Exec),ok=new("then","成功",PortType.Exec),
      fail=new("fail","失效或拒绝",PortType.Exec),target=new("target","修正绑定",PortType.ModBinding,true);
    if(n.Type=="bindMod"){
      var list=new List<PortDef>{exec};
      if(n.Text=="buff")list.Add(new("target","状态实例",PortType.BuffRef,true));
      list.Add(new("objects","接收集合",PortType.ObjectSet));
      list.AddRange(BuffClosure.Slots(n).Select((id,i)=>new PortDef(id,BuffClosure.SlotName(n,id,i),PortType.ModDefinition,true)));
      return (list.ToArray(),[ok,fail,new("bindings","绑定集合",PortType.ModBinding)]);
    }
    PortDef V(string id,string name,bool flag=false)=>new(id,name,flag?PortType.Boolean:PortType.Number);
    if(n.Type=="readMod")return ([target],[
      V("exists","绑定有效",true),V("canRead","可求当前值",true),V("initial","初始值"),V("stored","存储值"),V("final","当前值"),
      V("count","接收者数"),V("id","绑定编号"),V("owner","提供者"),V("receiver","接收者"),V("source","持有者类型"),
      V("serial","代际"),V("step","结算步骤"),V("side","作用侧"),V("kind","修正类型"),V("unit","单位"),V("attribute","属性"),V("priority","优先级"),
      V("born","绑定帧"),V("sampleFrame","上次取值帧"),V("age","已持续帧"),V("left","剩余帧"),
      V("remaining","剩余次数"),V("available","可用次数"),V("spent","已扣次数"),V("lastHit","上次扣次命中"),V("lastTarget","上次扣次目标"),V("lastFrame","上次扣次帧")
    ]);
    if(n.Type=="writeMod")return ([exec,target,new("value","存储值",PortType.Number,true)],[ok,fail]);
    return ([exec,target],[ok,fail]);
  }
}

sealed partial class BlueprintPane {
  void RemoveModSlot(BlueprintNode n,string slot)=>s.Edit(()=>{
    n.Allowed.Remove(slot);if(slot=="first")n.FirstSlotRetired=true;
    n.SlotLabels?.Remove(slot);
    s.Doc.Links.RemoveAll(l=>l.To.Node==n.Id&&l.To.Port==slot);
  });
  void BindingProps(BlueprintNode n){
    if(n.Type=="bindMod"){
      void ChangeScope(string owner,bool provider){
        var retiring=new HashSet<string>();
        if(owner!="timer")retiring.UnionWith(["duration","hitlag"]);
        if(owner!="buff")retiring.Add("target");
        if(!provider)retiring.UnionWith(["who","tag","extra","hitlag"]);
        var used=s.Doc.Links.Any(l=>l.To.Node==n.Id&&retiring.Contains(l.To.Port))||
          n.ParameterOutputs?.Any(retiring.Contains)==true;
        if(used){
          Tell("新来源不提供当前接线或已公开的参数。请先断开相关接口。",Gold);
          Dispatcher.BeginInvoke(new Action(RefreshProps));
          return;
        }
        s.Edit(()=>{
          n.Text=owner;
          if(provider&&!n.ProviderScope)n.HitTag="";
          n.ProviderScope=provider;
          if(owner is "member" or "attack" or "hit" or "cast")n.Who="self";
        });
      }
      props.Children.Add(Labelled("生效来源",KeyPick(ModifierNodes.Owners.Select(x=>(x.Key,x.Value)),n.Text,
        v=>ChangeScope(v,n.ProviderScope&&v is "timer" or "mount")),76));
      if(n.Text is "mount" or "timer"){
        props.Children.Add(Check("从施加者读取技能数值",n.ProviderScope,v=>ChangeScope(n.Text,v)));
        if(n.ProviderScope)props.Children.Add(Para("按施加者的技能变量和天赋计算。选择实时读取后，仅在结算请求时取值。",Dim));
      }
      if(!n.ProviderScope&&n.Text is "mount" or "timer" or "buff")
        props.Children.Add(Labelled("默认接收",KeyPick(ModifierNodes.Receivers.Select(x=>(x.Key,x.Value)),n.Who,v=>s.Edit(()=>n.Who=v)),76));
      props.Children.Add(Para(n.Text switch{
        "timer"=>"重新执行刷新本计时。0 帧跟随挂载，不可驱散。接收集合优先于默认接收。",
        "attack"=>"接「发射攻击」的发射前或快照时。仅该次攻击的所有命中受益。",
        "hit"=>"接「发射攻击」的逐目标结算前。仅当前目标的这一击受益。",
        "cast"=>"在角色动作中使用。只作用于本次施放及已发射的攻击。",
        "member"=>"接领域的进入或成员遍历出口。默认接收者是当前成员，随成员离开及滞留结束撤销。",
        "buff"=>"接创建或查询返回的实例。随该实例到期、驱散或覆盖一并撤销。",
        _=>"随本次挂载生效。再次执行更新同一接收者的绑定，接收集合优先。"
      },Green));
      if(n.ProviderScope)ParameterRows(n);
      else if(n.Text=="timer"){
        ParameterRows(n);
        props.Children.Add(Check("命中停顿延长",n.Hitlag,v=>s.Edit(()=>n.Hitlag=v)));
      }
      if(!n.ProviderScope)props.Children.Add(Check("额外属性修正",n.Shared,v=>s.Edit(()=>n.Shared=v)));
      var slots=BuffClosure.Slots(n).ToArray();
      props.Children.Add(T($"修正接口  ·  {slots.Length} / 16",Blue,12,true));
      for(int i=0;i<slots.Length;i++){
        string id=slots[i];
        InterfaceRow(BuffClosure.SlotName(n,id,i),label=>(n.SlotLabels??=new())[id]=label,
          i>0?()=>s.Edit(()=>ModifierNodes.Move(n,id,-1)):null,
          i+1<slots.Length?()=>s.Edit(()=>ModifierNodes.Move(n,id,1)):null,()=>RemoveModSlot(n,id));
        var src=PublicEffects.Input(s.Doc,n,id);
        props.Children.Add(T((src?.Type=="constructMod"?ModSignature.Key(src):src?.Name??"未连接")+"  ·  "+id,Dim,11));
      }
      if(slots.Length<16)props.Children.Add(Btn("＋ 添加修正",()=>NewSocket(new(n.Id,SocketInterfaces.More,true),PortType.ModDefinition)));
      return;
    }
    var owner=ModifierNodes.Declaration(s.Doc,n);
    if(owner==null){props.Children.Add(Para("先连接绑定、创建 Buff 或查询 Buff 节点的「绑定集合」。",Gold));return;}
    var ids=BuffClosure.Slots(owner).ToList();
    props.Children.Add(Labelled("修正槽",Pick(ids.Select((id,i)=>BuffClosure.SlotName(owner,id,i)+"  /  "+id).Prepend("未绑定"),
      1+ids.IndexOf(n.Key),i=>s.Edit(()=>n.Key=i==0?"":ids[i-1])),62));
    if(PublicEffects.Input(s.Doc,owner,n.Key) is {Type:"constructMod"} def)
      props.Children.Add(Para(ModSignature.Key(def)+" · "+FormulaNames.Unit(ModSignature.Unit(def))+" · "+ModSignature.Sides.GetValueOrDefault(def.Modifier?.Side??""),Blue));
    ParameterRows(n);
    props.Children.Add(Para(n.Type switch{
      "readMod"=>"接收序号从 1 开始。先判断「绑定有效」和「可求当前值」。上下文缺失时不将 0 当成已求值。",
      "revokeMod"=>"只撤销选中的绑定。保留同一状态的其他槽、期限和定义。",
      _=>"更新这个槽的存储值。初始值和时钟不变。实时表达式继续按其输入取值。"
    },Green));
  }
}
