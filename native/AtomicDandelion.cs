namespace Rotation;

sealed partial class AtomicActors {
  const string BreezeHold="流转剑脊的暴风",BreezeReturn="听凭风引",BreezeLower="蒲公英的国土 · 风抗降低",
    BreezeStart="蒲公英领域展开次数",BreezeBase="治疗攻击力快照",BreezeGiven="领域治疗加成快照";
  static BlueprintNode Garden(SkillCanvas g,string key,string who,int duration){
    var field=Slot(g,key,g.N("skillZone",key,n=>{n.Duration=duration;n.Area=new(){Anchor="origin",Scan=1};}));
    Target(g,field,who);
    g.Wire(g.N("skillRange","以施放位置为圆心",n=>{n.Text="circle";n.BoxW=6;n.Num=0;}),field,"area","area");
    return field;
  }
  static void BreezeSwordTraits(J pkg){
    TalentFlags(pkg,("a4",BreezeReturn),("c1",BreezeHold),("c4",BreezeLower));
    var two=new SkillCanvas("守护众人的坚盾");
    var ev=Watch(two,"particle","获得元素微粒或晶球");
    two.Chain(ev,two.Test(OwnSource(two,ev),"琴在前台"),GiveStat(two,"全队攻击速度","atkspd%",two.Const(.15),900,"team"),
      GiveStat(two,"全队移动速度","movespd%",two.Const(.15),900,"team"));
    AddTalent(pkg,"c2",two);
    var g=new SkillCanvas("恩眷万民的狮牙");
    g.Resource(BreezeStart,999999);
    var field=Garden(g,"蒲公英之风 · 守护","active",600);
    g.Wire(g.Entry("爆发领域展开","change",variable:BreezeStart),field);
    var current=g.N("summarize","进出领域的队员",n=>{n.Text="max";n.Key="id";});
    Target(g,current,"current");
    var hit=Watch(g,"struck","受击结算完毕（含护盾挡下）");
    var recipient=Property(g,hit,"id");
    var init=g.Entry("为每位队员登记减伤","init");
    BlueprintNode enter=null,leave=null,spend=null;
    var bind=new List<BlueprintNode>{init};
    for(int i=4;i>=1;i--){
      var name="队员 "+i+" · ";
      string inside=name+"在领域内",left=name+"离场保护",charges=name+"剩余减伤次数";
      g.Resource(inside,1);g.Resource(charges,3);
      var selected=g.Op("eq",current,g.Const(i));
      enter=If(g,selected,name+"进入",g.Set(inside,1),enter);
      leave=If(g,selected,name+"离开",Steps(g,g.Set(inside,0),g.Set(charges,3),Status(g,left,600)),leave);
      var after=AllTrue(g,InTime(g,left),Is(g,charges));
      var protectedNow=g.Op("or",Is(g,inside),after,"领域中或离场保护中");
      var reduction=GiveStat(g,name+"受到伤害降低","taken%",g.Choose(protectedNow,g.Const(-.35),g.Const(0)));
      g.Wire(RoyalMember(g,i),reduction,"objects","objects");bind.Add(reduction);
      var counted=AllTrue(g,g.Op("eq",recipient,g.Const(i)),g.Op("not",Is(g,inside)),after);
      spend=If(g,counted,name+"离场后受到攻击",g.Add(charges,-1),spend);
    }
    g.Chain([..bind]);g.Wire(field,enter,"in","enter");g.Wire(field,leave,"in","leave");g.Wire(hit,spend);
    AddTalent(pkg,"c6",g);
  }
  void BreezeSword(SkillCanvas g,BlueprintNode m,CastData p){
    g.Resource(BreezeHold,1);
    const string stored="风压剑 · 实际蓄力帧";
    g.Resource(stored,300);
    var requested=g.Op("max",g.Const(0),Param(g,"hold","长按帧数","最多 300 帧，每秒消耗 20 点体力。满 60 帧触发一命，体力不足时提前松手。"));
    var perSecond=g.Const(20,"长按每秒体力消耗");
    var cost=g.Op("divide",perSecond,g.Const(60),"每帧体力消耗");
    var affordable=g.Op("floor",g.Op("add",g.Op("divide",g.Query("stamina"),cost),g.Const(1e-7)),null,"当前体力能维持的帧数");
    var wait=g.Op("min",g.Op("min",g.Const(300),requested),affordable,"实际蓄力时长");
    BlueprintNode Frame(int n)=>g.Op("add",wait,g.Const(n));
    g.Data(Frame(p.Length),m,"length");g.Data(Frame(p.Queue),m,"queue");g.Data(Frame(p.CDAt),m,"cooldownDelay");
    foreach(var (k,v) in p.Frames)g.Data(Frame(v),m,"after_"+k);
    var hit=ActionHit(g,"风压剑",p.Hits[0],"skill","风压剑",flightFrames:Frame(21));
    var bonus=g.Cmd("skillHitStat","风压剑伤害提升",value:g.Const(.4),configure:n=>n.Stat="dmg%");
    g.Respond(hit,"before",If(g,AllTrue(g,Is(g,BreezeHold),g.Op("ge",g.Get(stored),g.Const(60))),"长按至少一秒",bonus));
    var roll=DrawReal(g,"追加微粒抽样");
    var main=g.Cmd("skillParticle","两枚风元素微粒","风压剑",2,configure:n=>{n.Element="anemo";n.ICD=18;n.Hitlag=true;});
    var extra=g.Cmd("skillParticle","额外一枚风元素微粒","风压剑追加",1,configure:n=>n.Element="anemo");
    const string interval="风压剑追加间隔";
    FirstResponse(g,hit,Steps(g,main,g.Test(g.Op("not",Has(g,interval))),HaltStatus(g,interval,60),roll,g.Test(g.Op("lt",roll,g.Const(.67))),extra));
    var pay=g.Cmd("skillSpendStamina","逐帧消耗体力",value:g.Op("min",g.Query("stamina"),cost),configure:n=>n.Hitlag=true);
    var pull=Vacuum(g,"风压剑 · 蓄力牵引",1,g.Get(stored),FacingPoint(g,"x",1.5),FacingPoint(g,"y",1.5),10,g.Const(0,"内圈半径"),
      (w,i)=>{
        var fast=AllTrue(g,Is(g,BreezeHold),g.Op("gt",i,g.Const(60),"长按超过一秒"));
        return new(g.Choose(fast,g.Const(4),g.Const(2),"牵引强度"),g.Const(2,"距离衰减"),null,g.Op("le",w,g.Const(150),"可牵引重量"));
      },tick:pay);
    var start=If(g,Is(g,stored),"仅长按持续牵引",pull);
    g.Chain(g.Entry("释放风压剑","begin"),g.Write(stored,wait),Seq(g,hit,start));
  }
  void Dandelion(SkillCanvas g,CastData p){
    FlagInputs(g,BreezeReturn,BreezeLower);g.Resource(BreezeStart,999999);
    g.Resource(BreezeBase,1000000).Real=true;g.Resource(BreezeGiven,100).Real=true;
    var count=g.Op("max",g.Const(1),Param(g,"enter","进出次数","包含首次进入，结束时另算一次离开。",1));
    var input=Param(g,"enter_delay","进出间隔","单位为帧。省略时按 600 帧均分。",-1);
    var gap=g.Choose(g.Op("lt",input,g.Const(0)),g.Op("floor",g.Op("divide",g.Const(600),count)),input,"每次进出间隔");
    var first=ActionHit(g,"蒲公英之风",p.Hits[0],"burst","初始伤害");
    var loop=g.N("skillRepeat","安排进出命中",n=>n.Num=1);g.Data(count,loop,"count");
    var when=g.Op("add",g.Const(40),g.Op("multiply",gap,g.Op("subtract",loop,g.Const(1))));
    var edge=ActionHit(g,"蒲公英之风 · 进出",p.Hits[1],"burst","进出伤害",flightFrames:when);
    g.Wire(loop,edge,"in","each");
    var end=ActionHit(g,"蒲公英之风 · 领域消失",p.Hits[2],"burst","离开伤害");
    BlueprintNode Heal(int row,string recipient,string title){
      var add=g.Op("multiply",g.Get(BreezeBase),TalentBy(g,2,row,title+"倍率"));
      return Healing(g,title,g.Op("add",add,TalentBy(g,2,row+1,"固定治疗量")),recipient,g.Get(BreezeGiven));
    }
    const string circle="蒲公英领域",enemies="领域内的敌人";
    var own=Garden(g,circle,"active",641);
    var foes=Garden(g,enemies,"enemies",641);
    var lower=Slot(g,enemies,g.N("skillEachMember","逐个降低风元素抗性"));
    g.Wire(lower,Shred(g,BreezeLower,"anemo",g.Const(-.4),72,"current"),"in","each");
    var c4=If(g,Is(g,BreezeLower),"四命降低风抗",lower);
    var each=Slot(g,circle,g.N("skillEachMember","前台角色在领域内"));
    g.Wire(each,Steps(g,Heal(2,"active","领域持续治疗"),g.Cmd("skillSelfSwirl","扩散前台角色附着的元素","蒲公英领域",1)),"in","each");
    var tick=PulseTask(g,"每秒治疗、扩散并刷新减抗",100,60,10,Seq(g,each,c4));
    var open=Steps(g,Heal(0,"team","全队初始治疗"),g.Add(BreezeStart,1));
    var recover=If(g,Is(g,BreezeReturn),"突破四阶",g.Cmd("skillEnergy",BreezeReturn,BreezeReturn,16));
    g.Chain(g.Entry("展开蒲公英领域","begin"),g.Write(BreezeBase,g.Query("atk")),g.Write(BreezeGiven,Given(g)),first,loop,end,own,foes,
      g.Timer(39,"首次减抗",c4,"independent"),g.Timer(40,"初始治疗与减伤",open,"independent"),tick,g.Timer(41,"扣能后返还",recover,"independent"));
  }
}
