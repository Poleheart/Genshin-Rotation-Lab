namespace Rotation;

sealed partial class AtomicActors {
  const string MapleA1="相闻之剑法",MapleC1="千早振冷却缩短与重置",MapleC2="山岚残芯",MapleC6="血赤叶红",
    MapleQ="流风秋野",MapleE="千早振吸收元素",MapleTrigger="开启风元素附魔",MapleDrop="乱岚拨止起跳类型";
  static readonly string[] WindOrder=["pyro","hydro","electro","cryo"];
  static void MapleTraits(J pkg){
    TalentFlags(pkg,("a1",MapleA1),("c1",MapleC1),("c2",MapleC2));
    var g=new SkillCanvas("风物之诗咏");
    var p=new AtomicEffects(g);
    var rx=Watch(g,"reaction","扩散或星扩散");
    var swirl=g.N("eventKey","扩散",n=>n.Key="swirl");
    BlueprintNode branch=null;
    foreach(string el in WindOrder){
      var key="风物之诗咏 · "+ActorOps.AuraName(el);
      g.Resource(key,9999).Real=true;
      var match=g.Op("and",swirl,p.MatchElement(rx,"reactedElement",el));
      if(el=="cryo")match=g.Op("or",match,g.N("eventKey","星扩散",n=>n.Key="stellarswirl"));
      var bonus=GiveStat(g,key,el+"%",Scale(g,g.Get(key),.0004,"每点精通提高 0.04%"),480,"team");
      bonus.Shared=true;
      var grant=Steps(g,g.Test(g.Op("not",Has(g,key)),"每种元素每帧一次"),Status(g,key,1),g.Write(key,p.Actor("nonExtra","em")),bonus);
      branch=If(g,match,"扩散"+ActorOps.AuraName(el),grant,branch);
    }
    g.Chain(rx,g.Test(OwnSource(g,rx),"自己触发"),branch);
    AddTalent(pkg,"a4",g);
    // Check the initial energy before the delayed particles arrive.
    var four=new SkillCanvas("大空幻法");
    var low=four.Op("lt",new AtomicEffects(four).Actor("energy"),four.Const(45),"当前元素能量不足 45");
    var amount4=four.Choose(HeldCast(four),four.Const(4),four.Const(3),"长按与点按的回复量");
    four.Chain(four.Entry("施放千早振","preSkill"),four.Test(low),four.Cmd("skillEnergy","回复元素能量","大空幻法",value:amount4));
    AddTalent(pkg,"c4",four);
    var red=new SkillCanvas(MapleC6);
    red.Resource(MapleTrigger,999999);
    var start=red.Entry("战技或爆发开启附魔","change",variable:MapleTrigger);
    var infuse=red.Cmd("skillInfuse","风元素附魔",MapleC6,configure:n=>{n.Element="anemo";n.HitTag="any";n.Duration=300;});
    var amount=Scale(red,red.Query("em"),.002,"精通转为普攻、重击及下落伤害加成");
    red.Chain(start,infuse,AttackBuff(red,"风附魔 · 普攻","dmg%","normal",amount,300),
      AttackBuff(red,"风附魔 · 重击","dmg%","charge",amount,300),AttackBuff(red,"风附魔 · 下落","dmg%","plunge",amount,300));
    AddTalent(pkg,"c6",red);
  }
  static BlueprintNode MapleScan(SkillCanvas g,bool burst,bool held=false){
    string attr=burst?MapleQ:MapleE,key=attr+" · 检测";
    var area=g.N("skillRange","检测元素的范围",n=>{n.Text="circle";n.BoxW=burst?8:held?9:5;n.OffsetY=burst?1:0;});
    var scan=SampleAuras(g,area,WindOrder,(_,i)=>Steps(g,g.Set(attr,i),StopSample(g,key)));
    return Slot(g,key,PulseTask(g,"优先火、水、雷、冰",burst?81:1,burst?18:6,burst?17:held?5:1,scan));
  }
  static BlueprintNode MaplePull(SkillCanvas g,bool hold,string center){
    var x=CastPoint(g,center,"X");var y=CastPoint(g,center,"Y");
    BlueprintNode Weight(BlueprintNode w)=>g.Op("le",w,g.Const(150),"重量不超过 150");
    if(!hold)return Vacuum(g,"点按千早振 · 吸引敌人",11,g.Const(30,"牵引帧数"),x,y,6,g.Const(.5),
      (w,i)=>new(g.Const(4),g.Const(2),null,Weight(w)),reverse:true);
    var windup=Vacuum(g,"蓄力时 · 向内圈聚拢",1,g.Const(32,"蓄力牵引帧数"),x,y,10,g.Const(3),
      (w,i)=>new(g.Const(3.5),g.Const(2),null,Weight(w)),reverse:true);
    var after=Vacuum(g,"长按松手 · 按敌人重量牵引",34,g.Const(30,"松手后牵引帧数"),x,y,10,null,
      (w,i)=>{
        var large=g.Op("ge",w,g.Const(100),"大型目标");
        return new(g.Choose(large,g.Const(20),g.Const(10),"牵引强度"),g.Choose(large,g.Const(4),g.Const(3),"距离衰减"),
          null,Weight(w),g.Choose(large,g.Const(1),g.Const(1.2),"停留半径"));
      },reverse:true);
    return Seq(g,windup,after);
  }
  static BlueprintNode MaplePosition(SkillCanvas g,string center){
    CastAnchor(g,center);
    var front=new AtomicEffects(g);
    return StoreCastPoint(g,center,front.ActiveStat("x","起跳横坐标"),front.ActiveStat("y","起跳纵坐标"));
  }
  void MapleSkill(SkillCanvas g,BlueprintNode m,CastData data){
    const string center="千早振 · 起跳位置";
    var place=MaplePosition(g,center);
    FlagInputs(g,MapleA1,MapleC1);g.Resource(MapleE,4);g.Resource(MapleTrigger,999999);
    var hold=HeldCast(g);
    var glide=g.Op("gt",Param(g,"glide_cancel","滑翔取消","1 表示开伞取消，不能直接接乱岚拨止。"),g.Const(0));
    BlueprintNode Pair(int press,int held)=>g.Choose(hold,g.Const(held),g.Const(press));
    void Timing(string key,int press,int held,int fast,int slow){
      if(key.StartsWith("after_"))m.Timing.Cancel.TryAdd(key[6..],data.Length);
      g.Data(g.Choose(glide,Pair(fast,slow),Pair(press,held),"滑翔与常规衔接"),m,key);
    }
    Timing("length",77,175,69,160);Timing("queue",24,58,59,155);
    Timing("after_high_plunge",24,58,69,160);Timing("after_attack",77,175,69,158);Timing("after_burst",77,175,61,159);
    Timing("after_dash",77,175,61,160);Timing("after_jump",77,175,59,160);Timing("after_swap",77,175,60,155);
    g.Data(Pair(8,31),m,"cooldownDelay");
    g.Data(g.Choose(Is(g,MapleC1),Pair(324,486),Pair(360,540)),m,"cooldown");
    BlueprintNode Launch(bool longWind){
      var h=data.Hits[0];
      if(longWind)h=h with{Width=9,Delay=33,Units=2,Rate=AtomicGrowth.Talent(id,1,0)};
      var launch=ActionHit(g,longWind?"千早振 · 长按":"千早振 · 点按",h,"skill","千早振");
      FirstResponse(g,launch,g.Cmd("skillParticle","生成风元素微粒","战技产球",longWind?4:3,configure:n=>{n.Element="anemo";n.ICD=12;n.Hitlag=true;}));
      return Steps(g,launch,g.Timer(h.Delay,"六命附魔",g.Add(MapleTrigger,1),"independent"),
        Seq(g,MaplePull(g,longWind,center),If(g,Is(g,MapleA1),"下落附带转化伤害",MapleScan(g,false,longWind))));
    }
    g.Chain(g.Entry("施放千早振","begin"),g.Set(MapleE,0),Seq(g,place,If(g,hold,"按施放方式选择",Launch(true),Launch(false))));
  }
  void MapleBurst(SkillCanvas g,CastData data){
    FlagInputs(g,MapleC1,MapleC2);g.Resource(MapleQ,4,0,false,true);g.Resource(MapleTrigger,999999);
    var reset=If(g,Is(g,MapleC1),"一命 · 重置千早振",g.Cmd("skillResetCD","重置战技冷却","skill"));
    var first=ActionHit(g,"万叶之一刀",data.Hits[0],"burst","一刀");
    g.Chain(g.Entry("万叶之一刀","begin"),first,MapleScan(g,true),reset);
    var body=g.Cue("field","留存流风秋野的伤害面板",81,true,"field","流风秋野");
    var saved=Part(body,"skillCaptureStats","领域开启时留存面板");
    var each=Iterate(body,Members(body,"team"),"逐名选择施放者与当前前台");
    var pass=body.Op("or",Property(body,each,"isSelf","object"),Property(body,each,"isActive","object"));
    var buff=GiveStat(body,MapleC2,"em",body.Const(200),60);
    Target(body,buff,"current");
    body.Wire(each,If(body,pass,"自身或当前前台",buff),"in","each");
    var share=PulseTask(body,"二命 · 每半秒刷新精通",0,30,18,each);
    var wind=data.Hits[1] with{At=0};
    var absorbed=AbsorbedShot(body,MapleQ,WindOrder,el=>
      ActionHit(body,"流风秋野 · "+ActorOps.AuraName(el),wind with{Element=el,Rate=AtomicGrowth.Talent(id,2,0)},"burst","转化伤害",stored:saved));
    var dot=ActionHit(body,"流风秋野",wind,"burst","风元素伤害",stored:saved);
    var tick=PulseTask(body,"每 117 帧造成一次领域伤害",57,117,5,Seq(body,absorbed,dot));
    var trigger=body.Timer(2,"斩击后 · 开启五轮持续伤害",Steps(body,tick,body.Add(MapleTrigger,1)),"independentCharacter");
    body.Chain(saved,trigger,If(body,Is(body,MapleC2),"二命 · 山岚残芯",share));
  }
  static void MapleFall(SkillCanvas g,BlueprintNode m,StepData step){
    g.Resource(MapleE,4);g.Resource(MapleDrop,2,0,false,true);
    var skill=g.Op("gt",g.Query("priorAction","skill"),g.Const(0));
    var held=g.Op("not",g.Op("eq",g.Query("priorArg","hold"),g.Const(0)));
    var valid=g.Op("eq",g.Query("priorArg","glide_cancel"),g.Const(0));
    var plunge=g.Op("and",skill,valid,"千早振后未滑翔取消");
    g.Data(plunge,m,"airPass");
    const string eye="乱岚拨止 · 风穴位置";
    var position=MaplePosition(g,eye);
    var whirl=Vacuum(g,"乱岚拨止 · 落地风穴",37,g.Const(180,"风穴持续帧数"),CastPoint(g,eye,"X"),CastPoint(g,eye,"Y"),6,g.Const(.5),
      (w,i)=>new(g.Const(4),g.Const(1),null,g.Op("le",w,g.Const(150),"可牵引重量")));
    whirl.ParallelCycle=true;
    g.Data(g.Choose(held,g.Const(42),g.Const(37),"坠地后的下一帧"),whirl,"first");
    g.Chain(g.Entry("记录下落来源","begin"),g.Write(MapleDrop,g.Choose(plunge,g.Choose(held,g.Const(2),g.Const(1)),g.Const(0))),
      If(g,plunge,"仅乱岚拨止留下风穴",Seq(g,position,whirl)));
    void At(string key,int tap,int hold,int normal){
      var special=g.Choose(held,g.Const(hold),g.Const(tap));
      g.Data(g.Choose(plunge,special,g.Const(normal)),m,key);
    }
    At("length",55,61,step.Length);At("queue",43,48,step.Queue);
    foreach(var (key,t) in step.Frames){
      int tap=key switch{"dash"=>43,"jump" or "swap"=>50,_=>55};
      int hold=key switch{"skill" or "burst"=>60,"dash"=>48,"jump"=>55,"swap"=>54,_=>61};
      At("after_"+key,tap,hold,t);
    }
  }
  BlueprintNode MapleFallHit(SkillCanvas g,HitData h,BlueprintNode normal,bool collision){
    var frame=g.Choose(Same(g,MapleDrop,2),g.Const(41),g.Const(36),"战技下落命中帧");
    var when=collision?g.Op("subtract",frame,g.Const(6)):frame;
    var shape=h with{Element="anemo",NoInfusion=true,Y=collision?1:.5,Width=collision?1:4.5};
    var special=ActionHit(g,collision?"乱岚拨止 · 下落期间":"乱岚拨止",shape,"plunge","战技下落",snapshotFrames:when);
    if(!collision){
      var elemental=AbsorbedShot(g,MapleE,WindOrder,el=>ActionHit(g,MapleA1+" · "+ActorOps.AuraName(el),
        shape with{Element=el,Poise=20,Rate=[]},"plunge","额外元素伤害",snapshotFrames:g.Op("subtract",frame,g.Const(1)),rate:g.Const(2)));
      special=Steps(g,special,Seq(g,elemental,g.Set(MapleE,0)));
    }
    return If(g,Is(g,MapleDrop),"千早振后改用乱岚拨止",special,normal);
  }
}
