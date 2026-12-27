namespace Rotation;

sealed class AreaSettings {
  public string Anchor {get;set;}="origin";
  public int Scan {get;set;}=15;
  public int Grace {get;set;}
  public bool Restore {get;set;}
  public bool Bind {get;set;}
}

static partial class ObjectNodes {
  internal static readonly Dictionary<string,string> Anchors=new(){
    ["origin"]="固定在创建位置",["fixed"]="固定世界坐标",["player"]="跟随当前角色",
    ["owner"]="跟随归属角色",["primary"]="跟随创建时的主目标",["current"]="跟随当前遍历对象",["host"]="跟随父对象（自动绑定）"
  };
  internal static readonly Dictionary<string,string> Effects=new(){
    ["taken"]="普通直伤易伤",["resist"]="敌人抗性增减",["defense"]="敌人防御力增减",["stat"]="角色属性增减"
  };
  internal static readonly Dictionary<string,string> EnemyEffects=Effects.Where(p=>p.Key!="stat").ToDictionary();
  internal static readonly Dictionary<string,string> Policies=new(){
    ["sum"]="同组相加",["max"]="同组取最高值",["unique"]="同组只计一份"
  };
  internal static readonly Dictionary<string,string> Elements=new(){
    ["all"]="全部抗性",["elemental"]="所有元素抗性",["physical"]="物理抗性",["pyro"]="火元素抗性",
    ["hydro"]="水元素抗性",["electro"]="雷元素抗性",["cryo"]="冰元素抗性",["anemo"]="风元素抗性",
    ["geo"]="岩元素抗性",["dendro"]="草元素抗性"
  };
  internal static readonly Dictionary<string,string> Orders=new(){
    ["born"]="创建顺序",["recent"]="最新优先",["nearest"]="距离最近",["random"]="随机不重复",["firstRandom"]="先取最早，再随机排序"
  };
  internal static readonly Dictionary<string,string> Kinds=new(){
    ["all"]="全部存续对象",["summon"]="召唤物",["field"]="领域",["realm"]="独占境界",["cycle"]="周期"
  };
  internal static bool IsRatio(BlueprintNode n)=>n.Text!="stat"||n.Stat is not ("em" or "atk" or "hp" or "def");

  static (PortDef[] In,PortDef[] Out) AreaPorts(string type,PortDef exec,PortDef slot,PortDef ok,PortDef fail,PortDef end){
    var objects=new PortDef("objects","对象集合",PortType.ObjectSet,true);
    var miss=fail with{Label="未生效"};
    return type switch{
      "skillField"=>([exec,slot,objects with{Label="候选集合"},new("area","空间范围",PortType.Area),
          new("duration","持续帧",PortType.Number),new("first","首次触发帧",PortType.Number),new("interval","间隔帧",PortType.Number)],
         [ok with{Label="继续"},new("enter","成员进入",PortType.Exec),new("stay","成员持续",PortType.Exec),
          new("pulse","成员周期",PortType.Exec),new("leave","成员离开",PortType.Exec),end]),
      "fieldModifier"=>([new("value","比例",PortType.Percent,true)],[new("effect","修正定义",PortType.ModDefinition)]),
      "bindFieldModifier"=>([exec,new("effect","修正定义",PortType.ModDefinition,true)],[ok,miss]),
      "skillFieldGrant"=>([exec,new("value","数值",PortType.Number)],[ok,miss]),
      "skillMembers"=>([slot with{Label="领域槽"}],[objects with{Required=false,Label="圈内成员"}]),
      "skillPurge"=>([exec,slot,objects],[ok,miss]),
      "skillTravel"=>([exec,objects,new("x","基础位移 X",PortType.Number),new("y","基础位移 Y",PortType.Number)],[ok,miss]),
      "skillPull"=>([exec,objects,new("x","中心 X",PortType.Number),new("y","中心 Y",PortType.Number),new("value","最大位移（米）",PortType.Number)],[ok,miss]),
      "skillMove"=>([exec,objects,new("x","坐标 X",PortType.Number),new("y","坐标 Y",PortType.Number)],[ok,miss]),
      "skillRetime"=>([exec,slot,new("duration","距下次触发帧数",PortType.Number)],[ok,fail]),
      "skillObjects"=>([exec,new("area","空间范围",PortType.Area),new("area2","补充范围",PortType.Area)],[new("each","逐个执行",PortType.Exec),slot with{Label="本次对象",Required=false},fail with{Label="无对象"},ok with{Label="完成"}]),
      _=>throw new ArgumentException(type)
    };
  }
}

