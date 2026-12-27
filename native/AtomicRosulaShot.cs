namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode RosulaHold(SkillCanvas g){
    var param=Param(g,"hold","长按时长","0 点按。1 为最短长按，继续增加可延长瞄准，至多 241 帧。");
    return g.Op("min",g.Op("max",param,g.Const(0)),g.Const(241),"瞄准时长上限");
  }
  static void RosulaMotion(SkillCanvas g,BlueprintNode m,CastData p){
    var hold=RosulaHold(g);
    var aimed=g.Op("gt",hold,g.Const(0));
    var extra=g.Op("max",g.Const(0),g.Op("subtract",hold,g.Const(1)),"长按超过一帧的部分");
    var big=g.Op("ge",g.Get(RosulaUsed),g.Const(3),"发射时至少三枚");
    BlueprintNode Time(int press,int pressMax,int aim,int aimMax){
      BlueprintNode At(int a,int b)=>a==b?g.Const(a):g.Choose(big,g.Const(b),g.Const(a),"弹片改变收招");
      return g.Choose(aimed,g.Op("add",At(aim,aimMax),extra),At(press,pressMax),"点按与长按");
    }
    m.Timing.LiveCancel=true;
    g.Data(Time(41,41,73,73),m,"length");
    g.Data(Time(24,24,54,54),m,"queue");
    g.Data(Time(11,11,41,41),m,"cooldownDelay");
    foreach(var (k,at) in p.Frames){
      var time=k switch{
        "attack"=>Time(at,40,70,73),"dash"=>Time(at,26,54,56),"jump"=>Time(at,24,54,56),
        "walk"=>Time(at,39,65,70),"swap"=>Time(at,40,69,71),_=>Time(at,41,71,73)
      };
      g.Data(time,m,"after_"+k);
    }
  }
  static BlueprintNode RosulaSuction(SkillCanvas g){
    var shards=WithinRange(g,"shards","牵引十二米内可到达的结晶晶片",12);
    var each=Iterate(g,shards,"按出现顺序检查晶片");
    var travel=g.Op("ceil",g.Op("divide",Property(g,each,"playerDistance","object"),g.Const(.4)),null,"牵引所需帧");
    var arrival=g.Op("add",g.Get(RosulaPull),travel,"抵达帧");
    var ready=Property(g,each,"shardWait","object");
    var ok=AllTrue(g,g.Op("lt",arrival,g.Get(RosulaFire)),g.Op("ge",ready,g.Const(0)),g.Op("ge",travel,ready));
    var take=g.N("skillTakeShard","拾取已牵引的晶片");Target(g,take,"current");
    var timer=g.Timer(1,"晶片飞向前台角色",take,"independent");g.Data(travel,timer,"delay");
    g.Wire(each,If(g,ok,"早于发射且可拾取",timer),"in","each");
    var scan=Steps(g,each,g.Add(RosulaPull,30));
    var ticks=PulseTask(g,"瞄准时每半秒牵引",12,30,9,scan);
    var time=g.Get(RosulaFire);
    var count=g.Op("ceil",g.Op("divide",g.Op("subtract",time,g.Const(12)),g.Const(30)),null,"可牵引次数");
    g.Data(count,ticks,"count");
    return If(g,g.Op("gt",time,g.Const(12)),"长按瞄准",Steps(g,g.Set(RosulaPull,12),ticks));
  }
  static BlueprintNode RosulaArea(SkillCanvas g,bool nearest=false){
    var range=g.N("skillRange","铳伞前方的发射区域",n=>{n.Text="box";n.BoxW=4.0722;n.BoxL=11.5461;n.OffsetX=-.20568;n.OffsetY=-.043841;});
    var set=g.N("filterSet",nearest?"最近的敌人":"前方全部敌人",n=>{n.Text="player";n.Status=nearest?"distance":"stable";n.Num=nearest?1:0;n.Element="any";});
    Target(g,set,"enemies","input");g.Wire(range,set,"area","area");
    return set;
  }
  static BlueprintNode RosulaVolley(SkillCanvas g){
    // 相同宽度和偏移的弹道合并计数。第八和第九枚使用各自旋转后的起点。
    BlueprintNode Touch(string label,double w,double offset=0,double angle=0){
      double r=angle*Math.PI/180;
      var area=g.N("skillRange",label,n=>{
        n.Text="box";n.BoxW=w;n.BoxL=11.5;
        n.OffsetX=offset*(Math.Cos(r)+Math.Sin(r));n.OffsetY=offset*(Math.Cos(r)-Math.Sin(r));
      });
      var bodies=g.N("filterSet","按敌人碰撞体判定",n=>{n.Text="player";n.Status="stable";n.Overlap=true;n.Element="any";});
      Target(g,bodies,"current","input");g.Wire(area,bodies,"area","area");
      return SizeOf(g,bodies,label+" · 命中");
    }
    var tier=g.Op("min",g.Const(3),g.Get(RosulaUsed),"每枚弹片追加两发，最多三枚");
    var line=ByTier(g,g.Op("add",tier,g.Const(1)),"同轨子弹数量",4,6,6,8);
    var shots=g.Op("multiply",Touch("第 2 至 7、10 与 11 枚",.25),line);
    var center=g.Op("add",Touch("中央第一枚",.9),shots);
    var side=g.Op("add",Touch("第八枚",.25,.01,7.845),Touch("第九枚",.25,-.01,-7.933));
    var extra=g.Choose(g.Op("ge",tier,g.Const(2)),side,g.Const(0),"至少九发时加入两侧弹道");
    return g.Write(RosulaShots,g.Op("add",center,extra,"对当前敌人的总命中数"));
  }
  static void RosulaBonus(SkillCanvas g,BlueprintNode hit){
    var count=g.Get(RosulaUsed);
    var excess=g.Op("max",g.Const(0),g.Op("subtract",count,g.Const(3)),"超过三枚的部分");
    var dmg=g.Cmd("skillHitStat","多余弹片提高伤害",value:Scale(g,excess,.15),configure:n=>n.Stat="dmg%");
    var cr=g.Cmd("skillHitStat","二命 · 提高暴击率",value:Scale(g,g.Op("min",count,g.Const(3)),.12),configure:n=>n.Stat="cr");
    var cd=g.Cmd("skillHitStat","六命 · 提高暴击伤害",value:Scale(g,excess,.45),configure:n=>n.Stat="cd");
    g.Respond(hit,"before",ChainParts(g,dmg,If(g,Is(g,RosulaC2),RosulaC2,cr),If(g,Is(g,RosulaC6),RosulaC6,cd)));
  }
  BlueprintNode RosulaBullet(SkillCanvas g,HitData h){
    var each=Iterate(g,RosulaArea(g),"逐目标判定弹道");
    var panel=Part(g,"skillCaptureStats","开火前锁定面板");
    var scale=ByTier(g,g.Get(RosulaShots),"命中数系数",1,1.05000000074505806,1.10000000149011612,1.15000000596046448,1.20000000298023224,
      1.36000001430511475,1.4000000059604645,1.6000000238418579,1.6660000085830688,1.8999999761581421,2);
    var value=g.Op("multiply",TalentBy(g,1,0,"玫瑰晶弹基础倍率"),scale,"玫瑰晶弹伤害倍率");
    var shot=ActionHit(g,"玫瑰晶弹",h with{Center="current",Single=false},"skill","玫瑰晶弹",stored:panel,rate:value,candidates:Members(g,"current"));
    RosulaBonus(g,shot);
    const string icd="典仪式晶火 · 产球间隔",follow="火力支援 · 触发间隔";
    var draw=DrawReal(g,"额外岩元素微粒判定");
    var count=g.Choose(g.Op("lt",draw,g.Const(.5)),g.Const(4),g.Const(3));
    var orb=g.Cmd("skillParticle","产生岩元素微粒","典仪式晶火",value:count,configure:n=>n.Element="geo");
    var produce=If(g,g.Op("not",Has(g,icd)),"每次发射产球一次",Steps(g,HaltStatus(g,icd,12),draw,orb));
    var support=RosulaCannon(g,casts.Value[id]["burst"].Hits[1],true);
    var bonus=If(g,AllTrue(g,Is(g,RosulaC2),g.Op("not",Has(g,follow))),"二命 · 命中追加炮击",Steps(g,HaltStatus(g,follow,15),support));
    g.Respond(shot,"contact",Seq(g,produce,bonus));
    g.Wire(each,Steps(g,RosulaVolley(g),shot),"in","each");
    return Steps(g,panel,each);
  }
  BlueprintNode RosulaOusia(SkillCanvas g,HitData h){
    var pos=RosulaArea(g,true);
    var each=Iterate(g,pos,"锁定发射时最近敌人");
    var blade=ActionHit(g,"流涌之刃",h with{Center="current"},"skill","流涌之刃");
    var ahead=ActionHit(g,"流涌之刃",h with{Center="owner",Y=3.6},"skill","流涌之刃");
    RosulaBonus(g,blade);RosulaBonus(g,ahead);
    BlueprintNode Strike(BlueprintNode atk)=>g.Timer(28,"记录荒性攻击间隔",Steps(g,HaltStatus(g,RosulaBlade,420),g.Timer(36,"流涌之刃命中",atk,"independentCharacter")),"independentCharacter");
    g.Wire(each,Strike(blade),"in","each");
    var ready=If(g,g.Op("gt",SizeOf(g,pos,"可选目标数"),g.Const(0)),"锁定敌人或前方空地",each,Strike(ahead));
    return If(g,g.Op("not",Has(g,RosulaBlade)),"流涌之刃就绪",ready);
  }
  void RosulaSkill(SkillCanvas root,BlueprintNode m,CastData p){
    RosulaVars(root);
    root.Resource(RosulaUsed,6,0,false,true);root.Resource(RosulaFire,300,0,false,true);
    root.Resource(RosulaShots,11,0,false,true);root.Resource(RosulaPull,300,0,false,true);
    RosulaMotion(root,m,p);
    var g=root.Cue("fire","典仪式晶火",0,false,"fire","牵引与开火");
    var hold=RosulaHold(g);
    var time=g.Choose(g.Op("gt",hold,g.Const(0)),g.Op("add",hold,g.Const(40)),g.Const(11),"发射帧");
    var attack=ChainParts(g,g.Write(RosulaUsed,g.Get(RosulaShell)),RosulaBullet(g,p.Hits[0]),RosulaOusia(g,p.Hits[1]),RosulaAfter(g));
    var shot=g.Timer(11,"瞄准后发射",attack,"independentCharacter");
    g.Data(g.Get(RosulaFire),shot,"delay");
    g.Chain(g.Write(RosulaFire,time),Seq(g,RosulaSuction(g),shot));
  }
}
