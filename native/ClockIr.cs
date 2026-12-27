namespace Rotation;

// Resolve sockets where the wire was authored. A group can be reused many
// times, including from other groups. No defaults are copied into the definition.
sealed class CallSockets {
  internal string Id;
  internal Func<string,string> Slot;
  internal Func<string,Obj> Set,Area,Strike,Modifier;
  internal Func<string,Arr> Signal;
}
sealed partial class IrResult {
  internal CallSockets Sockets;
  internal HashSet<(BlueprintNode,string)> ResolvingSlots=[];
}

static partial class SkillIr {
  static T InCall<T>(BlueprintNode call,BlueprintGroup group,Dictionary<string,BlueprintNode> nodes,
     Dictionary<string,BlueprintLink> links,IrResult r,Func<string,Arr> emit,Func<T> body,int depth=0){
    var parent=(r.Call,r.Group,r.Argument,r.Sockets);
    V Outer<V>(Func<V> read){
      var here=(r.Call,r.Group,r.Argument,r.Sockets);
      (r.Call,r.Group,r.Argument,r.Sockets)=parent;
      try{return read();}finally{(r.Call,r.Group,r.Argument,r.Sockets)=here;}
    }
    string id=(parent.Sockets?.Id??r.Event??"")+"/"+call.Id;
    r.Call??=call.Id;r.Group=group.Id;
    r.Argument=p=>Outer(()=>{
      double value=call.Overrides.GetValueOrDefault(p.Id,p.Value);
      string port="arg."+p.Id;
      var argument=Expr(call,port,p.Unit=="percent"?value/100:value,nodes,links,r,depth+1);
      // An unconnected call input owns its default and per-call override.
      // A linked input retains the source already recorded by Expr.
      return links.ContainsKey(call.Id+"\u0001"+port)?argument:r.Mark(argument,call.Id,port);
    });
    r.Sockets=new(){
      Id=id,
      Slot=k=>Outer(()=>SlotOf(call,nodes,links,r,"socket."+k,LocalSlot(id,k))),
      Modifier=k=>Outer(()=>ModifierAt(call,"socket."+k,nodes,links,r)),
      Set=k=>Outer(()=>SharedNodes.Set(call,"socket."+k,nodes,links,r)),
      Area=k=>Outer(()=>AreaAt(call,"socket."+k,nodes,links,r)),
      Strike=k=>Outer(()=>StrikePart(call,"socket."+k,nodes,links,r)),
      Signal=k=>Outer(()=>emit?.Invoke("socket."+k))
    };
    try{return body();}finally{(r.Call,r.Group,r.Argument,r.Sockets)=parent;}
  }
  internal static string LocalSlot(string path,string node)=>"local_"+Convert.ToHexString(
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path+"/"+node)))[..24];
  internal static string SlotOf(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,
    IrResult r,string port="slot",string fallback=null){
    if(r.ResolvingSlots.Count>=64||!r.ResolvingSlots.Add((n,port))){
      r.Issues.Add(new("object.cycle",IssueLevel.Error,"对象槽存在循环引用或引用链过深。",n.Id,port));return "";
    }
    try{
      string key=null;
      if(!links.TryGetValue(n.Id+"\u0001"+port,out var edge)||!nodes.TryGetValue(edge.From.Node,out var slot)){
        if(fallback!=null)return fallback;
        if(port=="slot"&&ClockNodes.Host(n.Type))return LocalSlot(r.Sockets?.Id??r.Event??"",n.Id);
      }else if(slot.Type=="skillSlot"){
        if(!ObjectNodes.Valid(slot.Key)||slot.Key=="@each"||slot.Key.StartsWith(ObjectNodes.ItemScope,StringComparison.Ordinal))
          r.Issues.Add(new("object.key",IssueLevel.Error,"请填写对象槽编号，不能用 @each 或 @item/ 开头的保留编号。",slot.Id,"slot"));
        return ObjectNodes.SlotKey(slot);
      }else if(slot.Type=="skillObjects")key="@each";
      else if(slot.Type=="skillSlotIn")key=r.Sockets?.Slot(slot.Id)??LocalSlot(r.Event??r.Group,slot.Id);
      else if(ClockNodes.Host(slot.Type)&&edge.From.Port=="ref")key=SlotOf(slot,nodes,links,r);
      else if(slot.Type=="skillGroup"){
        var group=r.SkillDefinitions.FirstOrDefault(g=>g.Id==slot.Key);
        var output=group?.Nodes.FirstOrDefault(x=>x.Type=="skillSlotOut"&&ClockNodes.Port(x)==edge.From.Port);
        if(output!=null)key=InCall(slot,group,nodes,links,r,null,()=>SlotOf(output,group.Nodes.ToDictionary(x=>x.Id),
          group.Links.GroupBy(l=>l.To.Node+"\u0001"+l.To.Port).ToDictionary(g=>g.Key,g=>g.First()),r));
      }
      if(key==null){r.Issues.Add(new("object.link",IssueLevel.Error,"请将「对象槽」连接到此处。",n.Id,port));return "";}
      if(key=="@each"&&port=="slot"&&(ClockNodes.Host(n.Type)||n.Type is "skillSpawn" or "skillRealm" or "skillField"))
        r.Issues.Add(new("object.slot",IssueLevel.Error,"创建对象需要固定的对象槽，不能使用遍历中的临时引用。",n.Id,port));
      return key;
    }finally{r.ResolvingSlots.Remove((n,port));}
  }
  static Obj LinkedObject(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,
    IrResult r,Func<string,Arr> arm){
    var mode=n.Type switch{"skillRelocate"=>"relocateHost","skillConstruct"=>"registerConstruct","skillStorePanel"=>"storePanel",_=>"loadPanel"};
    var a=new Obj{["node"]=n.Id,["key"]=SlotOf(n,nodes,links,r),["type"]=mode};
    Wired(a,n,nodes,links,r,"instance");
    if(mode is "registerConstruct" or "relocateHost"){
      if(mode=="registerConstruct"){
        if(!SharedNodes.Constructs.ContainsKey(n.Text??""))
          r.Issues.Add(new("construct.kind",IssueLevel.Error,"请选择有效的岩造物种类。",n.Id,"kind"));
        a["op"]=n.Text;
      }
      foreach(var f in ParameterFields.For(n)){
        Wired(a,n,nodes,links,r,f.Id);
        if(f.Id=="kind"||a["inputs"]?[f.Id]!=null)continue;
        if(!double.IsFinite(f.Get())||f.Get()<f.Min||f.Get()>f.Max)
          r.Issues.Add(new("construct.value",IssueLevel.Error,"请检查"+f.Label+"的范围。",n.Id,f.Id));
        a["inputs"]??=new Obj();a["inputs"][f.Id]=new Obj{["const"]=f.Get()};
      }
    }else if(mode=="storePanel"){
      var key=StrikePart(n,"stored",nodes,links,r)?["source"].Str();
      if(key==null||!r.SavedPanels.Contains(key))
        r.Issues.Add(new("object.panel",IssueLevel.Error,"写入面板需要连接在保存面板的继续出口或读取面板的成功出口。",n.Id,"stored"));
      a["op"]=key;
    }
    if(mode=="loadPanel")r.SavedPanels.Push(n.Id);
    try{a["then"]=arm("then");}finally{if(mode=="loadPanel")r.SavedPanels.Pop();}
    a["else"]=arm("else");return a;
  }
  static Obj ClockAction(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,
    IrResult r,Func<string,Arr> arm){
    if(n.Type=="skillSwap"){
      var swap=new Obj{["targets"]=SharedNodes.Set(n,"objects",nodes,links,r),["delay"]=n.Delay,["wait"]=n.Max,["force"]=n.Shared,
        ["arrived"]=arm("arrived"),["canceled"]=arm("canceled")};
      var request=new Obj{["type"]="requestSwap",["node"]=n.Id,["swap"]=swap,["then"]=arm("then"),["else"]=arm("else")};
      return WiredNode(request,n,nodes,links,r,"caller","delay","wait","force");
    }
    var key=SlotOf(n,nodes,links,r);
    var a=new Obj{["node"]=n.Id,["key"]=key};
    if(n.Type=="skillBodyAura"){
      a["type"]="bodyAura";
      var inputs=new Obj();
      foreach(var f in ParameterFields.For(n)){
        if(f.Id=="retainElement"&&!n.RetainElement&&!links.ContainsKey(n.Id+"\u0001"+f.Id))continue;
        var expr=Expr(n,f.Id,f.Get(),nodes,links,r);
        if(expr is Obj c&&c["query"]==null&&c["const"] is {} value&&
          (value.D()<f.Min||value.D()>f.Max||f.Integer&&value.D()!=Math.Truncate(value.D())))
          r.Issues.Add(new("object.aura",IssueLevel.Error,$"「{f.Label}」应为 {f.Min} 至 {f.Max} 的{(f.Integer?"整数":"数值")}。",n.Id,f.Id));
        inputs[f.Id]=expr;
      }
      a["inputs"]=inputs;a["then"]=arm("then");a["else"]=arm("else");
      return WiredNode(a,n,nodes,links,r,"instance");
    }
    if(n.Type is "skillOrder" or "skillVitality"){
      a["type"]=n.Type=="skillOrder"?"order":"vitality";
      if(n.Type=="skillVitality")a["amount"]=Expr(n,"value",n.Value,nodes,links,r);
      a["then"]=arm("then");a["else"]=arm("else");
      return WiredNode(a,n,nodes,links,r,"instance");
    }
    if(n.Type=="skillOpenGate"){
      a["type"]="dismiss";a["op"]="gate";a["then"]=arm("then");a["else"]=arm("else");
      return WiredNode(a,n,nodes,links,r,"instance");
    }
    if(n.Type=="skillEachMember"){
      a["type"]="eachMember";a["then"]=arm("each");return a;
    }
    if(n.Type=="skillStopCycle"){
      a["type"]="dismiss";a["op"]="cycle";a["then"]=arm("then");a["else"]=arm("else");return a;
    }
    if(!ObjectNodes.Valid(n.Name)||!ObjectNodes.Modes.ContainsKey(n.Text))
      r.Issues.Add(new("object.spawn",IssueLevel.Error,"请设置有效名称和重施方式。",n.Id));
    bool Connected(string port)=>links.ContainsKey(n.Id+"\u0001"+port);
    J Read(string port,double value,int min=0,int max=36000){
      var expr=Expr(n,port,value,nodes,links,r);
      if(expr is Obj c&&c["query"]==null&&c["const"] is {} raw&&
        (raw.D()<min||raw.D()>max||raw.D()!=Math.Truncate(raw.D())))
        r.Issues.Add(new("clock.value",IssueLevel.Error,$"「{Blueprint.Ports(n).In.First(x=>x.Id==port).Label}」应为 {min} 至 {max} 的整数。",n.Id,port));
      return expr;
    }
    var spawn=new Obj{["name"]=n.Name,["mode"]=n.Text};
    a["type"]="spawn";a["amount"]=Read("duration",n.Duration,n.Type=="skillCycle"?0:1);a["spawn"]=spawn;
    if(Connected("policy"))spawn["policy"]=Read("policy",0,0,2);
    if(n.Type=="skillCycle"){
      spawn["first"]=Read("first",n.Delay);spawn["interval"]=Read("interval",n.Num,1);
      var plan=new Obj{["count"]=Read("count",n.Max),["cast"]=Read("cast",n.PerCast?1:0,0,1)};
      if(n.KeepOrder||Connected("keepOrder")){
        plan["keepOrder"]=Read("keepOrder",n.KeepOrder?1:0,0,1);
        if(Connected("clock")&&plan["keepOrder"]?["const"]?.D()==1)
          r.Issues.Add(new("clock.order",IssueLevel.Error,"保留创建顺序仅适用于世界计时。请断开计时对象或关闭此选项。",n.Id,"clock"));
      }
      if(n.BeforePlayer||Connected("beforePlayer")){
        plan["beforePlayer"]=Read("beforePlayer",n.BeforePlayer?1:0,0,1);
        if(Connected("clock")&&plan["beforePlayer"]?["const"]?.D()==1)
          r.Issues.Add(new("clock.phase",IssueLevel.Error,"角色行动前触发仅适用于世界计时。请断开计时对象或关闭此选项。",n.Id,"clock"));
      }
      if(n.ParallelCycle||Connected("parallel"))plan["parallel"]=Read("parallel",n.ParallelCycle?1:0,0,1);
      if(r.GearParameters&&(plan["cast"]?["const"]?.D()!=0||plan["cast"]?["query"]!=null))
        r.Issues.Add(new("host.cycle",IssueLevel.Error,"装备没有施放结束帧。请取消「随动作结束」，或用依附对象控制周期。",n.Id,"cast"));
      if(Connected("clock"))plan["clock"]=SharedNodes.Set(n,"clock",nodes,links,r);
      if(Connected("host")){
        plan["host"]=SlotOf(n,nodes,links,r,"host");
        if(plan["host"].Str()==key)r.Issues.Add(new("clock.host",IssueLevel.Error,"周期不能依附自身。",n.Id,"host"));
      }
      if(!Connected("host")&&a["amount"]?["const"]?.D()==0&&plan["count"]?["const"]?.D()==0&&plan["cast"]?["const"]?.D()==0)
        r.Issues.Add(new("clock.lifetime",IssueLevel.Error,"请设置持续帧或次数上限，或让周期依附对象或随动作结束。",n.Id,"duration"));
      if(n.Table.Count>63)r.Issues.Add(new("clock.sequence",IssueLevel.Error,"间隔序列最多支持 64 项。",n.Id));
      if(n.Table.Count>0)plan["series"]=new Arr(n.Table.Select((v,i)=>Read("step"+i,v,1)).ToArray());
      spawn["cycle"]=plan;a["then"]=arm("pulse");
    }else{
      spawn["shell"]=true;
      if(n.Type=="skillGate"){
        var gate=new Obj{["targets"]=SharedNodes.Set(n,"objects",nodes,links,r)};
        if(Connected("host")){
          gate["host"]=SlotOf(n,nodes,links,r,"host");
          if(gate["host"].Str()==key)r.Issues.Add(new("gate.host",IssueLevel.Error,"限制不能依附自身。",n.Id,"host"));
        }
        spawn["gate"]=gate;
      }
      if(n.Type=="skillHost"){
        var order=arm("order");var finish=arm("finish");var contact=arm("contact");
        var data=new Obj();
        if(n.ParallelCycle||Connected("parallel"))data["parallel"]=Read("parallel",n.ParallelCycle?1:0,0,1);
        if(Connected("maxHP")||n.Flat>0)data["maxHP"]=Expr(n,"maxHP",n.Flat,nodes,links,r);
        if(Connected("hp")||n.Bonus>0)data["hp"]=Expr(n,"hp",n.Bonus,nodes,links,r);
        if(Connected("memory")||n.Shared)data["memory"]=Expr(n,"memory",n.Shared?1:0,nodes,links,r);
        if(Connected("worldPosition")||n.SpawnWorld)data["worldPosition"]=Read("worldPosition",n.SpawnWorld?1:0,0,1);
        if(Connected("center")&&data["worldPosition"]?["const"]?.D()==1)
          r.Issues.Add(new("object.worldPosition",IssueLevel.Error,"世界坐标与生成中心不能同时使用。",n.Id,"center"));
        if(Connected("searchRadius")||n.SpawnSearchRadius!=0){
          data["searchRadius"]=Expr(n,"searchRadius",n.SpawnSearchRadius,nodes,links,r);
          if(data["searchRadius"]?["const"] is {} radiusValue&&radiusValue.D() is <0 or >120)
            r.Issues.Add(new("object.searchRadius",IssueLevel.Error,"战场探测半径须在 0 至 120 之间，0 表示隐藏。",n.Id,"searchRadius"));
        }
        if(Connected("offsetX")||n.SpawnX!=0)data["offsetX"]=Expr(n,"offsetX",n.SpawnX,nodes,links,r);
        if(Connected("offsetY")||n.SpawnY!=0)data["offsetY"]=Expr(n,"offsetY",n.SpawnY,nodes,links,r);
        if(Connected("objectClass")||n.ObjectClass!=0)data["objectClass"]=Expr(n,"objectClass",n.ObjectClass,nodes,links,r);
        if(Connected("shareClass")||n.ShareClass)data["shareClass"]=Expr(n,"shareClass",n.ShareClass?1:0,nodes,links,r);
        if(Connected("scenePickup")||n.ScenePickup)data["scenePickup"]=Expr(n,"scenePickup",n.ScenePickup?1:0,nodes,links,r);
        if(n.ScenePickup&&!Connected("scenePickup")&&!n.ShareClass&&!Connected("shareClass"))
          r.Issues.Add(new("object.scenePickup",IssueLevel.Error,"登记为场景拾取物需要向队伍公开。",n.Id,"shareClass"));
        if(n.ShareClass&&!Connected("shareClass")&&!Connected("objectClass")&&n.ObjectClass==0)
          r.Issues.Add(new("object.shareClass",IssueLevel.Error,"向队伍公开召唤物时请指定非零分类编号。",n.Id,"objectClass"));
        if(Connected("payload")||n.Value!=0)data["payload"]=Expr(n,"payload",n.Value,nodes,links,r);
        if(Connected("elementRadius")||n.ElementRadius!=0)
          data["elementRadius"]=Expr(n,"elementRadius",n.ElementRadius,nodes,links,r);
        if(Connected("pullWeight")||n.PullWeight!=0)
          data["pullWeight"]=Expr(n,"pullWeight",n.PullWeight,nodes,links,r);
        if(Connected("vortexImmune")||n.VortexImmune)data["vortexImmune"]=Read("vortexImmune",n.VortexImmune?1:0,0,1);
        if(data["pullWeight"]?["const"] is {} weight){
          if(weight.D()<0||weight.D()>10000||weight.D()!=Math.Truncate(weight.D()))
            r.Issues.Add(new("object.pullWeight",IssueLevel.Error,"牵引重量须在 0 至 10000 之间，0 表示固定。",n.Id,"pullWeight"));
          if(weight.D()>0&&(data["elementRadius"]==null||data["elementRadius"]?["const"]?.D()==0))
            r.Issues.Add(new("object.pullBody",IssueLevel.Error,"有牵引重量的召唤物需要设置正数的元素受击半径。",n.Id,"elementRadius"));
        }
        if(Connected("abilityTarget")||n.AbilityTarget)
          data["abilityTarget"]=Expr(n,"abilityTarget",n.AbilityTarget?1:0,nodes,links,r);
        if(data["abilityTarget"]?["const"]?.D()==1&&(data["elementRadius"]==null||data["elementRadius"]?["const"]?.D()==0))
          r.Issues.Add(new("object.abilityTarget",IssueLevel.Error,"开启「可被技能选取」需设置大于零的元素受击半径。",n.Id,"elementRadius"));
        if(contact.Count>0&&data["elementRadius"]==null)
          r.Issues.Add(new("object.contact",IssueLevel.Error,"使用「元素接触时」需设置大于零的元素受击半径。",n.Id,"elementRadius"));
        if(data["elementRadius"]?["const"] is {} radius){
          if(radius.D()<0||radius.D()>120||contact.Count>0&&radius.D()==0)
            r.Issues.Add(new("object.radius",IssueLevel.Error,"元素受击半径须在 0 至 120 之间，0 表示关闭。",n.Id,"elementRadius"));
          if(radius.D()>0&&data["scenePickup"]?["const"]?.D()==1)
            r.Issues.Add(new("object.body",IssueLevel.Error,"同一召唤物不能同时登记拾取物和元素受击体。",n.Id,"scenePickup"));
        }
        if(Connected("center")||order.Count>0||finish.Count>0||contact.Count>0||data.Count>0){
          var companion=new Obj{["inputs"]=data,["order"]=order,["finish"]=finish};
          if(Connected("center"))companion["center"]=SharedNodes.Set(n,"center",nodes,links,r);
          if(contact.Count>0)companion["contact"]=contact;
          spawn["companion"]=companion;
        }
      }
      if(n.Type=="skillZone")spawn["field"]=CompileArea(n,nodes,links,r,arm);
      spawn["created"]=arm("created");
    }
    a["else"]=arm("end");
    return a;
  }
}
