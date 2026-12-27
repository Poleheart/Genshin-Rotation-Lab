namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode ShogunMotion(SkillCanvas g,StepData p,string action,int i=0){
    ShogunVars(g);
    int[] length=[21,26,34,67,59],queue=[12,13,11,33,33],chain=[19,16,16,44,59];
    int at=queue[i];
    TimingForm sword=action switch{
      "charge"=>new(56,32,new(){["dash"]=32,["jump"]=32}),
      "low_plunge"=>new(85,58,new(){["attack"]=58,["skill"]=59,["burst"]=59,["dash"]=78,["jump"]=81,["swap"]=60}),
      "high_plunge"=>new(88,60,new(){["attack"]=60,["skill"]=60,["burst"]=60,["dash"]=83,["jump"]=81,["swap"]=61}),
      _=>new(length[i],at,new(){["attack"]=chain[i],["aim"]=at,["burst"]=at,["dash"]=at,["jump"]=at,["skill"]=at,["swap"]=at})
    };
    var active=Has(g,ShogunMode);
    var motion=FormMotion(g,active,new(p.Length,p.Queue,p.Frames),sword,p.Speed);
    if(action=="charge")g.Data(g.Choose(active,g.Const(20),g.Const(25),"梦想一心重击体力消耗"),motion,"stamina");
    return motion;
  }
  BlueprintNode ShogunSword(SkillCanvas g,HitData h,int row,string title){
    var basis=TalentBy(g,2,row,"梦想一心 · "+title+"倍率");
    var hit=ActionHit(g,"梦想一心 · "+title,h with{Element="electro"},"burst",title,rate:ShogunRate(g,basis));
    // 回能要求超过 60 帧，负愿前行只要求达到 60 帧。两者各有五次计数。
    var er=g.Op("floor",Scale(g,ShogunSurplus(g),100),null,"取整到完整百分比");
    var extra=g.Choose(Is(g,ShogunA4),Scale(g,er,.006),g.Const(0),"殊胜之御体 · 额外回能比例");
    var value=g.Op("multiply",TalentBy(g,2,3,"每次恢复能量"),g.Op("add",g.Const(1),extra));
    var energy=g.Cmd("skillEnergy","梦想一心 · 为全队恢复能量",ShogunGift,value:value,configure:n=>n.Who="team");
    var can=AllTrue(g,g.Op("not",InTime(g,ShogunWait)),g.Op("lt",g.Get(ShogunGift),g.Const(5)));
    var grant=If(g,can,"全队回能",Steps(g,Status(g,ShogunWait,61),g.Add(ShogunGift,1),energy));
    var cd=g.Cmd("skillReduce","队友元素爆发冷却减少一秒","burst",60);Target(g,cd,"others");
    var ready=AllTrue(g,Is(g,ShogunC6),g.Op("not",InTime(g,ShogunDelay)),g.Op("lt",g.Get(ShogunCut),g.Const(5)));
    var reduce=If(g,ready,ShogunC6,Steps(g,Status(g,ShogunDelay,60),g.Add(ShogunCut,1),cd));
    FirstResponse(g,hit,Seq(g,grant,reduce));
    return hit;
  }
  void ShogunNormal(SkillCanvas root,HitData h,int i,int j,string title){
    int k=i==4?5:i+j;
    int[] at=[12,13,11,22,33,33];
    double[] w=[3.8,9.8,3.2,11,4.5,11],l=[4.8,4.5,4.3,6.6,8.5,5.5],x=[0,1,0,1,.3,0],y=[-.1,-1,-.1,0,-1.5,-.1];
    var g=root.Cue("blade"+j,title,0,false,"hits","普通攻击 · 出手");
    var normal=ActionHit(g,title,h,"normal","普通攻击");
    var sword=ShogunSword(g,h with{Shape="box",Width=w[k],Length=l[k],X=x[k],Y=y[k],Kind=i==2?"spear":"slash"},4+k,title);
    If(g,Has(g,ShogunMode),"梦想一心期间改用刀剑",
      g.Timer(at[k],"刀剑出手",sword,"independentCharacter"),g.Timer(h.At,"薙刀出手",normal,"independentCharacter"));
  }
  BlueprintNode ShogunCharge(SkillCanvas g,HitData h,BlueprintNode normal){
    var spec=h with{Delay=0,Snapshot=0,Width=7.5,Length=8,ICD="normal"};
    var one=ShogunSword(g,spec with{Halt=0,Defense=false},10,"重击第一击");
    var two=ShogunSword(g,spec,11,"重击第二击");
    var sword=Steps(g,g.Timer(24,"第一击",one,"independentCharacter"),g.Timer(32,"第二击",two,"independentCharacter"));
    return If(g,Has(g,ShogunMode),"梦想一心期间改用二连斩",sword,normal);
  }
  BlueprintNode ShogunPlunge(SkillCanvas g,HitData h,BlueprintNode normal,bool high,bool collision){
    int delay=collision?43:high?51:49;
    var blade=ShogunSword(g,h with{NoInfusion=true,Delay=delay,Snapshot=delay,PlungeImpact=!collision},collision?12:high?14:13,collision?"下落期间伤害":"坠地冲击");
    return If(g,Has(g,ShogunMode),"梦想一心期间造成雷元素爆发伤害",blade,normal);
  }
}
