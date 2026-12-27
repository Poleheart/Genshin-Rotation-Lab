namespace Rotation;

sealed partial class AtomicActors {
  void MarchBurst(SkillCanvas root,CastData p){
    MarchValues(root);
    var g=root.Cue("north","我即朔风 · 双斩",0,false,"hits","元素爆发");
    var element=g.Choose(MarchConverted(g),g.Get(MarchChoice),g.Const(4,"风"),"无转化时两击均为风元素");
    g.Chain(ActionHit(g,"我即朔风 · 第一击",p.Hits[0],"burst","元素爆发",elementChoice:element),
      ActionHit(g,"我即朔风 · 第二击",p.Hits[1],"burst","元素爆发"),
      g.Cmd("skillExtend","延长狂飙突进 2.3 秒",MarchRush,configure:n=>n.Duration=138));
  }
  BlueprintNode MarchAfter(SkillCanvas g,bool charged){
    var strike=Spell(1,11,"anemo",7,10,20,0,10);
    var twin=If(g,Is(g,MarchC2),"二命 · 追加风元素伤害",
      ActionHit(g,"四风将起 · 二命追击",strike,"untyped","追加伤害",rate:g.Const(8)));
    var free=charged?MarchFreeCharge:MarchFreeSkill;
    var gift=If(g,Is(g,MarchC6),"六命 · 另一招无需次数",HaltStatus(g,charged?MarchFreeSkill:MarchFreeCharge,180));
    var spend=Steps(g,g.Cmd("skillUseCD","消耗一次独立战技","special_skill",660),gift);
    var pay=If(g,Has(g,free),"免次数时不再次赠送",Status(g,free,0),
      charged?spend:g.Timer(39,"四风将起后扣次",spend,"independentCharacter"));
    return Steps(g,g.Set(MarchPower,0),Seq(g,pay,twin));
  }
  BlueprintNode MarchRate(SkillCanvas g,int row,bool special=false){
    var amount=g.Op("multiply",TalentBy(g,1,row,"烈风终坠倍率"),g.Get(MarchTwin),"晓风的行军 · 倍率修正");
    return special?g.Choose(Is(g,MarchPower),Scale(g,amount,2),amount,"一命 · 首次强化加倍"):amount;
  }
  static BlueprintNode LeapCharge(SkillCanvas g){
    var a=TravelOptions.LeapHold;
    return g.Op("max",g.Const(0),g.Op("min",Param(g,a.Key,"蓄力时长",a.Help),g.Const(60)),"额外蓄力帧");
  }
  void MarchSkill(SkillCanvas root,BlueprintNode m,CastData p){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,MarchRush));
    MarchValues(root);MarchElement(root);
    root.Wire(root.Entry("切换角色","swap"),Status(root,MarchRush,0));
    var mode=MarchForm(root);
    root.Data(mode,m,"followup");root.Data(root.Const(2),m,"specialCharges");var free=Has(root,MarchFreeCharge);
    root.Data(root.Op("or",Has(root,MarchFreeSkill),free),m,"freeFollowup");
    var azure=AllTrue(root,mode,free);
    MotionState(root,m,azure,"charge","skill");
    var lead=MarchLead(root);
    var hold=LeapCharge(root);
    root.Data(root.Choose(mode,root.Const(39),root.Op("add",hold,root.Const(39))),m,"cooldownDelay");
    var charged=new Dictionary<string,int>(){["attack"]=64,["burst"]=65,["skill"]=66,["dash"]=60,["jump"]=60,["swap"]=60,["charge"]=74};
    BlueprintNode Pick(int regular,int enhanced,int attack)=>root.Choose(azure,root.Op("add",root.Const(attack),lead),
      root.Choose(mode,root.Const(enhanced),root.Op("add",hold,root.Const(regular))),"六命 · 战技键接苍噬");
    Dictionary<string,int> alt=new(){["attack"]=55,["charge"]=64,["skill"]=56,["burst"]=55,["dash"]=56,["jump"]=55,["walk"]=65};
    m.Timing.Cancel["walk"]=55;
    foreach(var (k,v) in m.Timing.Cancel)
      root.Data(Pick(v,alt.GetValueOrDefault(k,68),charged.GetValueOrDefault(k,75)),m,"after_"+k);
    root.Data(Pick(55,68,75),m,"length");
    root.Data(Pick(43,55,60),m,"queue");
    var g=root.Cue("descent","烈风终坠或四风将起",0,false,"hits","战技起手");
    var charge=LeapCharge(g);
    BlueprintNode At(int frame)=>g.Op("add",charge,g.Const(frame),"蓄力后第 "+frame+" 帧");
    var scale=g.Op("add",g.Const(1),g.Op("divide",charge,g.Const(60)),"蓄力距离比例");
    var distance=g.Op("min",g.Const(20),g.Op("multiply",RushMeters(g),scale),"腾跃距离上限");
    var leap=Rush(g,39,.4,amount:distance,angle:g.Choose(g.Op("gt",charge,g.Const(0)),AimAngle(g),g.Const(0)),wait:charge);
    var mark=At(40);
    var opener=ActionHit(g,"烈风终坠",p.Hits[0],"skill","元素战技",snapshotFrames:mark);
    SpellParticle(g,opener,0,"anemo");
    var reset=g.Cmd("skillResetCD","重置首个独立冷却","special_skill");
    var deplete=g.Cmd("skillUseCD","独立战技开始冷却","special_skill",660);
    var first=If(g,Is(g,MarchC1),"一命 · 恢复一次并强化首次出手",Steps(g,g.Set(MarchPower,1),g.Cmd("skillResetCD","恢复一次","special_skill")));
    var prepare=Steps(g,g.Test(MarchConverted(g),"队伍存在可转化的元素"),g.Set(MarchHit,0),reset,Repeat(g,g.Const(2),deplete,"两次均进入冷却"),first);
    var stance=Steps(g,HaltStatus(g,MarchRush,720),prepare);
    var enter=g.Timer(39,"命中前一帧开启狂飙突进",stance,"independentCharacter");
    g.Data(At(39),enter,"delay");
    var start=Seq(g,leap,Steps(g,opener,enter));
    BlueprintNode Slash(int i){
      int f=i==0?34:43;
      var h=Spell(1,11+i,i==0?"pyro":"anemo",6.5,f,i==0?65:35,snapshot:f) with{Halt=i==0?5.4:0,Defense=i==0,Factor=.01};
      var cut=ActionHit(g,"四风将起 · 第 "+(i+1)+" 击",h,"skill","四风将起",
        rate:MarchRate(g,11+i,true),elementChoice:i==0?g.Get(MarchChoice):null);
      g.Respond(cut,"before",g.Cmd("skillHitStat","风帜的先引 · 四风将起增伤",value:MarchBoost(g),configure:n=>n.Stat="dmg%"));
      return cut;
    }
    var extra=If(g,Has(g,MarchFreeCharge),"六命 · 按战技键追击苍噬",AzureAttack(g),Steps(g,Slash(0),Slash(1),MarchAfter(g,false)));
    If(g,MarchForm(g),"四风将起可用",extra,start);
  }
}
