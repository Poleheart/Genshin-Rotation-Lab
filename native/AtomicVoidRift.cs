namespace Rotation;

sealed partial class AtomicActors {
  const string VoidFlash="七相一闪",VoidLast="上次普攻为七相一闪",VoidC1="湮远",VoidC2="坠渊",VoidC6="至源",
    VoidSS="蛇之狡谋",VoidGather="虚境裂隙 · 吸收请求",VoidCharge="虚境裂隙 · 本次吸收",VoidSend="虚境裂隙 · 结算次数",
    VoidPause="蛇之狡谋 · 暂停消耗次数",VoidICD="理外之理 · 生成间隔",VoidFast="极恶技 · 尽",VoidWind="极恶技 · 尽 · 施放中",
    VoidStore="极恶技 · 尽 · 已吸收",VoidHold="极恶技 · 闪 · 长按",VoidNext="极恶技 · 尽 · 剩余次数",VoidGate="极恶技 · 尽 · 触发间隔",
    VoidNormal="七相一闪 · 普攻起手倍率",VoidSixGate="至源 · 追击间隔",VoidTwo="坠渊 · 攻击力",VoidFreeze="理外之理 · 暂停计时",
    VoidOrb="冰元素伤害 · 产球间隔";
  static void VoidInputs(SkillCanvas g){
    FlagInputs(g,VoidC1,VoidC2,VoidC6,VoidLast);
    var ss=g.Resource(VoidSS,100,100);ss.Real=true;ss.Exposed=true;
    g.Resource(VoidGather,999999);g.Resource(VoidSend,999999);g.Resource(VoidCharge,3);
    g.Resource(VoidPause,6);g.Resource(VoidStore,3);g.Resource(VoidNext,10);
  }
  // Independent lifetimes, oldest on the left. New entries overwrite the oldest.
  // Expiry is inclusive in the source, so store the first excluded frame.
  static string VoidSlot(bool six,int i)=>(six?"至源 · 第 ":"虚境裂隙 · 第 ")+i+" 层";
  static BlueprintNode VoidCount(SkillCanvas g,bool six)=>Enumerable.Range(1,3)
    .Select(i=>g.Choose(InTime(g,VoidSlot(six,i)),g.Const(1),g.Const(0)))
    .Aggregate((a,b)=>g.Op("add",a,b,six?"至源剩余层数":"虚境裂隙数量"));
  static BlueprintNode VoidPush(SkillCanvas g,bool six){
    int frames=six?901:1055;
    BlueprintNode Layer(int i){
      var put=six?HaltStatus(g,VoidSlot(true,i),frames):Status(g,VoidSlot(false,i),frames);
      if(i<3)g.Data(g.Op("max",g.Const(0),g.Query("status",VoidSlot(six,i+1))),put,"duration");
      return put;
    }
    return Steps(g,Layer(1),Layer(2),Layer(3));
  }
  static BlueprintNode VoidClear(SkillCanvas g,bool six)=>Steps(g,[..Enumerable.Range(1,3).Select(i=>Status(g,VoidSlot(six,i),0))]);
  static BlueprintNode VoidPop(SkillCanvas g){
    BlueprintNode take=null;
    for(int i=3;i>0;i--){
      var key=VoidSlot(true,i);
      take=If(g,InTime(g,key),"优先消耗最早的一层",Status(g,key,0),take);
    }
    return take;
  }
  void VoidTraits(J pkg){
    TalentFlags(pkg,("c1",VoidC1),("c2",VoidC2),("c6",VoidC6));
    var g=new SkillCanvas("理外之理");
    VoidInputs(g);
    var ev=Watch(g,"reaction","敌人发生冰元素相关反应");
    BlueprintNode Match(string key)=>g.N("eventKey","识别反应",n=>n.Key=key);
    var elemental=g.Op("and",g.Op("or",Match("swirl"),Match("crystallize")),new AtomicEffects(g).MatchElement(ev,"reactedElement","cryo"));
    var reactions=new[]{"frozen","superconduct","stellarconduct","stellarswirl"}.Select(Match).Append(elemental).Aggregate((a,b)=>g.Op("or",a,b));
    var allowed=AllTrue(g,Property(g,ev,"isEnemy"),reactions,g.Op("not",Has(g,VoidICD)));
    var add=If(g,Has(g,VoidWind),"极恶技 · 尽期间增加吸收数",g.Add(VoidStore,1));
    var instant=Steps(g,g.Set(VoidCharge,1),g.Add(VoidSend,1));
    var collect=If(g,g.Op("or",Has(g,VoidWind),Has(g,VoidHold)),"施放期间直接吸收",Seq(g,instant,add),VoidPush(g,false));
    g.Chain(ev,g.Test(allowed,"敌人触发且超过两秒半"),HaltStatus(g,VoidICD,150),collect);
    var absorb=g.Entry("长按战技、重击命中或特殊爆发吸收","change",variable:VoidGather);
    g.Chain(absorb,g.Write(VoidCharge,VoidCount(g,false)),ChainParts(g,VoidClear(g,false),g.Add(VoidSend,1)));
    var request=g.Entry("按实际吸收数量结算","change",variable:VoidSend);
    var charge=g.Get(VoidCharge);
    var pause=PulseTask(g,"每九帧消耗一次暂停次数",9,9,6,Steps(g,g.Test(Is(g,VoidPause),"暂停中"),g.Add(VoidPause,-1)));
    var start=If(g,g.Op("not",Is(g,VoidPause)),"仅在首次吸收时启动",Slot(g,VoidFreeze,pause));
    var h=Spell(1,0,"cryo",4,3,0,1,3,kind:"none",icd:"pair") with{Shape="box",Length=8,Y=-3,IcdTag="SkirkCons",IcdGroup="Default"};
    var cut=ActionHit(g,VoidC1,h,"charge","裂隙斩击",rate:g.Const(5));
    var once=Seq(g,If(g,Is(g,VoidC1),VoidC1,cut),If(g,Is(g,VoidC6),VoidC6,VoidPush(g,true)));
    var addPause=g.Change(VoidPause,Scale(g,charge,2,"每个裂隙暂停两次"));
    g.Chain(request,g.Test(Is(g,VoidCharge),"已吸收至少一个裂隙"),g.Change(VoidSS,Scale(g,charge,8,"每个裂隙恢复八点")),
      ChainParts(g,start,addPause,Repeat(g,charge,once,"按虚境裂隙数量执行")));
    AddTalent(pkg,"a1",g);
  }
}
