namespace Rotation;

sealed partial class AtomicActors {
  const string Favor="西风之眷",Sacred="圣眷护盾",Benison="祝颂",BCount="祝颂 · 普攻计数",BQuota="本轮可获得的祝颂",
    BLive="圣眷护盾存在",BLock="圣眷护盾 · 正在重建",BFreeze="风色柔愿的眷宠",BReady="眷怜启应";
  const string RainSeal="雾雨秘迹",RainSample="雾雨秘迹 · 检查接触";
  void Ordinance(J pkg,CastData p){
    var e=new SkillCanvas(Title(1));
    var wait=Param(e,"hold_frames","额外祷告帧数","额外祷告 0 至 180 帧，非零自动长按。");
    var extra=e.Op("min",e.Const(180),e.Op("max",e.Const(0),wait),"额外祷告");
    var shortHold=Param(e,"short_hold","长按瞄准","0 点按，1 短暂长按瞄准。");
    var held=e.Op("or",e.Op("gt",extra,e.Const(0)),e.Op("not",e.Op("eq",shortHold,e.Const(0))),"长按瞄准");
    var alt=new TimingForm(55,32,new(){["attack"]=35,["burst"]=35,["skill"]=37,["dash"]=33,["jump"]=32,["swap"]=33});
    var motion=FormMotion(e,held,new(p.Length,p.Queue,p.Frames),alt,extra:extra);
    BlueprintNode After(int tap,int hold)=>e.Op("add",extra,e.Choose(held,e.Const(hold),e.Const(tap),"长按与点按时序"));
    e.Data(After(p.CDAt,21),motion,"cooldownDelay");
    var g=e.Group("place","放置唯一的雾雨秘迹");
    var t=e.Group("touch","敌人接触时引爆一次");
    var cast=e.Timer(27,"祷告结束时放置",e.Invoke("place"),"independent");
    e.Data(After(27,28),cast,"delay");
    e.Wire(e.Entry("圣浸的礼典","begin"),cast);

    var reserve=Param(g,"bounce","留给队员弹起","1 留给队员，用 J 模拟踩入，接下落攻击。0 敌人可引爆。");
    var bounce=g.Op("not",g.Op("eq",reserve,g.Const(0)));
    var aim=Param(g,"aim_cm","指定前方距离","单位厘米，1 至 1000。0 自动选主目标，预留弹起时选自身。");
    var offset=Scale(g,g.Op("min",aim,g.Const(1000)),.01,"向前距离 · 米");
    var enemy=Members(g,"primary");
    var party=new AtomicEffects(g);
    BlueprintNode Coord(string axis){
      var self=party.ActiveStat(axis,SharedNodes.Properties[axis]);
      var forward=party.ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]);
      var point=g.Op("add",self,g.Op("multiply",forward,offset),"沿朝向选点");
      return g.Choose(g.Op("gt",aim,g.Const(0)),point,g.Choose(bounce,self,WindCoordinate(g,enemy,axis)),"指定地点或自动选点");
    }
    var place=Slot(g,RainSeal,g.N("skillHost","雾雨秘迹 · 同时一处",n=>{n.Duration=600;n.Text="replace";}));
    var here=Slot(g,RainSeal,g.N("skillRelocate","固定在落点",n=>n.Shared=true));
    g.Data(Coord("x"),here,"offsetX");g.Data(Coord("y"),here,"offsetY");
    var check=Slot(g,RainSample,PulseTask(g,"每 6 帧检查敌人接触",0,6,100,g.Invoke("touch")));
    g.Chain(place,here,If(g,bounce,"预留给队员",StopSample(g,RainSample),check));

    var body=ReadHat(t,RainSeal);
    var alive=t.Op("not",HatFlag(t,body,"alive","秘迹已消失"));
    var near=t.Op("gt",NumberOf(t,NearbyMembers(t,RainSeal,1.5,"enemies"),"附近敌人数"),t.Const(0));
    var h=p.Hits[0] with{Center="fixed",Snapshot=0,Delay=0};
    var hit=ActionHit(t,Title(1),h,"skill","元素战技",offset:body);
    var drop=t.Cmd("skillParticle","战技产球","洗礼 · 产球",3,configure:n=>{n.Element="hydro";n.ICD=30;n.Hitlag=true;});
    t.Respond(hit,"contact",Steps(t,drop,End(t,RainSeal),StopSample(t,RainSample)));
    t.Chain(t.Test(AllTrue(t,alive,near),"敌人踩入"),hit);

    var start=Watch(e,"actionStart","前台角色踩入秘迹");
    var jump=e.Op("eq",FieldNumber(e,start,"kind","动作"),e.Const(9,"跳跃"));
    var lift=e.Cmd("skillJumpAssist","本次弹起可接下落攻击",RainSeal,configure:n=>n.Duration=2);
    Target(e,lift,"source");
    e.Chain(start,e.Test(AllTrue(e,jump,NearPlacedObject(e,RainSeal,1.5,"active")),"队员在秘迹上起跳"),
      End(e,RainSeal),lift,StopSample(e,RainSample));
    Bind(pkg,"skill",e,p.Length,p.CD);
    foreach(int level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"burst":"skill");}
    Psalter(pkg);
    SacredTalents(pkg);
  }
  static void BenisonVariables(SkillCanvas g){
    g.Resource(Benison,4);g.Resource(BQuota,4);g.Resource(BCount,4);
    g.Resource(BLive,1);g.Resource(BLock,1);g.Resource(BReady,1);
    foreach(var name in new[]{BFreeze,BSwift,BRecover,BExtra,BSix})g.Resource(name,1);
  }
  void Psalter(J pkg){
    var root=new SkillCanvas(Title(2));
    BenisonVariables(root);
    root.Motion(51,new(){["attack"]=53,["skill"]=52,["dash"]=51,["jump"]=51,["swap"]=52}).Timing.EnergyDelay=8;
    var first=root.Cue("first","纯耀的祷咏",0,false,"prayer","伤害与层数");
    var h=Spell(2,0,"hydro",5.5,30,0,units:2,snapshot:30,kind:"none") with{Y=.8};
    first.Chain(first.Set(BQuota,4),first.Set(Benison,0),first.Set(BCount,0),first.Set(BLock,0),ActionHit(first,Title(2),h,"burst","元素爆发"));
    var grant=root.Group("grant","按西风之眷的剩余时间授予护盾");
    var shield=grant.Cmd("skillShield",Sacred,Sacred,value:HealthValue(grant,2,1,"护盾吸收量"),configure:n=>{
      n.Duration=721;n.Hitlag=true;n.ShieldElement="hydro";n.FollowActive=true;
    });
    grant.Data(grant.Op("add",grant.Query("status",Favor),grant.Const(1),"最后一帧仍保护"),shield,"duration");
    grant.Chain(shield,grant.Set(BLive,1),grant.Set(BLock,0));

    var f=root.Cue("shield",Favor,31,false,"shield","圣眷护盾");
    var duration=f.Choose(Is(f,BExtra),f.Const(900),f.Const(720),"四命延长三秒");
    var start=HaltStatus(f,Favor,720);f.Data(duration,start,"duration");
    var swift=f.Op("min",Scale(f,f.Query("hp"),.000005,"每千点生命值提升 0.5%"),f.Const(.2),"至多 20%");
    var more=f.Choose(Is(f,BSix),f.Const(.1),f.Const(0),"六命额外攻速");
    var gain=f.Op("add",f.Choose(Is(f,BSwift),swift,f.Const(0),"黠巧欢愉的祈颂"),more,"总攻速提升");
    var effective=f.Choose(Has(f,Favor),gain,f.Const(0),"随西风之眷结束");
    var speed=f.Cmd("skillStat","场上角色攻速提高",Favor,value:effective,configure:n=>{
      n.Stat="atkspd%";n.Duration=0;n.Who="active";
    });
    f.Chain(start,f.Invoke("grant"),speed);
    BenisonEvents(root);
    Bind(pkg,"burst",root,55,900);
  }
}
