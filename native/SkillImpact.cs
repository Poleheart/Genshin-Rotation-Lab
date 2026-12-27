namespace Rotation;

static class SkillImpact {
  internal static readonly Dictionary<string,string> Titles=new(){
    ["skillRange"]="范围查询",["skillProbe"]="判定命中",["skillDamage"]="伤害请求",
    ["skillAura"]="附着请求",["skillSubmit"]="提交命中",["skillCount"]="命中计数",
    ["skillFollow"]="追击请求",["skillWindow"]="动作窗口",["skillCancel"]="尝试取消"
  };
  public static readonly string[] Elements=["cryo","pyro","hydro","electro","anemo","geo","dendro","physical"];
  public static readonly string[] Tags=["charge","normal","skill","burst","plunge"];
  public static readonly string[] Shapes=["circle","box","fan"];
  public static readonly string[] Windows=["cancel","resist","vulnerable"];

  internal static (PortDef[] In,PortDef[] Out) Ports(string type){
    var exec=new PortDef("in","执行",PortType.Exec);
    var next=new PortDef("then","继续",PortType.Exec);
    return type switch {
      "skillRange"=>([new("shape","形状",PortType.Number),new("width","半径 / 宽度",PortType.Number),
        new("length","长度",PortType.Number),new("angle","扇形角度",PortType.Number),new("rotation","朝向旋转角度",PortType.Number),
        new("offsetX","横偏移",PortType.Number),new("offsetY","纵偏移",PortType.Number),new("limit","目标上限",PortType.Number)],
        [new("area","候选目标",PortType.Area)]),
      "skillProbe"=>([new("area","空间范围",PortType.Area),new("objects","候选集合",PortType.ObjectSet)],[new("probe","命中",PortType.Contact)]),
      "skillDamage"=>([new("value","倍率",PortType.Number)],[new("damage","伤害",PortType.Damage)]),
      "skillAura"=>([],[new("aura","附着",PortType.Aura)]),
      "skillCount"=>([],[new("count","计数规则",PortType.Counter)]),
      "skillFollow"=>([new("count","计数规则",PortType.Counter,true),new("damage","伤害",PortType.Damage,true)],[new("follow","追击",PortType.Follow)]),
      "skillSubmit"=>([exec,new("probe","命中",PortType.Contact,true),new("damage","伤害",PortType.Damage),new("aura","附着",PortType.Aura),new("follow","追击",PortType.Follow)],[next]),
      _=>([exec],[next])
    };
  }

  internal static void Init(BlueprintNode n){
    StrikeNodes.Init(n);
    ActorOps.Init(n);
    ObjectNodes.Init(n);
    SharedNodes.Init(n);
    switch(n.Type){
      case "skillRange": n.Text="circle";n.BoxW=8;n.OffsetY=0;n.Value=90;break;
      case "skillDamage": n.Value=1;break;
      case "skillAura": n.Value=1;n.ICD=150;n.Max=3;break;
      case "skillCount":n.Max=3;break;
      case "skillWindow":n.Text="cancel";n.Duration=60;break;
    }
  }

  internal static BlueprintDoc Example(bool shared,bool timeline=false){
    var doc=new BlueprintDoc{Kind="skill",Id=Blueprint.NewObjectId(),Name=timeline?"附着判定演示":shared?"三击追击（施放共享）":"三击追击（逐目标）",Ability=new()};
    BlueprintNode N(string type,string title,int x,int y){
      var node=new BlueprintNode{Type=type,Name=title,Id=Blueprint.NewNodeId(),X=x,Y=y};
      Init(node);doc.Nodes.Add(node);return node;
    }
    void Wire(BlueprintNode a,BlueprintNode b,string port)=>BuffClosure.Link(doc,a.Id,port,b.Id,port);
    var area=N("skillRange","周围 8 米",20,150);
    var probe=N("skillProbe","范围内敌人",325,150);
    var damage=N("skillDamage","冰 · 100%",325,260);
    var aura=N("skillAura","冰 · 1 单位",325,370);
    var submit=N("skillSubmit","主攻击",695,90);
    Wire(area,probe,"area");Wire(probe,submit,"probe");Wire(damage,submit,"damage");Wire(aura,submit,"aura");
    if(timeline){
      var group=new BlueprintGroup{Id=Blueprint.NewNodeId(),Name="命中与附着",Nodes=doc.Nodes,Links=doc.Links};
      doc.Groups.Add(group);doc.Nodes=[];doc.Links=[];
      doc.Tracks.Add(new(){Id="contacts",Name="连续命中",Kind="period",Events={
        new(){Id="pulse",Group=group.Id,Frame=50,Interval=20,Count=7,Duration=140,Name="冰元素命中"}}});
    }else{
      var entry=N("skillEntry","开始",20,20);entry.Event="start";
      var period=N("skillPeriod","每 26 帧",325,20);period.Num=26;
      BuffClosure.Link(doc,entry.Id,"then",period.Id,"in");BuffClosure.Link(doc,period.Id,"then",submit.Id,"in");
      var counter=N("skillCount",shared?"施放共享":"每个目标",20,490);counter.PerCast=shared;
      var bonus=N("skillDamage","冰 · 50%",20,605);bonus.Value=.5;
      var follow=N("skillFollow","只追击主攻击",325,500);
      Wire(counter,follow,"count");Wire(bonus,follow,"damage");Wire(follow,submit,"follow");
    }
    return doc;
  }
}

