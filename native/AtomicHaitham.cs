namespace Rotation;

// The three hit counters are independent signals. A1 publishes the gain
// before the contact that may launch a projection, even on the first plunge.
sealed partial class AtomicActors {
  const string Mirrors="琢光镜",Request="生成琢光镜",NormalContact="普通重击与下落命中",
    SharpContact="重击与下落命中",ProjectionContact="光幕攻击命中",LossTask="琢光镜自然消失",
    DamageEM="殊境与光幕的精通转化率",OverLimit="溢出琢光镜";
  static void MirrorInputs(SkillCanvas g,bool extra){
    g.Resource(Mirrors,3);
    g.Resource(NormalContact,99999);
    if(extra)g.Resource(SharpContact,99999);
  }
  static void MirrorHit(SkillCanvas g,BlueprintNode snapshot,BlueprintNode launch,string tag){
    var el=g.N("menuValue","琢光镜 · 草元素",n=>MenuCatalog.Configure(n,"attack/element","dendro"));
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(Is(g,Mirrors),snapshot,"snapshotWhen");
    var contact=g.Add(NormalContact,1);
    g.Wire(launch,tag=="normal"?contact:Steps(g,g.Add(SharpContact,1),contact),"in","contact");
  }
  static BlueprintNode HaltStatus(SkillCanvas g,string title,int frames){
    var start=Status(g,title,frames);start.Hitlag=true;return start;
  }
  static BlueprintNode HasFront(SkillCanvas g){
    var owner=g.N("eventData","蓝图持有者",n=>n.Text="recipient");
    return Property(g,owner,"isActive","value");
  }
  static BlueprintNode MirrorBonus(SkillCanvas g){
    var bonus=Scale(g,g.Op("multiply",g.Query("em"),g.Get(DamageEM),"精通转化"),.001,"每千点元素精通的加成");
    return g.Op("min",bonus,g.Const(1,"提升上限"),"谜林道破 · 伤害提升");
  }
  void MirrorTraits(J pkg){
    void Trait(string slot,SkillCanvas g){
      ActorLayout.Definition(pkg,slot)["name"]=g.Doc.Name;
      Bind(pkg,slot,g);
    }
    var a1=new SkillCanvas("四因订顽");
    a1.Resource(SharpContact,99999);a1.Resource(Request,3);
    const string cd="四因订顽触发间隔";
    a1.Chain(a1.Entry("重击或下落攻击命中","change",variable:SharpContact),
      a1.Test(a1.Op("le",a1.Query("status",cd),a1.Const(0)),"间隔已过"),
      Status(a1,cd,720),a1.Set(Request,1));
    Trait("a1",a1);
    var a4=new SkillCanvas("谜林道破");
    a4.Resource(DamageEM,1);
    a4.Chain(a4.Entry("固有天赋生效","init"),a4.Set(DamageEM,1));
    Trait("a4",a4);

    var g=new SkillCanvas("琢光镜 · 光幕攻击");
    g.Resource(Mirrors,3).Exposed=true;g.Resource(Request,3);g.Resource(NormalContact,99999);
    g.Resource(ProjectionContact,99999);g.Resource(DamageEM,1);g.Resource(OverLimit,3);
    var lose=g.Group("loss","减少一枚琢光镜");lose.Add(Mirrors,-1);
    var timer=g.Timer(233,"下一枚自然消失",g.Invoke("loss"),"owner",LossTask);
    var total=g.Op("add",g.Get(Mirrors),g.Get(Request),"增加后的总数");
    var excess=g.Op("max",g.Const(0),g.Op("subtract",total,g.Const(3,"持有上限")),"溢出数量");
    var restart=g.Op("or",g.Op("eq",g.Get(Mirrors),g.Const(0)),g.Op("gt",excess,g.Const(0)),"首次或溢出时重置计时");
    g.Chain(g.Entry("生成请求","change",variable:Request),g.Test(Is(g,Request),"本次生成数量大于零"),
      g.Write(OverLimit,excess),Seq(g,If(g,restart,"重置计时",timer),
        Steps(g,g.Change(Mirrors,g.Get(Request)),g.Set(Request,0),g.Set(OverLimit,0))));
    var reducing=g.Op("and",Is(g,Mirrors),g.Op("lt",g.Clock("difference"),g.Const(0)),"减少后仍有镜");
    g.Chain(g.Entry("琢光镜变化","change",variable:Mirrors),g.Test(reducing,"继续自然消失"),timer);
    g.Chain(g.Entry("退出前台","swap"),g.Cmd("skillDropTask","取消自然消失",LossTask),g.Set(Mirrors,0));

    const string pulse="光幕攻击触发间隔";
    for(int i=1;i<=3;i++)Projection(g.Group("projection"+i,i+" 枚琢光镜 · 光幕攻击"),i);
    var aim=If(g,g.Op("eq",g.Get(Mirrors),g.Const(3)),"三枚",g.Invoke("projection3"),
      If(g,g.Op("eq",g.Get(Mirrors),g.Const(2)),"两枚",g.Invoke("projection2"),g.Invoke("projection1")));
    g.Chain(g.Entry("攻击命中","change",variable:NormalContact),g.Test(Is(g,Mirrors),"持有琢光镜"),
      g.Test(HasFront(g),"本人在场"),g.Test(g.Op("not",Has(g,pulse)),"光幕攻击就绪"),HaltStatus(g,pulse,96),aim);
    Trait("innate",g);
    var c1=new SkillCanvas("直观");
    ActorLayout.AddCons(pkg,1);c1.Resource(ProjectionContact,99999);
    const string interval="直观触发间隔";
    c1.Chain(c1.Entry("光幕攻击命中","change",variable:ProjectionContact),c1.Test(c1.Op("not",Has(c1,interval)),"直观就绪"),
      c1.Cmd("skillReduce","缩短元素战技冷却","skill",72),HaltStatus(c1,interval,60));
    Trait("c1",c1);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
  }
  void Projection(SkillCanvas g,int count){
    int[] frames=count switch{1=>[39],2=>[28,37],_=>[32,41,51]};
    int snapshot=count switch{1=>20,2=>22,_=>26};
    var area=g.N("skillRange","光幕攻击范围",n=>{
      n.Text=count switch{1=>"box",2=>"fan",_=>"circle"};
      n.BoxW=count switch{1=>7,2=>5.5,_=>4};
      n.BoxL=count==1?3:1;n.Value=count==2?180:360;
      n.OffsetY=count switch{1=>0,2=>-.1,_=>4};
    });
    var probe=Part(g,"skillProbe","判定光幕命中");g.Wire(area,probe,"area","area");
    var damage=Part(g,"skillDamage","光幕攻击",n=>{
      n.Text="光幕攻击 · "+count+" 枚琢光镜";n.Element="dendro";n.HitTag="skill";
      n.StrikeKind=count==3?"spear":"slash";
    });
    g.Data(SkillRate(g,2,"光幕攻击 · 攻击力倍率"),damage);
    g.Data(g.Op("multiply",SkillRate(g,3,"光幕攻击 · 元素精通倍率"),g.Query("em"),"精通附加值"),damage,"flat");
    var bonus=g.Cmd("skillHitStat","结算前按当前精通追加增伤",value:MirrorBonus(g),configure:n=>n.Stat="dmg%");
    var aura=Part(g,"skillAura","草元素附着",n=>{n.Shared=true;n.Value=1;});
    g.Wire(Part(g,"skillICD","光幕攻击附着组",n=>n.HitTag="projection"),aura,"icd","setting");
    var snap=Part(g,"skillSnapshot","光幕快照",n=>n.Delay=snapshot);
    var particles=g.Cmd("skillParticle","生成草元素微粒","光幕攻击产球间隔",1,configure:n=>{n.Element="dendro";n.ICD=90;n.Hitlag=true;});
    var contact=Steps(g,g.Add(ProjectionContact,1),particles);
    var chain=new List<BlueprintNode>();
    BlueprintNode delta=null;
    if(count<3){
      var draw=g.N("draw","光幕方向",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
      chain.Add(draw);
      var right=g.Op("lt",draw,g.Const(.5,"向右概率"),"是否向右");
      delta=g.Choose(right,g.Const(count==1?1:-2,"向右偏移帧"),g.Const(0,"向左"),"方向偏移帧");
    }
    for(int i=0;i<count;i++){
      int mark=frames[i];
      var launch=Part(g,"skillLaunch","光幕攻击 · 第 "+(i+1)+" 击");
      var flight=Part(g,"skillFlight","第 "+(i+1)+" 击命中帧",n=>{n.Text="delay";n.Delay=mark;});
      if(delta!=null)g.Data(g.Op("add",g.Const(mark,"向左命中帧"),delta,"实际命中帧"),flight,"delay");
      StrikeNodes.Show(launch,"flight");StrikeNodes.Show(launch,"snapshot");
      g.Wire(flight,launch,"flight","setting");g.Wire(snap,launch,"snapshot","setting");
      g.Wire(probe,launch,"probe","probe");g.Wire(damage,launch,"damage","damage");
      g.Wire(launch,bonus,"in","before");
      g.Wire(aura,launch,"aura","aura");g.Wire(launch,contact,"in","contact");
      chain.Add(launch);
    }
    g.Chain(chain.ToArray());
  }
}