static partial class SkillIr {
  static Obj CompileArea(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r,Func<string,Arr> arm){
    var f=n.Area??new AreaSettings();
    var candidates=SharedNodes.Set(n,"objects",nodes,links,r);
    if(candidates==null)r.Issues.Add(new("field.group",IssueLevel.Error,"请将对象集合接入「候选集合」。",n.Id,"objects"));
    if(!ObjectNodes.Anchors.ContainsKey(f.Anchor)||f.Scan is <1 or >36000||f.Grace is <0 or >36000)
      r.Issues.Add(new("field.settings",IssueLevel.Error,"请选择有效锚点。检查间隔为 1 到 36000 帧，宽限为 0 到 36000 帧。",n.Id));
    var p=new Obj{["anchor"]=f.Anchor,["candidates"]=candidates,["scan"]=f.Scan,["grace"]=f.Grace,["restore"]=f.Restore,
      ["bind"]=f.Bind,["enter"]=arm("enter"),["stay"]=arm("stay"),["leave"]=arm("leave")};
    if(AreaAt(n,"area",nodes,links,r) is Obj area)p["area"]=area;
    Wired(p,n,nodes,links,r,"anchor","scan","grace","restore","bind");
    return p;
  }
  static Obj AreaAction(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r,Func<string,Arr> arm){
    var a=new Obj{["node"]=n.Id,["then"]=arm(n.Type=="skillObjects"?"each":"then"),["else"]=arm("else")};
    switch(n.Type){
      case "bindFieldModifier":{
        var source=ModifierAt(n,"effect",nodes,links,r);
        var sig=source["signature"];
        string kind=source["kind"].Str()=="field"?source["field"].Str():"stat";
        bool valid=kind=="stat"?sig?["step"].Str()==ModSignature.Panel&&sig["sample"].Str()=="capture"&&
          sig["gate"]==null&&sig["alias"]==null&&source["when"]==null:ObjectNodes.EnemyEffects.ContainsKey(kind);
        if(!valid||!ObjectNodes.Valid(n.Key)||!ObjectNodes.Policies.ContainsKey(n.Status)||
           kind=="resist"&&!ObjectNodes.Elements.ContainsKey(source["element"].Str())){
           r.Issues.Add(new("field.binding",IssueLevel.Error,"请指定效果组与叠加规则，接入「构造敌方修正」或绑定时捕获的内建面板属性。条件请接到授予前的分支。",n.Id,"effect"));
           break;
        }
        a["type"]="grant";
        var spec=new Obj{["kind"]=kind,["group"]=n.Key,["policy"]=n.Status,["element"]=kind=="resist"?source["element"].Str():"",
          ["stat"]=kind=="stat"?source["stat"].Str():"",["definition"]=sig["node"].Str(),["unit"]=sig["unit"].Str()};
        if(sig["path"]!=null)spec["definitionPath"]=sig["path"].Str();
        a["grant"]=r.MarkDefinition(spec,source,sig["node"].Str(),"effect");
        var amount=source["value"];
        source.Remove("value");
        a["amount"]=amount;
        break;
      }
      case "skillFieldGrant":
        if(!ObjectNodes.Effects.ContainsKey(n.Text)||!ObjectNodes.Policies.ContainsKey(n.Status)||!ObjectNodes.Valid(n.Key)||
          n.Text=="stat"&&!Blueprint.Stats.Contains(n.Stat)||n.Text=="resist"&&!ObjectNodes.Elements.ContainsKey(n.Element))
          r.Issues.Add(new("field.effect",IssueLevel.Error,"请设置效果种类、效果组和有效的叠加方式。",n.Id));
        a["type"]="grant";
        a["grant"]=new Obj{["kind"]=n.Text,["group"]=n.Key,["policy"]=n.Status,
          ["element"]=n.Text=="resist"?n.Element:"",["stat"]=n.Text=="stat"?n.Stat:""};
        a["amount"]=Expr(n,"value",n.Value,nodes,links,r);
        break;
      case "skillPurge":
        if(n.Key!=""&&!ObjectNodes.Valid(n.Key))r.Issues.Add(new("field.purge",IssueLevel.Error,"请填写有效效果组，留空则驱散此领域授予的所有组。",n.Id));
        a["type"]="purge";a["key"]=SlotOf(n,nodes,links,r);a["second"]=n.Key;
        a["targets"]=SharedNodes.Set(n,"objects",nodes,links,r);
        break;
      case "skillMove" or "skillTravel" or "skillPull":
        if(n.Type=="skillPull"){
          a["op"]="pull";a["amount"]=Expr(n,"value",n.Value,nodes,links,r);
          if(!links.ContainsKey(n.Id+"\u0001value")&&n.Value is <0 or >10000)r.Issues.Add(new("pull.step",IssueLevel.Error,"最大位移应在 0 至 10000 米之间。",n.Id,"value"));
        }
        if(n.Type is "skillTravel" or "skillMove"){
          if(n.Type=="skillTravel")a["op"]="travel";
          var fields=ParameterFields.For(n).Where(f=>f.Id!="x"&&f.Id!="y").ToArray();
          foreach(var f in fields){
            double input=f.Get();
            if(input==0)continue;
            if(!double.IsFinite(input)||input<f.Min||input>f.Max)
              r.Issues.Add(new("travel.invalid",IssueLevel.Error,$"「{f.Label}」应在 {f.Min} 至 {f.Max} 之间。",n.Id,f.Id));
            a["inputs"]??=new Obj();a["inputs"][f.Id]=new Obj{["const"]=input};
          }
          Wired(a,n,nodes,links,r,fields.Select(f=>f.Id).ToArray());
        }
        a["type"]="move";a["targets"]=SharedNodes.Set(n,"objects",nodes,links,r);
        a["position"]=new Obj{["x"]=Expr(n,"x",n.OffsetX,nodes,links,r),["y"]=Expr(n,"y",n.OffsetY,nodes,links,r)};
        break;
      case "skillObjects":
        if(!ObjectNodes.Kinds.ContainsKey(n.Text))r.Issues.Add(new("object.kind",IssueLevel.Error,"请选择遍历对象的种类。",n.Id));
        a["type"]="objects";a["op"]=n.Text;
        var regions=new Arr();
        foreach(var port in new[]{"area","area2"})if(AreaAt(n,port,nodes,links,r) is Obj volume)regions.Add(volume);
        if(regions.Count>0)a["regions"]=regions;
        var order=Array.IndexOf(ObjectNodes.Orders.Keys.ToArray(),n.PickOrder??"born");
        if(order<0||n.ObjectClass is <0 or >1000000000||n.Num is <0 or >256)
          r.Issues.Add(new("object.selection",IssueLevel.Error,"请检查分类编号、顺序和数量上限。",n.Id));
        void Setting(string port,int value){
          if(value==0)return;
          a["inputs"]??=new Obj();a["inputs"][port]=new Obj{["const"]=value};
        }
        Setting("objectClass",n.ObjectClass);Setting("pickOrder",order);Setting("take",n.Num);
        Setting("shareClass",n.ShareClass?1:0);Setting("scenePickup",n.ScenePickup?1:0);
        Wired(a,n,nodes,links,r,"kind","objectClass","shareClass","scenePickup","pickOrder","take");
        if(a["inputs"]?["scenePickup"]?["const"]?.D()==1&&(a["inputs"]?["shareClass"]==null||a["inputs"]?["shareClass"]?["const"]?.D()==0))
          r.Issues.Add(new("object.scenePickup",IssueLevel.Error,"遍历场景拾取物时请包含队伍公开对象。",n.Id,"shareClass"));
        if(a["inputs"]?["shareClass"]?["const"]?.D()==1&&(a["inputs"]?["objectClass"]==null||a["inputs"]?["objectClass"]?["const"]?.D()==0))
          r.Issues.Add(new("object.shareClass",IssueLevel.Error,"遍历队伍公开对象时请指定非零分类编号。",n.Id,"objectClass"));
        break;
    }
    return a;
  }
}

