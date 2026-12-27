namespace Rotation;

sealed partial class AtomicActors {
  const string Riptide="断流",TideCut="断流斩间隔",TideFlash="断流闪间隔",TideOrb="断流 · 产球间隔";
  // This context denotes the struck enemy, including for projectiles whose
  // original action has ended by the time the attack reaches its target.
  static BlueprintNode TargetMark(SkillCanvas g,string key,string who="current"){
    var node=g.N("property",key+"是否生效",n=>{n.Text="gameStatus";n.Stat=key;});
    g.Wire(g.N("eventData","目标",n=>n.Text=who),node,"object","value");
    return node;
  }
  static BlueprintNode MarkFor(SkillCanvas g,string key,int frames,string who="current"){
    var cmd=g.Cmd("skillMarkEnemy",frames>0?"施加"+key:"移除"+key,key,configure:n=>{n.Duration=frames;n.Hitlag=true;});
    Target(g,cmd,who);return cmd;
  }
  // A per-target slot survives mark refreshes. It is replaced only when
  // this enemy receives a new mark after the previous one expired.
  BlueprintNode TidePeriod(SkillCanvas g){
    var active=TargetMark(g,Riptide);
    var slot=g.N("skillSlot","每个敌人的独立周期",n=>{n.Key="断流 · 水形剑";n.PerObject=true;});
    var timer=g.N("skillCycle","四命 · 每 234 帧触发",n=>{n.Text="replace";n.Delay=234;n.Num=234;n.Max=36000;n.Duration=0;});
    Target(g,timer,"current","clock");
    g.Wire(slot,timer,"slot","slot");
    var end=g.N("skillDismiss","结束此敌人的周期");g.Wire(slot,end,"slot","slot");
    var pulse=If(g,Has(g,TideMode),"近战触发斩，远程触发闪",TideDamage(g,false),TideDamage(g,true));
    g.Wire(timer,If(g,active,"敌人仍处于断流状态",pulse,end),"in","pulse");
    return timer;
  }
  void TideDefeat(SkillCanvas g){
    var defeat=Watch(g,"exit","敌人退场");
    var burst=ActionHit(g,"断流 · 破",Spell(0,1,"hydro",5,0,0,2,center:"target",kind:"slash"),"normal","断流 · 破",
      rate:TalentBy(g,0,1,"普攻等级 · 断流破倍率"));
    var gain=g.Cmd("skillEnergy","二命 · 恢复元素能量","断流 · 破",4);
    g.Chain(defeat,g.Test(TargetMark(g,Riptide,"target"),"退场敌人持有断流"),
      g.Timer(5,"退场五帧后触发",burst,"independent"),If(g,ConsAt(g,2),"二命 · 开启",gain));
  }
  BlueprintNode MarkTide(SkillCanvas g){
    var mark=MarkFor(g,Riptide,600);
    g.Data(g.Choose(HasAsc(g,1),g.Const(1080),g.Const(600),"永无谢幕 · 延长八秒"),mark,"duration");
    var fresh=g.Op("and",ConsAt(g,4),g.Op("not",TargetMark(g,Riptide)),"四命且没有断流");
    return Seq(g,If(g,fresh,"首次标记时开始计时",TidePeriod(g)),mark,"先检查旧标记再施加断流");
  }
  BlueprintNode TideDamage(SkillCanvas g,bool flash){
    var name=flash?"断流 · 闪":"断流 · 斩";
    int track=flash?0:1,row=flash?0:10;
    var h=Spell(track,row,"hydro",3,1,0,snapshot:1,center:"current",kind:"slash");
    if(flash)h=h with{ICD="pair",IcdTag="TartagliaRiptideFlash",IcdGroup="Default"};
    var hit=ActionHit(g,name,h,flash?"normal":"skill",name,rate:TalentBy(g,track,row,name+"倍率"));
    var orb=g.Cmd("skillParticle","生成水元素微粒",TideOrb,1,configure:n=>n.Element="hydro");
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("not",Has(g,TideOrb)),"产球冷却完成"),HaltStatus(g,TideOrb,180),orb));
    return flash?Repeat(g,g.Const(3),hit,"连续三次"):hit;
  }
  BlueprintNode TideSlash(SkillCanvas g){
    var allow=g.Op("and",Has(g,TideMode),TargetMark(g,Riptide),"近战状态且敌人受断流影响");
    return Steps(g,g.Test(allow),g.Test(g.Op("not",TargetMark(g,TideCut)),"本目标可以触发斩"),
      MarkFor(g,TideCut,90),TideDamage(g,false));
  }
  void TideArrow(SkillCanvas g,BlueprintNode launch,int level){
    var apply=Seq(g,MarkTide(g),TideSlash(g),"先挂断流再检查近战");
    if(level>0){
      var flash=Steps(g,g.Test(TargetMark(g,Riptide),"命中已有断流的敌人"),
        g.Test(g.Op("not",TargetMark(g,TideFlash)),"本目标可以触发闪"),MarkFor(g,TideFlash,42),TideDamage(g,true));
      g.Respond(launch,"contact",Seq(g,flash,apply,"判定闪后刷新断流"));
    }else g.Respond(launch,"contact",If(g,Has(g,TideMode),"箭矢飞行期间进入近战",apply));
  }
  void MeleeContact(SkillCanvas g,BlueprintNode launch){
    var add=Steps(g,g.Test(HasAsc(g),"已解锁水形剑"),Critical(g,launch),MarkTide(g));
    g.Respond(launch,"contact",Seq(g,add,TideSlash(g),"暴击施加断流后检查断流斩"));
  }
  void TideBurst(J pkg){
    var g=new SkillCanvas(Title(2));g.Resource(TideReset,1);
    var mode=Has(g,TideMode);
    var m=FormMotion(g,mode,new(55,53,new(){["attack"]=54,["dash"]=54,["jump"]=54,["swap"]=53}),
      new(103,101,new(){["attack"]=102,["skill"]=102,["jump"]=102,["swap"]=101}));
    g.Data(g.Choose(mode,g.Const(71),g.Const(3),"按姿态扣除元素能量"),m,"energyAt");
    g.Data(g.Choose(mode,g.Const(66),g.Const(0),"按姿态开始冷却"),m,"cooldownDelay");
    var q=g.Cue("havoc","极恶技 · 尽灭闪",0,false,"hits","元素爆发");
    var ranged=ActionHit(q,"魔弹一闪",Spell(2,0,"hydro",6,70,0,2,70,"primary","pierce"),"burst","远程爆发");
    q.Respond(ranged,"contact",MarkTide(q));
    var refund=q.Timer(4,"返还能量",q.Cmd("skillEnergy","魔弹一闪 · 恢复元素能量","魔弹一闪",20),"independent");
    var slash=ActionHit(q,"尽灭水光",Spell(2,1,"hydro",8,69,0,2,69,kind:"slash"),"burst","近战爆发");
    var blast=ActionHit(q,"断流 · 爆",Spell(2,2,"hydro",5,1,0,2,1,"current","none"),"burst","断流 · 爆");
    q.Respond(slash,"contact",Steps(q,q.Test(TargetMark(q,Riptide)),q.Test(q.Op("not",TargetMark(q,TideCut)),"断流斩间隔已过"),blast,MarkFor(q,Riptide,0)));
    If(q,Has(q,TideMode),"近战或远程爆发",Steps(q,slash,If(q,ConsAt(q,6),"极恶技 · 天使灭尽",q.Set(TideReset,1))),Steps(q,refund,ranged));
    Bind(pkg,"burst",g,55,900);
  }
}
