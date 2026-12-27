namespace Rotation;

sealed partial class AtomicActors {
  const string PalmBlade="裂空之风 · 末段追击",PalmSecond="复苏之风 · 击败回复",PalmShred="纠缠的信风 · 命中减抗",
    PalmGather="回转的怒风",PalmGuard="眷护的和风",PalmColor="风涡剑吸收元素",GustColor="风息激荡吸收元素",PalmSamples="风涡剑 · 元素检测",GustSamples="风息激荡 · 元素检测";
  static readonly string[] PalmPriority=["cryo","pyro","hydro","electro"];
  static void PalmTraits(J pkg){
    TalentFlags(pkg,("a1",PalmBlade),("c1",PalmGather),("c4",PalmGuard),("c6",PalmShred));
    OpeningStat(pkg,"c2","init","革新的旋风 · 充能提升","er",.16,0);
    var g=new SkillCanvas(PalmSecond);
    var defeat=Watch(g,"defeat","敌人被击败");
    var heal=g.Cmd("skillHealScaled","每秒回复生命上限的 2%",PalmSecond,value:Scale(g,g.Query("hp"),.02));
    var own=AllTrue(g,Property(g,defeat,"isSelf","source"),TypeIs(g,"skill","hold"),g.Op("not",Has(g,PalmSecond)));
    g.Chain(defeat,g.Test(own,"风涡剑击败且间隔已过"),HaltStatus(g,PalmSecond,300),PulseTask(g,"五次回复",60,60,5,heal,true));
    AddTalent(pkg,"a4",g);
  }
  // Each branch has its own ICD, element and multiplier. Only the first
  // matching carrier in the ordered sample selects the converted element.
  static BlueprintNode AbsorbedShot(SkillCanvas g,string key,string[] elements,Func<string,BlueprintNode> make){
    BlueprintNode shot=null;
    for(int i=elements.Length-1;i>=0;i--){
      var el=elements[i];
      shot=If(g,Same(g,key,i+1),"已吸收"+ActorOps.AuraName(el),make(el),shot);
    }
    return shot;
  }
  static BlueprintNode PalmScan(SkillCanvas g,bool burst,BlueprintNode moving=null,BlueprintNode x=null,BlueprintNode y=null,BlueprintNode bearing=null){
    string color=burst?GustColor:PalmColor,slot=burst?GustSamples:PalmSamples;
    var area=g.N("skillRange","检测可转化的元素",n=>{
      n.Text=burst?"box":"circle";n.BoxW=burst?2.5:3;n.BoxL=2.5;n.OffsetY=burst?-1.5:1.2;
    });
    BlueprintNode Found(string _,int i)=>Steps(g,g.Set(color,i),StopSample(g,slot));
    var scan=SampleAuras(g,area,PalmPriority,Found);
    if(moving!=null){
      var storm=g.N("skillRange","移动龙卷的转化检测",n=>{n.Text="box";n.BoxW=2.5;n.BoxL=2.5;});
      g.Data(x,storm,"offsetX");g.Data(y,storm,"offsetY");g.Data(bearing,storm,"rotation");
      scan=If(g,moving,"龙卷开始前进",SampleAuras(g,storm,PalmPriority,Found,"fixed"),scan);
    }
    return Slot(g,slot,PulseTask(g,"每 18 帧检测元素",burst?39:32,18,burst?18:7,scan));
  }
  void GustBurst(SkillCanvas root,CastData p){
    root.Resource(PalmShred,1);root.Resource(GustColor,4,0,false,true);
    var g=root.Cue("gust","风息激荡 · 放出龙卷",0,false,"storm","伤害与元素转化");
    var snapshot=Part(g,"skillCaptureStats","施放风息激荡时的面板");
    var first=p.Hits[0] with{Center="fixed"};
    const string eye="风息激荡 · 首击坐标",face="风息激荡 · 行进方向",start="风息激荡 · 释放帧",advance="风息激荡 · 前进距离";
    CastAnchor(root,eye);CastAnchor(root,face);
    root.Resource(start,10000000,0,false,true);root.Resource(advance,50,0,false,true);
    var target=Members(g,"primary");
    var tx=WindCoordinate(g,target,"x");var ty=WindCoordinate(g,target,"y");
    var actor=new AtomicEffects(g);
    var dx=g.Op("subtract",tx,actor.ActiveStat("x","施放者横坐标"));
    var dy=g.Op("subtract",ty,actor.ActiveStat("y","施放者纵坐标"));
    var distance=g.Op("sqrt",g.Op("add",g.Op("multiply",dx,dx),g.Op("multiply",dy,dy)),null,"与主目标的距离");
    BlueprintNode Dir(BlueprintNode delta,int fallback)=>g.Choose(g.Op("gt",distance,g.Const(0)),
      g.Op("divide",delta,g.Op("max",distance,g.Const(1e-8))),g.Const(fallback),"锁定初始方向");
    var save=Seq(g,StoreCastPoint(g,eye,tx,ty),StoreCastPoint(g,face,Dir(dx,0),Dir(dy,1)));
    var move=Param(g,"advance","龙卷前进距离","首击至末击均匀前进的总距离，单位米，0 至 50。默认 0，在主目标初始位置定点释放。");
    var length=g.Op("min",g.Const(50),g.Op("max",g.Const(0),move));
    var launch=Steps(g,g.Write(start,g.N("frame","施放帧")),g.Write(advance,length),save);
    var elapsed=g.Op("subtract",g.N("frame","当前帧"),g.Get(start));
    var duration=g.Const(30*(p.Hits.Count-1),"首末击相隔帧数");
    var since=g.Op("max",g.Const(0),g.Op("subtract",elapsed,g.Const(first.Delay)),"首击后经过帧数");
    var moving=AllTrue(g,Is(g,advance),g.Op("ge",elapsed,g.Const(first.Delay)));
    var bearing=g.Op("bearing",CastPoint(g,face,"X"),CastPoint(g,face,"Y"),"龙卷朝向");
    BlueprintNode AtFrame(BlueprintNode frame)=>g.Op("multiply",g.Get(advance),g.Op("divide",g.Op("min",frame,duration),duration),"当前前进距离");
    BlueprintNode Coord(string axis,BlueprintNode path,double back=0){
      var s=back==0?path:g.Op("subtract",path,g.Const(back));
      return g.Op("add",CastPoint(g,eye,axis),g.Op("multiply",CastPoint(g,face,axis),s),"龙卷 "+axis);
    }
    var now=AtFrame(since);
    var pull=Vacuum(g,"风息激荡 · 沿途牵引",first.Delay+1,duration,Coord("X",now),Coord("Y",now),5,g.Const(1,"内圈半径"),
      (w,i)=>new(g.Const(7,"强度"),g.Const(.5,"衰减"),null,g.Op("le",w,g.Const(100),"可牵引重量")));
    void Reduce(BlueprintNode hit,string el){
      var debuff=Shred(g,PalmShred+" · "+ActorOps.AuraName(el),el,g.Const(-.2),600);
      g.Respond(hit,"contact",If(g,Is(g,PalmShred),"六命 · 降低实际目标抗性",debuff));
    }
    var wind=g.N("skillRepeat","龙卷 · 九次风伤",n=>n.Num=p.Hits.Count);
    var delay=g.Op("add",g.Const(first.Delay-30),Scale(g,wind,30),"命中帧");
    var path=AtFrame(g.Op("subtract",delay,g.Const(first.Delay),"各段风伤的行进帧数"));
    var anemo=ActionHit(g,Title(2),first,"burst","风息激荡",flightFrames:delay,stored:snapshot,
      offsetX:Coord("X",path,1.5),offsetY:Coord("Y",path,1.5),rotation:bearing);
    Reduce(anemo,"anemo");g.Wire(wind,anemo,"in","each");
    var additional=AbsorbedShot(g,GustColor,PalmPriority,el=>{
      var h=first with{Element=el,Width=2.5,Length=2.5,Y=-1,Delay=0,Units=2,ICD="none",Rate=[..AtomicGrowth.Talent(id,2,0)]};
      var shot=ActionHit(g,"风息激荡 · "+ActorOps.AuraName(el),h,"burst","附加伤害",stored:snapshot,
        offsetX:Coord("X",now,1),offsetY:Coord("Y",now,1),rotation:bearing);
      Reduce(shot,el);return shot;
    });
    var extra=PulseTask(g,"跟随龙卷的转化伤害",first.Delay,30,p.Hits.Count,additional);
    extra.KeepOrder=true; // Reserve the cast order before later actions can submit simultaneous hits.
    var scan=PalmScan(g,true,moving,Coord("X",now,1.5),Coord("Y",now,1.5),bearing);
    g.Chain(snapshot,Seq(g,launch,Steps(g,wind,extra,pull,scan)));
  }
  static BlueprintNode PalmTicks(SkillCanvas g){
    var ticks=Param(g,"hold_ticks","长按切割次数","1 至 6，优先于长按选项。");
    var hold=g.Op("eq",Param(g,"hold","长按风涡剑","1 表示长按至最大切割次数。"),g.Const(1));
    var fallback=g.Choose(hold,g.Const(6),g.Const(0));
    return g.Choose(g.Op("gt",ticks,g.Const(0)),g.Op("min",ticks,g.Const(6)),fallback,"实际切割次数");
  }
  static BlueprintNode PalmEnd(SkillCanvas g,BlueprintNode ticks){
    var extra=g.Choose(g.Op("ge",ticks,g.Const(2)),g.Const(26),g.Const(21),"两次切割后增加 5 帧");
    return g.Op("add",Scale(g,ticks,15),extra,"风涡剑爆发帧");
  }
  void PalmSkill(SkillCanvas root,CastData p){
    root.Resource(PalmColor,4,0,false,true);
    FlagInputs(root,PalmGather,PalmGuard);
    root.Wire(root.Entry("眷护的和风 · 施放期间抗打断","init"),StancePoise(root,PalmGuard,50,InTime(root,PalmGuard)));
    var guard=root.Cue("breeze","四命 · 风涡剑期间减伤",0,false,"vortexGuard","减伤和牵引");
    var guardTime=PalmTicks(guard);
    var until=guard.Choose(guard.Op("gt",guardTime,guard.Const(0)),PalmEnd(guard,guardTime),guard.Const(34));
    var protect=Status(guard,PalmGuard,34);guard.Data(until,protect,"duration");
    If(guard,Is(guard,PalmGuard),"四命 · 施放风涡剑",protect);
    var before=Watch(root,"incoming","在场期间受击");
    var allow=AllTrue(root,InTime(root,PalmGuard),Property(root,before,"isSelf","target"),
      root.Op("not",TypeIs(root,"bloom","bountiful","burgeon","hyperbloom")));
    root.Chain(before,root.Test(allow,"风涡剑持续期间，排除草原核自伤"),root.Cmd("skillHitTaken","降低受到的伤害 10%",value:root.Const(-.10)));
    var pull=root.Cue("palmPull","一命 · 牵引面前的敌人与物体",0,false,"vortexGuard","减伤和牵引");
    var times=PalmTicks(pull);
    var length=pull.Choose(pull.Op("gt",times,pull.Const(0)),PalmEnd(pull,times),pull.Const(34));
    var vortex=Vacuum(pull,"风涡剑 · 每帧牵引",1,length,FacingPoint(pull,"x",1.2),FacingPoint(pull,"y",1.2),5,pull.Const(.5,"内圈半径"),
      (w,i)=>new(pull.Const(4,"强度"),pull.Const(2,"衰减"),null,
        pull.Op("or",pull.Op("lt",i,pull.Const(66)),pull.Op("le",w,pull.Const(100)),"最大切割只牵引重量不超过 100 的目标")));
    If(pull,Is(pull,PalmGather),PalmGather,vortex);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    bool girl=id=="lumineanemo";
    var count=PalmTicks(root);
    var released=PalmEnd(root,count);
    var holding=root.Op("gt",count,root.Const(0));
    void Timing(string port,int press,int tail)=>root.Data(root.Choose(holding,root.Op("add",released,root.Const(tail)),root.Const(press)),motion,port);
    Timing("queue",p.Queue,0);Timing("length",p.Length,girl?30:44);Timing("cooldownDelay",p.CDAt,-5);
    foreach(var (key,t) in p.Frames)Timing("after_"+key,t,key switch{"swap"=>girl?29:35,"attack"=>girl?29:44,_=>0});
    root.Data(root.Choose(root.Op("ge",count,root.Const(2)),root.Const(480),root.Const(300),"长按两次切割延长冷却"),motion,"cooldown");
    string Stage(bool wave,bool max)=> (wave?"wave":"cut")+(max?"Full":"Initial");
    foreach(bool wave in new[]{false,true})foreach(bool max in new[]{false,true}){
      string label=(max?"最大":"初始")+(wave?"爆风":"切割");
      var sub=root.Group(Stage(wave,max),label+"与附加伤害");
      int row=(wave?4:0)+(max?2:0);
      var data=p.Hits[0] with{Delay=0,Snapshot=0,Rate=[..AtomicGrowth.Talent(id,1,row)]};
      if(!wave)data=data with{Width=1.7,Shape="circle",Angle=360,Y=1.2,Kind="slash"};
      string tag=wave?"skill":"hold";
      var anemo=ActionHit(sub,label,data,tag,label);
      if(wave&&max)DrawParticles(sub,anemo,"anemo",3,.33,36);
      if(wave&&!max)FirstResponse(sub,anemo,sub.Cmd("skillParticle","生成两颗风微粒","点按产球",2,configure:n=>{
        n.Element="anemo";n.ICD=36;n.Hitlag=true;
      }));
      var follow=AbsorbedShot(sub,PalmColor,PalmPriority,el=>{
        var extra=data with{Element=el,Width=!wave&&max?3.6:data.Width,Kind="none",IcdTag="ElementalArt"+char.ToUpperInvariant(el[0])+el[1..],
          Rate=[..AtomicGrowth.Talent(id,1,row+1)]};
        return ActionHit(sub,label+" · "+ActorOps.AuraName(el),extra,tag,"附加伤害");
      });
      sub.Wire(anemo,follow);
    }
    var g=root.Cue("vortex","风涡剑 · 点按与长按",0,false,"wind","切割与爆风");
    var press=ActionHit(g,Title(1),p.Hits[0],"skill","点按风涡剑");
    SpellParticle(g,press,0,"anemo");
    var n=PalmTicks(g);
    var cuts=new List<BlueprintNode>();
    for(int i=0;i<6;i++){
      var at=31+15*i+(i>=2?5:0);
      var timer=g.Timer(at,"第 "+(i+1)+" 次切割",g.Invoke(Stage(false,i>=2)),"independent");
      cuts.Add(If(g,g.Op("gt",n,g.Const(i)),"持续长按",timer));
    }
    var end=PalmEnd(g,n);
    var waveTimer=g.Timer(116,"释放爆风",If(g,g.Op("ge",n,g.Const(2)),"至少切割两次",g.Invoke(Stage(true,true)),g.Invoke(Stage(true,false))),"independent");
    g.Data(end,waveTimer,"delay");
    var sample=PalmScan(g,false);
    g.Data(g.Op("floor",g.Op("divide",end,g.Const(18))),sample,"count");
    var hold=ChainParts(g,[..cuts,waveTimer,sample]);
    If(g,g.Op("gt",n,g.Const(0)),"长按风涡剑",hold,press);
  }
}
