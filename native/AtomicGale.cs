namespace Rotation;

sealed partial class AtomicActors {
  const string GaleFast="迅捷流风",GaleDouble="舍径求真",GaleLong="忘形炼智",GaleEnergy="明悟古符",
    GaleCharge="疾风示现 · 可用次数",GaleMode="疾风示现",GaleLock="妙道合真 · 间隔",GaleCollapse="风压坍陷",GaleEye="飓烈箭 · 命中坐标",GaleSix="妙道合真 · 命中坐标";
  void GaleTraits(J pkg){
    Hurricane(pkg);
    TalentFlags(pkg,("a1",GaleFast),("c1",GaleDouble),("c2",GaleLong),("c4",GaleEnergy));
    var g=new SkillCanvas("妙道合真");
    // The six-constellation trigger has a 180-frame cooldown and a separate center from aimed shots.
    CastAnchor(g,GaleSix,false);
    FlagInputs(g,GaleFast,GaleEnergy);
    var attack=Watch(g,"beforeHit","检查风元素攻击");
    var air=g.N("eventElement","风元素伤害",n=>n.Element="anemo");
    var crit=g.Cmd("skillHitStat","风元素暴击伤害提高",fallback:.4,configure:n=>n.Stat="cd");
    g.Chain(attack,g.Test(AllTrue(g,air,MarkOf(g,attack,WindPrayer)),"持有祈风之赐"),crit);
    var ev=Watch(g,"damage","场上角色造成伤害");
    var allowed=AllTrue(g,Property(g,ev,"isActive","source"),MarkOf(g,ev,WindPrayer),g.Op("not",Has(g,GaleLock)),
      g.Op("gt",FieldNumber(g,ev,"amount","造成的伤害"),g.Const(0)));
    g.Chain(ev,g.Test(allowed,"三秒间隔结束且由受益的前台角色造成伤害"),Status(g,GaleLock,180),Vortex(g,GaleSix));
    AddTalent(pkg,"c6",g);
  }
  static void GaleStock(SkillCanvas root){
    FlagInputs(root,GaleFast,GaleEnergy);
    root.Resource(GaleCharge,2);CastAnchor(root,GaleEye);
  }
  static BlueprintNode GaleReady(SkillCanvas g)=>AllTrue(g,Has(g,GaleMode),Is(g,GaleCharge));
  static BlueprintNode ShortArrow(SkillCanvas g,BlueprintNode original,int index)=>
    g.Choose(AllTrue(g,GaleReady(g),Is(g,GaleFast)),g.Const(index==0?60:49),original,"迅捷流风 · 缩短瞄准");
  BlueprintNode GaleArrow(SkillCanvas g,HitData h,int level,BlueprintNode main,BlueprintNode weak){
    var spend=g.Add(GaleCharge,-1);
    if(level==0)return Seq(g,If(g,GaleReady(g),"未蓄力箭也消耗疾风示现",spend),main);
    var shot=ActionHit(g,"飓烈箭",h,"charge","飓烈箭",weak:weak,
      snapshotFrames:g.Choose(Is(g,GaleFast),g.Const(49),g.Const(h.Snapshot),"蓄力完成时点"));
    FirstResponse(g,shot,Vortex(g,GaleEye));
    return If(g,GaleReady(g),"满蓄力时触发风压坍陷",Steps(g,spend,shot),main);
  }
  BlueprintNode Vortex(SkillCanvas g,string eye){
    var h=casts.Value[id]["skill"].Hits[0] with{Width=6,Y=0,Center="target",Delay=33,Snapshot=0,Rate=[]};
    var hit=ActionHit(g,GaleCollapse,h,"skill",GaleCollapse,rate:TalentBy(g,1,0,"风压坍陷伤害"),gadgetUnits:2);
    var read=Part(g,"skillHitRead","本轮命中次序");
    g.Wire(hit,read,"ref","hit");
    var index=g.N("add","命中序号");g.Wire(read,index,"a","ordinal");g.Data(g.Const(0),index,"b");
    var amount=g.Choose(g.Op("eq",index,g.Const(1)),g.Const(2),g.Const(.5),"首名敌人 2 点，之后各半点");
    var energy=If(g,AllTrue(g,Is(g,GaleEnergy),g.Op("le",index,g.Const(5))),"四命 · 单次至多回复四点",
      g.Cmd("skillEnergy",GaleEnergy,GaleEnergy,value:amount));
    var shred=If(g,Is(g,GaleFast),"坍陷使风抗降低",Shred(g,"诡风之祸","anemo",g.Const(-.3),240,"current"));
    var particle=g.Cmd("skillParticle","生成两颗风元素微粒",GaleCollapse,2,configure:n=>{n.Element="anemo";n.ICD=330;n.Hitlag=true;});
    g.Respond(hit,"contact",ChainParts(g,energy,shred,particle));
    var target=Members(g,"target");
    var save=StoreCastPoint(g,eye,WindCoordinate(g,target,"x"),WindCoordinate(g,target,"y"));
    var vortex=Vacuum(g,"风压坍陷 · 向命中位置牵引",h.Delay+1,g.Const(30,"牵引帧数"),CastPoint(g,eye,"X"),CastPoint(g,eye,"Y"),
      6,g.Const(1,"内圈半径"),(_,_)=>new(g.Const(4,"牵引强度"),g.Const(2,"距离衰减"),null,null));
    vortex.ParallelCycle=true;
    return Seq(g,save,Seq(g,hit,vortex));
  }
  static void GaleSkill(SkillCanvas root){
    root.Resource(GaleDouble,1);root.Resource(GaleCharge,2);
    var g=root.Cue("prepare","进入疾风示现状态",12,false,"wind","疾风示现");
    g.Chain(g.Write(GaleCharge,g.Choose(Is(g,GaleDouble),g.Const(2),g.Const(1),"飓烈箭次数")),HaltStatus(g,GaleMode,1080));
  }
  void GaleField(SkillCanvas root){
    root.Resource(GaleLong,1);
    var g=root.Cue("field","赫耀多方面体",43,false,"field","祈风之赐与诡风之祸");
    var buff=GiveStat(g,WindPrayer,"anemo%",Ratio(g,2,0,"风元素伤害加成"),240,"team");
    var apply=Steps(g,buff,MemberMark(g,WindPrayer,240,"team"));
    var grants=PulseTask(g,"每 239 帧刷新祈风之赐",0,239,4,apply);
    g.Data(g.Choose(Is(g,GaleLong),g.Const(5),g.Const(4)),grants,"count");
    var close=g.Timer(745,"领域结束前最后一次刷新",apply,"recast");
    g.Data(g.Choose(Is(g,GaleLong),g.Const(1105),g.Const(745)),close,"delay");
    var schedule=new List<BlueprintNode>{grants,close};
    for(int i=0;i<3;i++){
      var center=Slot(g,"多方面体 · 顶点 "+(i+1),g.N("skillHost","记录第 "+(i+1)+" 个顶点",n=>{
        n.Text="replace";n.Duration=1106;n.SpawnX=i==0?5.19:i==1?-5.19:0;n.SpawnY=i==2?1.5:10.5;
      }));
      var targets=EnemiesIn(g,"顶点周围的敌人",6,"object");
      var down=g.Cmd("skillResist","脉冲降低风抗","诡风之祸",-.3,configure:n=>{n.Element="anemo";n.Hitlag=true;n.Duration=240;});
      g.Wire(targets,down,"objects","objects");
      var pulse=PulseTask(g,"每三次脉冲经过该顶点",137+120*i,360,2,down);
      g.Data(g.Choose(Is(g,GaleLong),g.Const(3),g.Const(2)),pulse,"count");
      g.Wire(center,pulse,"host","ref");
      g.Wire(center,pulse,"in","created");
      schedule.Add(center);
    }
    g.Chain([..schedule]);
  }
}