static partial class SkillIr {
  // Check actual compiled paths only. Detached nodes, muted branches and
  // unused groups do not acquire a spurious "missing member" diagnostic.
  internal static void CheckAreaContexts(Obj graph,IrResult r){
    var reported=new HashSet<(string,string)>();
    void Error(string code,string text,string node){
      if(reported.Add((code,node)))r.Issues.Add(new(code,IssueLevel.Error,text,node));
    }
    void Visit(J list,string parent="",bool member=false){
      if(list is not Arr actions)return;
      foreach(var action in actions.OfType<Obj>()){
        string type=action["type"].Str(),node=action["node"].Str();
        if((type=="grant"||action["effect"]?["bind"]?["owner"].Str()=="member")&&!member)
          Error("field.member","授予领域效果需要从「成员进入」「成员持续」或「成员周期」执行。",node);
        if(type=="spawn"){
          string key=action["key"].Str();
          var f=action["spawn"]?["field"];
          if(f!=null){
            if(f["bind"]?.GetValue<bool>()==true&&(parent==""||parent==key))
              Error("field.parent","绑定领域需要另一个存续的父对象。请从境界的「境界开启时」或另一对象的存续回调创建，或取消绑定。",node);
            Visit(f["enter"],key,true);Visit(f["stay"],key,true);Visit(f["leave"]);
          }
          Visit(action["spawn"]?["created"],key);
          Visit(action["then"],key,f!=null);Visit(action["else"]);
          continue;
        }
        if(type=="wait"&&action["op"].Str()!="cast"){
          Visit(action["then"]);continue;
        }
        if(action["launch"]?["callbacks"] is Obj callbacks)
          foreach(var stage in callbacks)Visit(stage.Value,parent,member);
        Visit(action["behavior"],parent,member);
        Visit(action["do"],parent,member);
        Visit(action["then"],parent,member||type=="eachMember");
        Visit(action["else"],parent,member);
      }
    }
    if(graph["realm"] is Obj realm){Visit(realm["start"],realm["key"].Str());Visit(realm["end"]);}
    foreach(var key in new[]{"rules","hooks"})
      if(graph[key] is Arr rules)foreach(var rule in rules)Visit(rule?["do"]);
    if(graph["stacks"] is Arr stacks)foreach(var group in stacks)Visit(group?["onAdd"]);
    if(graph["timeline"] is Arr timeline)foreach(var e in timeline){
      Visit(e?["actions"]);
      if(e?["clip"]?["hooks"] is Arr hooks)foreach(var hook in hooks)Visit(hook?["do"]);
    }
  }
}
