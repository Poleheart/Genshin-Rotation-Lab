namespace Rotation;

// Slot identity is scoped to a character. Another skill may deliberately use
// the same key. A realm group instead identifies a single slot in the battle.
static partial class ObjectNodes {
  internal static readonly Dictionary<string,string> Titles=new(){
    ["skillSlot"]="对象槽",["skillSpawn"]="创建召唤物（旧）",["skillObject"]="读取召唤物与领域（旧）",
    ["skillRenew"]="刷新存续时间",["skillDismiss"]="销毁对象",["skillRealm"]="独占境界",
    ["fieldModifier"]="构造敌方修正",["bindFieldModifier"]="绑定领域修正",
    ["skillField"]="创建领域（旧）",["skillFieldGrant"]="授予领域效果",["skillPurge"]="驱散领域效果",
    ["skillMembers"]="读取领域成员",["skillMove"]="设置对象位置",["skillTravel"]="按移速位移",["skillPull"]="向点牵引",["skillRetime"]="重排下次触发",["skillObjects"]="遍历所属对象"
  };
  internal static readonly Dictionary<string,string> Modes=new(){
    ["replace"]="替换旧实例",["refresh"]="刷新剩余帧",["ignore"]="已有时跳过"
  };
  internal static readonly Dictionary<string,string> Fields=new(){
    ["alive"]="存续中",["id"]="实例编号",["owner"]="归属队员序号",["born"]="创建帧",
    ["elapsed"]="已持续帧",["duration"]="总持续帧",["remaining"]="剩余帧",["ticks"]="触发次数",
    ["expired"]="自然到期",["replaced"]="已替换",["dismissed"]="主动销毁",
    ["members"]="圈内成员数",["grants"]="有效授予数",["next"]="距下次触发帧",["kind"]="对象种类",["lost"]="失去依附对象"
  };
  internal static bool IsReference(BlueprintLink link)=>link?.To?.Port=="slot"&&link.From?.Port=="slot";
  internal const string ItemScope="@item/";
  internal static string SlotKey(BlueprintNode n)=>n.PerObject?ItemScope+n.Key:n.Key;
  internal static bool Valid(string key)=>!string.IsNullOrWhiteSpace(key)&&key.Trim()==key&&
    !key.Any(char.IsControl)&&System.Text.Encoding.UTF8.GetByteCount(key)<=160;
  internal static void Init(BlueprintNode n){
    ClockNodes.Init(n);
    switch(n.Type){
      case "skillSlot":n.Key="slot_"+n.Id;break;
      case "skillSpawn":n.Duration=300;n.Delay=30;n.Num=60;n.Text="replace";break;
      case "skillField":n.Duration=300;n.Delay=30;n.Num=60;n.Text="replace";n.Area=new();break;
      case "fieldModifier":n.Text="taken";n.Element="all";break;
      case "bindFieldModifier":n.Status="sum";n.Key=n.Id;break;
      case "skillFieldGrant":n.Text="taken";n.Status="sum";n.Key="直伤易伤";n.Value=0.1;n.Element="all";break;
      case "skillPurge":n.Key="";break;
      case "skillObjects":n.Text="all";break;
      case "skillPull":n.OffsetY=0;n.Value=.1;break;
      case "skillMove" or "skillTravel" or "skillRelocate" or "skillConstruct":n.OffsetY=0;break;
      case "skillRetime":n.Duration=60;break;
      case "skillRenew":n.Duration=180;break;
      case "skillRealm":n.Key="realm.main";n.Duration=540;n.Num=0;break;
    }
  }
  internal static (PortDef[] In,PortDef[] Out) Ports(string type){
    var exec=new PortDef("in","执行",PortType.Exec);
    var slot=new PortDef("slot","对象槽",PortType.ObjectSlot,true);
    var duration=new PortDef("duration","持续帧",PortType.Number);
    var ok=new PortDef("then","成功",PortType.Exec);
    var end=new PortDef("end","结束时",PortType.Exec);
    var fail=new PortDef("else","未找到",PortType.Exec);
    return type switch{
      "skillSlot"=>([],[slot with{Required=false}]),
      "skillSpawn"=>([exec,slot,duration,new("first","首次触发帧",PortType.Number),new("interval","间隔帧",PortType.Number)],
          [ok with{Label="继续"},new("pulse","周期触发",PortType.Exec),end]),
      "skillRealm"=>([slot,duration,new("cost","专属消耗量",PortType.Number)],[new("begin","境界开启时",PortType.Exec),end with{Label="境界结束时"}]),
      "skillObject"=>([slot],Fields.Select(p=>new PortDef(p.Key,p.Value,
        p.Key is "alive" or "expired" or "replaced" or "dismissed" or "lost"?PortType.Boolean:PortType.Number)).ToArray()),
      "skillRenew"=>([exec,slot,duration with{Label="新剩余帧"}],[ok,fail]),
      "skillDismiss"=>([exec,slot],[ok,fail]),
      _=>AreaPorts(type,exec,slot,ok,fail,end)
    };
  }
}

