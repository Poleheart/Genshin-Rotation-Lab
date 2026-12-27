namespace Rotation;

// All exercises produce standard workshop packages. Runtime behavior is
// described exclusively by editable nodes, timeline entries and wiring.
sealed partial class FrostGraphs : Adaptation {
  internal const string SealName="霜印", FrostName="霜印 · 练习";
  internal static async Task<J> Blank(){
    var package=await ActorLibrary.Blank();
    var actor=package["actor"];
    actor["name"]=FrostName;
    actor["charges"]=2;
    actor["stamina"]=30;
    actor["energy"]=60;
    return package;
  }

  internal static IEnumerable<BlueprintNode> Nodes(BlueprintDoc graph)=>
      graph.Nodes.Concat(graph.Groups.SelectMany(g=>g.Nodes));
  internal static IEnumerable<BlueprintLink> Links(BlueprintDoc graph)=>
      graph.Links.Concat(graph.Groups.SelectMany(g=>g.Links));
  internal static BlueprintDoc Read(J package,string slot){
    if(package?["sources"]?[slot] is not {} source)
      throw new InvalidDataException("请先挂载"+ActorLayout.Label(package,slot)+"。");
    return Blueprint.Parse(source.ToJsonString());
  }
  internal static void Mount(J package,string slot,SkillCanvas root,int frames=0,int cooldown=0){
    if(slot.Length==2&&slot[0]=='c'&&!ActorLayout.IsTrait(package,slot))ActorLayout.AddCons(package,slot[1]-'0');
    Bind(package,slot,root,frames,cooldown,true);
    if(ActorLayout.Definition(package,slot) is {} row)row["name"]=root.Doc.Name;
  }
  static SkillCanvas Motion(string name,int frames){
    var g=new SkillCanvas(name){WorldCues=true};g.Motion(frames-1,new());
    return g;
  }
  static BlueprintNode Talent(SkillCanvas g,double ratio=180,double growth=10,string label="天赋倍率")=>
      g.N("talent",label,n=>n.Table=Enumerable.Range(0,15).Select(k=>(ratio+k*growth)/100d).ToList());

  // S2 uses a low-power physical probe until the student supplies both
  // requests. The skill timeline is the only execution entry.
  internal static void ActionStem(J package,string slot="skill",string name="凝霜",int frames=60,int time=20){
    var root=Motion(name,frames);
    var g=root.Cue("contact","发射时点",time);
    var target=Members(g,"enemies");
    Shot(g,"校准命中","physical","skill",g.Const(.01,"探针 · 1%"),targets:target,radius:0);
    Mount(package,slot,root,frames,360);
  }
  internal static void Radius(J package,double radius){
    var doc=Read(package,"skill");
    var group=doc.Groups.FirstOrDefault(a=>a.Nodes.Any(x=>x.Type=="skillProbe"));
    var nodes=group?.Nodes??doc.Nodes;
    var links=group?.Links??doc.Links;
    var probe=nodes.FirstOrDefault(n=>n.Type=="skillProbe")??throw new InvalidDataException("请先放置「判定命中」。");
    var source=links.FirstOrDefault(x=>x.To.Node==probe.Id&&x.To.Port=="area");
    var area=nodes.FirstOrDefault(x=>x.Id==source?.From.Node);
    if(area==null){
      area=StrikeNodes.Make("skillRange",Blueprint.NewNodeId(),"圆形范围",probe.X-326,probe.Y+375);
      nodes.Add(area);
      links.Add(new(){Id=Blueprint.NewLinkId(),From=new(area.Id,"area"),To=new(probe.Id,"area")});
    }
    if(area.Type!="skillRange")throw new InvalidDataException("范围来自组接口，请打开源图修改对应输入。");
    area.BoxW=radius;area.OffsetY=0;area.Text="circle";
    StrikeMigration.Space(nodes);
    ActorLibrary.Bind(package,"skill",doc);
  }

  internal static void Request(J package,double ratio=180,double growth=10,string element="cryo",string tag="skill",double units=1){
    var doc=Read(package,"skill");
    var group=doc.Groups.FirstOrDefault(a=>a.Nodes.Any(x=>x.Type=="skillLaunch"));
    var nodes=group?.Nodes??doc.Nodes;
    var links=group?.Links??doc.Links;
    var emission=nodes.FirstOrDefault(n=>n.Type=="skillLaunch")??throw new InvalidDataException("未找到「发射攻击」。");
    BlueprintNode Supply(BlueprintNode to,string socket,string op,string label,string port,double dx,double dy){
      var edge=links.FirstOrDefault(x=>x.To.Node==to.Id&&x.To.Port==socket);
      var before=nodes.FirstOrDefault(x=>x.Id==edge?.From.Node);
      if(before?.Type==op)return before;
      if(before!=null&&before.Type!="constant")throw new InvalidDataException("该项已有自定义连线，请打开源图调整「"+to.Name+"」。");
      if(edge!=null){
        links.Remove(edge);
        if(before!=null&&!links.Any(l=>l.From.Node==before.Id))nodes.Remove(before);
      }
      var part=StrikeNodes.Make(op,Blueprint.NewNodeId(),label,to.X+dx,to.Y+dy);
      nodes.Add(part);links.Add(new(){Id=Blueprint.NewLinkId(),From=new(part.Id,port),To=new(to.Id,socket)});
      return part;
    }
    emission.Name="发射 · "+doc.Name;
    var damage=Supply(emission,"damage","skillDamage",doc.Name,"damage",-341,265);
    damage.Name=doc.Name;damage.Text=doc.Name;damage.Element=element;damage.HitTag=tag;
    var table=Supply(damage,"value","talent","战技天赋倍率","value",-330,0);
    table.Table=Enumerable.Range(0,15).Select(i=>(ratio+i*growth)/100).ToList();
    if(units>0){
      var aura=Supply(emission,"aura","skillAura","元素附着","aura",-341,900);
      aura.Element=element;aura.Value=units;aura.Shared=true;
    }else{
      var edge=links.FirstOrDefault(l=>l.To.Node==emission.Id&&l.To.Port=="aura");
      if(edge!=null){
        links.Remove(edge);
        if(!links.Any(l=>l.From.Node==edge.From.Node))nodes.RemoveAll(n=>n.Id==edge.From.Node&&n.Type=="skillAura");
      }
    }
    StrikeMigration.Space(nodes);
    ActorLibrary.Bind(package,"skill",doc);
  }

  internal static void Shift(J package,int frame){
    var graph=Read(package,"skill");
    var launch=graph.Tracks.SelectMany(t=>t.Events).FirstOrDefault(x=>graph.Groups.Any(g=>g.Id==x.Group&&g.Nodes.Any(n=>n.Type=="skillLaunch")))
      ??throw new InvalidDataException("未找到单次发射的时间轴事件。请在技能时间轴调整。");
    launch.Frame=frame;ActorLibrary.Bind(package,"skill",graph);
  }
  internal static async Task<J> Simple(){
    var package=await Blank();
    ActionStem(package);Radius(package,8);Request(package);
    return package;
  }
}
