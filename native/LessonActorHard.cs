namespace Rotation;

sealed partial class FrostGraphs {
  internal const string Domain="凝霜结界", Pulse="凝霜结界 · 脉冲", Alive="结界存续", Inside="前台在圈内", ZoneId="frostzone";
  internal static readonly string[] Slots=["attack1","attack2","attack3","charge","low_plunge","high_plunge","skill","burst","a1","a4","c1","c2","c3","c4","c5","c6"];
  internal static readonly Dictionary<string,string> TraitNames=new(){
    ["a1"]="霜落 · 首次有效脉冲",["a4"]="盈霜 · 满层附加值",
    ["c1"]="霜缀 · 元素精通常驻",["c2"]="凝晶 · 上限",["c3"]="寒锋 · 战技等级",
    ["c4"]="雪回 · 首次回能",["c5"]="冰幕 · 爆发等级",["c6"]="寒星 · 延迟追击"
  };
  internal static void Plunge(J package,bool high,double ratio,int offset){
    var name=high?"高空下落攻击":"低空下落攻击";
    var root=Motion(name,60);var g=root.Cue("landing","坠地冲击",offset);
    Shot(g,name,"cryo","plunge",Talent(g,ratio),radius:5);
    Mount(package,high?"high_plunge":"low_plunge",root,60);
  }
  internal static void Roster(J package,int count=6){
    foreach(var (key,name) in TraitNames){
      if(key.StartsWith('c')&&key[1]-'0'>count)continue;
      if(!ActorLayout.IsTrait(package,key))ActorLayout.AddCons(package,key[1]-'0');
      ActorLayout.Definition(package,key)["name"]=name;
    }
  }
  internal static void Burst(J package,int energy=60,int cooldown=720,int frames=60){
    var g=Motion(Domain,frames);
    // A functioning cast marker lets the workshop compile even before the
    // student connects the zone. It is also the clock for the field tests.
    g.Resource("爆发施放次数",1000);
    g.Chain(g.Entry("施放成功","begin"),g.Add("爆发施放次数",1));
    package["actor"]["energy"]=energy;
    Mount(package,"burst",g,frames,cooldown);
  }
  internal static void Table(J package){
    Plunge(package,false,120,22);Plunge(package,true,160,35);Roster(package);Burst(package);
  }

  static string Socket(string name)=>"socket."+ZoneId+"_"+name;
  static BlueprintNode ZoneCall(BlueprintDoc doc)=>doc.Nodes.FirstOrDefault(n=>n.Type=="skillGroup"&&n.Key==ZoneId)
    ??throw new InvalidDataException("请先在爆发图中接入「创建领域」组。");
  static BlueprintNode PointInZone(BlueprintDoc doc)=>doc.Nodes.FirstOrDefault(n=>n.Type=="skillRange")
    ??throw new InvalidDataException("未找到结界的范围查询，请打开源图检查。");
  internal static void Zone(J package,int duration=300,double radius=6,int anchor=0){
    var doc=Read(package,"burst");var g=SkillCanvas.LessonPart(doc);
    var call=doc.Nodes.FirstOrDefault(n=>n.Type=="skillGroup"&&n.Key==ZoneId);
    if(call==null){
      call=ObjectGroups.Make(true,new(470,100),ZoneId);
      ObjectGroups.Install(doc,call);doc.Nodes.Add(call);
      g.Resource(Alive,1);
      var entry=doc.Nodes.FirstOrDefault(n=>n.Type=="skillEntry"&&n.Event=="begin")??g.Entry("施放成功","begin");
      g.Respond(entry,"then",call);
      Slot(g,Domain,call,Socket("slot"));
      Target(g,call,"active",Socket("objects"));
      var area=g.N("skillRange","结界半径",n=>{n.Text="circle";n.OffsetY=0;});
      g.Wire(area,call,Socket("area"),"area");
      g.Wire(call,g.Set(Alive,1));
      g.Wire(call,g.Set(Alive,0),"in",Socket("end"));
    }
    call.Overrides[ZoneId+"_duration"]=duration;
    call.Overrides[ZoneId+"_anchor"]=anchor;
    call.Overrides[ZoneId+"_scan"]=1;
    PointInZone(doc).BoxW=radius;
    Save(package,"burst",doc);
  }
  internal static void Pulses(J package,int first=30,int interval=60,double ratio=100){
    var doc=Read(package,"burst");var g=SkillCanvas.LessonPart(doc);
    var call=ZoneCall(doc);
    call.Overrides[ZoneId+"_first"]=first;call.Overrides[ZoneId+"_interval"]=interval;
    var table=Nodes(doc).FirstOrDefault(n=>n.Type=="talent");
    if(table==null){
      var pulse=Shot(g,Pulse,"cryo","burst",Talent(g,ratio),radius:6,icd:"normal");
      var probe=doc.Nodes.Last(n=>n.Type=="skillProbe");
      var edge=doc.Links.Single(e=>e.To.Node==probe.Id&&e.To.Port=="area");
      doc.Nodes.RemoveAll(n=>n.Id==edge.From.Node);
      edge.From=new(PointInZone(doc).Id,"area");
      var center=Part(g,"skillCenter","以结界为中心",n=>n.Text="object");
      g.Wire(center,probe,"center","setting");
      g.Respond(call,Socket("after"),pulse);
    }else table.Table=Enumerable.Range(0,15).Select(i=>(ratio+i*10)/100).ToList();
    Save(package,"burst",doc);
  }
  internal static void Share(J package,int em=80,string policy="sum"){
    var doc=Read(package,"burst");var g=SkillCanvas.LessonPart(doc);
    var call=ZoneCall(doc);
    var bind=doc.Nodes.FirstOrDefault(n=>n.Type=="bindFieldModifier");
    if(bind==null){
      bind=g.N("bindFieldModifier","绑定到当前成员",n=>n.Key="霜环");
      g.Wire(Mastery(g,em,"霜环精通"),bind,"effect","effect");
      g.Respond(call,Socket("enter"),bind);
    }else{
      var number=doc.Nodes.FirstOrDefault(n=>n.Type=="constant"&&n.Name=="霜环精通 · 基础量");
      if(number!=null)number.Value=em;
    }
    bind.Status=policy;
    Save(package,"burst",doc);
  }
  internal static void Relocate(J package,int after,bool enemy,double x,double y){
    // Test harness only. Inject a delayed coordinate change into a clone
    // instead of postprocessing the hit list or editing the student's role.
    var doc=Read(package,"burst");
    var g=SkillCanvas.LessonPart(doc);
    var move=g.N("skillMove","场景 · 移动到指定坐标",n=>{n.OffsetX=x;n.OffsetY=y;});
    Target(g,move,enemy?"enemies":"active");
    g.Chain(g.Entry("场景 · 延迟移动","begin"),g.Timer(after,"延迟进入或离开",move,"owner","场景位移"));
    Save(package,"burst",doc);
  }
}