static partial class SkillIr {
  static Obj Submit(BlueprintNode node,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult result){
    BlueprintNode Source(BlueprintNode n,string port)=>n!=null&&incoming.TryGetValue(n.Id+"\u0001"+port,out var l)?nodes.GetValueOrDefault(l.From.Node):null;
    void Error(BlueprintNode n,string message,string port=null)=>result.Issues.Add(new("skill.contact",IssueLevel.Error,message,n.Id,port));
    var probe=Source(node,"probe");var area=Source(probe,"area");
    var dmg=Source(node,"damage");var aura=Source(node,"aura");var follow=Source(node,"follow");
    if(probe==null||area==null&&Source(probe,"objects")==null){Error(node,"请连接命中判定，并提供空间范围或候选集合。","probe");return null;}
    bool setOnly=area==null;
    if(setOnly)area=new(){Id=probe.Id,Type="skillRange",Text="circle",Value=360,BoxW=120,OffsetY=0};
    if(incoming.Values.Count(l=>l.From.Node==probe.Id&&l.From.Port=="probe")>1)
      Error(probe,"同一判定只能提交一次。独立命中需要新的判定节点。","probe");
    if(dmg==null&&aura==null)Error(node,"至少连接伤害或附着之一。","damage");
    var region=Range(area,nodes,incoming,result,probe.Rotate?"rotate":"all");
    if(region==null){Error(probe,"组外的空间范围尚未接入。","area");return null;}
    if(area.Type=="skillAreaIn"){region["pick"]=probe.Rotate?"rotate":"all";region["limit"]??=0;}
    if(probe.Type=="skillProbe"&&incoming.ContainsKey(probe.Id+"\u0001rotate")){
      if(node.Type=="skillLaunch")Error(probe,"轮换只适用于提交命中。用于发射攻击时请改用集合筛选。","rotate");
      Wired(region,probe,nodes,incoming,result,"rotate");region["node"]??=probe.Id;
    }
    var payload=new Obj{["probe"]=probe.Id,["area"]=region};
    if(SharedNodes.Set(probe,"objects",nodes,incoming,result) is Obj set){
      payload["targets"]=set;
      if(setOnly)payload["setOnly"]=true;
    }
    Obj Damage(BlueprintNode n){
      if(!SkillImpact.Elements.Contains(n.Element)||!SkillImpact.Tags.Contains(n.HitTag))Error(n,"伤害元素或类型无效。");
      if(n.Delay is <0 or >3600)Error(n,"命中延迟须在 0 到 3600 帧之间。");
      var request=new Obj{["mult"]=Expr(n,"value",n.Value,nodes,incoming,result),["element"]=n.Element,["tag"]=n.HitTag};
      if(n.Delay>0)request["delay"]=n.Delay;
      if(n.Beam)request["beam"]=true;
      if(!string.IsNullOrWhiteSpace(n.Text))request["label"]=n.Text.Trim();
      WiredNode(request,n,nodes,incoming,result);
      return result.Mark(request,n.Id,"damage");
    }
    if(dmg!=null)payload["damage"]=Damage(dmg);
    if(aura!=null){
      if(aura.Value is <=0 or >4||aura.ICD is <0 or >36000||aura.Max is <1 or >1000||!SkillImpact.Elements[..7].Contains(aura.Element))
        Error(aura,"请检查附着元素、元素量、冷却和命中间隔。");
      if(dmg!=null&&dmg.Element!=aura.Element)Error(node,"同一击的伤害与附着元素需一致。不同元素请单独提交附着。","aura");
      payload["aura"]=result.Mark(WiredNode(new Obj{["element"]=aura.Element,["units"]=aura.Value,["frames"]=aura.ICD,["every"]=aura.Max,["timerOnly"]=aura.TimerOnly,
        ["group"]=string.IsNullOrWhiteSpace(aura.Key)?"node:"+aura.Id:"group:"+aura.Key.Trim()},aura,nodes,incoming,result),aura.Id,"aura");
    }
    if(follow!=null){
      var count=Source(follow,"count");var bonus=Source(follow,"damage");
      if(count==null||bonus==null||dmg==null)Error(node,"追击需要主攻击、计数规则和追击伤害。","follow");
      else{
        if(count.Max is <1 or >1000)Error(count,"追击间隔应为 1 至 1000 次。");
        payload["follow"]=result.Mark(WiredNode(new Obj{["counter"]=count.Id,["shared"]=count.PerCast,["every"]=count.Max,["damage"]=Damage(bonus)},count,nodes,incoming,result),follow.Id,"follow");
      }
    }
    return new Obj{["type"]="submit",["node"]=node.Id,["submit"]=result.Mark(payload,probe.Id,"probe")};
  }
}