static partial class SkillIr {
  static Obj ObjectAction(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r,Func<string,Arr> arm){
    bool create=n.Type is "skillSpawn" or "skillField";
    var action=new Obj{["type"]=create?"spawn":n.Type=="skillDismiss"?"dismiss":n.Type=="skillRetime"?"retime":"renew",
      ["node"]=n.Id,["key"]=SlotOf(n,nodes,links,r)};
    JsonNode Frames(string port,int fallback,int min){
      var value=Expr(n,port,fallback,nodes,links,r);
      if(value is Obj c&&c["query"]==null&&c["const"] is {} raw&&(raw.D()<min||raw.D()>36000||Math.Truncate(raw.D())!=raw.D()))
         r.Issues.Add(new("object.frames",IssueLevel.Error,$"「{Blueprint.Ports(n).In.First(p=>p.Id==port).Label}」应为 {min} 至 36000 的整数。",n.Id,port));
      return value;
    }
    if(n.Type!="skillDismiss")action["amount"]=Frames("duration",n.Duration,1);
    if(create){
      if(!ObjectNodes.Valid(n.Name)||!ObjectNodes.Modes.ContainsKey(n.Text))
        r.Issues.Add(new("object.spawn",IssueLevel.Error,"请设置对象名称和重施方式。",n.Id));
      action["spawn"]=new Obj{["name"]=n.Name,["mode"]=n.Text,
         ["first"]=Frames("first",n.Delay,0),["interval"]=Frames("interval",n.Num,1)};
      if(links.ContainsKey(n.Id+"\u0001policy"))action["spawn"]["policy"]=Expr(n,"policy",0,nodes,links,r);
      if(n.Type=="skillField")action["spawn"]["field"]=CompileArea(n,nodes,links,r,arm);
      action["then"]=arm("pulse");action["else"]=arm("end");
    }else{
      action["then"]=arm("then");action["else"]=arm("else");
    }
    return action;
  }
  static void BindRealm(BlueprintDoc doc,Obj c,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r){
    foreach(var n in doc.Nodes.Where(v=>v.Type=="skillRealm")){
      if(c["realm"]!=null){
        r.Issues.Add(new("realm.duplicate",IssueLevel.Error,"同一元素爆发只能声明一个独占境界。",n.Id));continue;
      }
      if(!ObjectNodes.Valid(n.Name)||!ObjectNodes.Valid(n.Key)||n.Duration is <1 or >36000)
        r.Issues.Add(new("realm.settings",IssueLevel.Error,"请设置境界名称、互斥组和 1 至 36000 的持续帧。",n.Id));
      bool connected=links.ContainsKey(n.Id+"\u0001cost");
      if(n.Stack!=""||n.Num!=0||connected){
        if(!nodes.Values.Any(x=>x.Type=="skillVar"&&x.Shared&&x.Key==n.Stack&&(connected||n.Num>0&&x.Max>=n.Num)))
          r.Issues.Add(new("realm.resource",IssueLevel.Error,"请选择已声明的角色共享变量，消耗应为正整数且不超过上限。",n.Id));
      }
      Arr Body(string port){
        var path=new Path();
        Walk(doc,Next(doc,n,port),[path],nodes,links,r);
        return Inline(path,r);
      }
      c["realm"]=r.Mark(new Obj{["node"]=n.Id,["key"]=SlotOf(n,nodes,links,r),
        ["name"]=n.Name,["group"]=n.Key,["resource"]=n.Stack,["cost"]=n.Num,
        ["duration"]=n.Duration,["start"]=Body("begin"),["end"]=Body("end")},n.Id);
      Wired(c["realm"].AsObject(),n,nodes,links,r,"duration","cost");
    }
  }
}
