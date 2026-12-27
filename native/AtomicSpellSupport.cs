namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode ConsAt(SkillCanvas g,int rank)=>g.Op("ge",new AtomicEffects(g).Actor("cons"),g.Const(rank),"命之座第 "+rank+" 层");
  static BlueprintNode ActiveOnly(SkillCanvas g,BlueprintNode cmd){
    Target(g,cmd,"active");
    return cmd;
  }
  static BlueprintNode ActiveBuff(SkillCanvas g,string title,string stat,BlueprintNode value,int frames,bool extra=false)=>
    ActiveOnly(g,g.Cmd("skillStat",title,title,value:value,configure:n=>{n.Stat=stat;n.Duration=frames;n.Hitlag=true;n.Shared=extra;}));
  const string MaidPower="大扫除 · 施放时攻击力提升";
  void Maid(SkillCanvas root,SkillCanvas g,bool burst){
    if(!burst){
      var defPart=g.Op("multiply",g.Query("def"),Ratio(g,1,0,"护盾倍率"),"防御力转化");
      var amount=g.Op("add",defPart,Ratio(g,1,1,"基础吸收量"),"护心铠吸收量");
      var block=g.Cmd("skillShield","护心铠",Breastplate,value:amount,configure:n=>{
        n.Duration=720;n.FollowActive=true;n.ShieldElement="geo";
      });
      var old=g.Op("gt",g.Query("shieldHP",Breastplate),g.Const(0));
      Seq(g,If(g,old,"替换旧护盾前结算",g.Invoke("explode")),Steps(g,block,g.Set(MaidCount,0)));
      return;
    }
    const string key=MaidPower;
    var c6=Is(g,MaidSweep);
    var factor=g.Op("add",Ratio(g,2,0,"攻击力转化倍率"),g.Choose(c6,g.Const(.5),g.Const(0),"六命额外转化"));
    var save=g.Write(key,g.Op("multiply",new AtomicEffects(g).NonExtraTotal("def"),factor,"按施放时防御力转化"));
    const string extra="六命延长秒数",auto="要一尘不染才行 · 自动",span="岩剑 · 此次赋予帧数";
    root.Resource(extra,10).Exposed=false;
    root.Resource(auto,1).Exposed=false;
    root.Resource(span,36000).Exposed=false;
    root.Observe("大扫除剩余帧",root.Query("status",Sweeping));
    root.Observe(extra,root.Choose(Has(root,Sweeping),root.Get(extra),root.Const(0)));
    root.Observe(MaidCount,root.Get(MaidCount));
    // Re-use the original conversion. Extension must never resample DEF.
    var apply=root.Group("sweepGrant","大扫除 · 授予或续期");
    var bonus=apply.Cmd("skillStat","大扫除 · 攻击力提升","大扫除",value:apply.Get(key),configure:n=>{n.Stat="atk";n.Duration=980;n.Shared=true;n.Hitlag=true;});
    var infuse=apply.Cmd("skillInfuse","大扫除 · 岩元素附魔","大扫除",configure:n=>{n.Element="geo";n.HitTag="any";n.Duration=980;n.Hitlag=true;});
    var mode=HaltStatus(apply,Sweeping,980);
    foreach(var node in new[]{bonus,infuse,mode})apply.Data(apply.Get(span),node,"duration");
    apply.Chain(bonus,infuse,mode);
    var extension=Param(g,"extend","六命延长秒数","留空按实际击败与到期站位，填 0 至 10 固定秒数。",-1);
    var use=g.Op("and",c6,g.Op("lt",extension,g.Const(0)),"自动按击败与所在位置延长");
    var seconds=g.Choose(c6,g.Op("min",g.Const(10),g.Op("max",g.Const(0),extension)),g.Const(0),"指定延长秒数");
    var duration=g.Op("add",g.Const(980),Scale(g,seconds,60,"秒转换帧"));
    var arm=g.Write(auto,g.Choose(use,g.Const(1),g.Const(0)));
    BlueprintNode Eligible(SkillCanvas w)=>AllTrue(w,Is(w,auto),Has(w,Sweeping),w.Op("lt",w.Get(extra),w.Const(10)));
    var fell=Watch(root,"defeat","大扫除期间击败敌人");
    root.Chain(fell,root.Test(Eligible(root),"未达到十秒上限"),root.Add(extra,1),
      root.Write(span,root.Op("add",root.Query("status",Sweeping),root.Const(60),"剩余时长加一秒")),root.Invoke("sweepGrant"));
    // Each enemy can move expiry by exactly 60 local frames. At most
    // ten candidate boundaries remain. This clock is replaced on recast.
    var off=AllTrue(g,Eligible(g),g.Op("eq",g.Query("status",Sweeping),g.Const(0)),g.Op("not",new AtomicEffects(g).Actor("isActive")));
    var rest=Scale(g,g.Op("subtract",g.Const(10),g.Get(extra)),60,"扣除已获得的延长");
    var top=Steps(g,g.Test(off,"到期时处于后台"),g.Write(span,rest),g.Set(extra,10),g.Invoke("sweepGrant"));
    var check=PulseTask(g,"六命 · 到期检查",980,60,10,top,true);
    g.Chain(save,arm,g.Write(extra,seconds),g.Write(span,duration),g.Invoke("sweepGrant"),If(g,Is(g,auto),"自动判定",check));
  }

  const string InspirationStatus="本人鼓舞剩余帧",InspirationAttack="本人鼓舞攻击力剩余帧";
  void Inspiration(SkillCanvas g){
    const string key="鼓舞领域";
    var field=Slot(g,key,g.N("skillZone",key,n=>{n.Duration=721;n.Area=new(){Anchor="origin",Scan=60};}));
    Target(g,field,"active");
    var area=g.N("skillRange","领域范围",n=>{n.Text="circle";n.BoxW=6;n.OffsetY=.5;});
    g.Wire(area,field,"area","area");
    var clock=g.N("skillCycle","每秒结算一次",n=>{n.Duration=0;n.Num=60;n.Delay=60;n.Max=12;n.Text="replace";n.KeepOrder=true;});
    var opening=Slot(g,key,g.N("skillEachMember","首轮仅提供加成"));
    g.Chain(field,opening,clock);
    var each=Slot(g,key,g.N("skillEachMember","领域内的场上角色"));
    g.Wire(clock,each,"in","pulse");
    var p=new AtomicEffects(g);
    var hp=p.ActiveStat("hpRatio","场上角色当前生命值比例");
    var baseHeal=g.Op("multiply",g.Query("hp"),Ratio(g,2,1,"治疗倍率"),"生命值转化");
    var heal=g.Cmd("skillHealScaled","鼓舞领域 · 回复生命值",key,value:g.Op("add",baseHeal,Ratio(g,2,2,"固定回复")),configure:n=>n.Who="active");
    g.Data(g.Get(PassionCare),heal,"given");
    var threshold=g.Const(.7+1e-10,"70% · 忽略浮点舍入误差");
    var healWhen=If(g,g.Op("le",hp,threshold),"不高于 70% 时治疗",heal);
    var c1=Is(g,PassionBoost);
    var ratio=g.Op("add",Ratio(g,2,0,"攻击力加成比例"),g.Choose(c1,g.Const(.2),g.Const(0),"一命额外加成"));
    var amount=g.Op("multiply",p.Actor("stat","base_atk"),ratio,"班尼特的基础攻击力转化");
    var add=ActiveBuff(g,key+" · 攻击力","atk",amount,126,true);
    var pyro=ActiveBuff(g,key+" · 火元素伤害加成","pyro%",g.Const(.15),126,true);
    var tag=If(g,g.N("skillActive","班尼特在场"),"记录固有天赋生效时间",HaltStatus(g,InspirationStatus,126));
    var fire=ActiveOnly(g,g.Cmd("skillInfuse","鼓舞领域 · 火元素附魔",PassionFire,configure:n=>{n.Duration=126;n.Element="pyro";n.HitTag="any";n.Hitlag=true;}));
    var six=Steps(g,pyro,If(g,MeleeActive(g),"单手剑、双手剑或长柄武器",fire));
    var own=If(g,g.N("skillActive","班尼特获得攻击力提升"),"记录本人攻击力提升",HaltStatus(g,InspirationAttack,126));
    var grant=Steps(g,add,Seq(g,own,If(g,Is(g,PassionFire),"六命火元素伤害加成",six)));
    var condition=g.Op("or",c1,g.Op("gt",hp,threshold),"一命或生命值超过 70%");
    var eligible=If(g,condition,"检查攻击力加成",grant);
    var aura=g.Cmd("skillSelfAura","为场上角色施加火元素附着",key,1,configure:n=>{n.Who="active";n.Element="pyro";n.Duration=126;});
    var apply=Steps(g,aura,Seq(g,tag,eligible));
    g.Wire(opening,apply,"in","each");
    g.Wire(each,Seq(g,healWhen,apply),"in","each");
  }
}
