namespace Rotation;

sealed partial class AtomicActors {
  const string Lantern="幽焰显迹",LanternStorm="北国枪阵",LanternC1="拨开雪翳之幕",LanternC2="渡越魍魉之墙",
    LanternCD="北国枪阵 · 接续间隔",LanternSync="雷霆交响",LanternWall="渡越魍魉之墙 · 待触发",
    LanternMode="扈圣魔枪 · 起手状态",LanternParticle="幽焰显迹 · 产球间隔";
  static void LanternInput(SkillCanvas root){
    root.Resource(LanternMode,1,0,false,true);
    root.Wire(root.Entry("记录普通攻击形态","begin"),root.Write(LanternMode,root.Choose(Has(root,Lantern),root.Const(1),root.Const(0))));
  }
  void LanternNormal(SkillCanvas g,HitData h,int i,int j,BlueprintNode plain){
    var electric=h with{Element="electro",NoInfusion=true};
    int row=1+i+j+(i==4?1:0);
    BlueprintNode Shot()=>ActionHit(g,"幽焰显迹 · 第 "+(i+1)+" 段",electric,"normal","幽焰显迹",rate:TalentBy(g,1,row,"强化普攻倍率"));
    var regular=Shot();var enhanced=Shot();
    BlueprintNode Spark(){
      var give=g.Cmd("skillParticle","产生雷元素微粒",LanternParticle,1,configure:n=>n.Element="electro");
      return If(g,g.Op("not",Has(g,LanternParticle)),"每两秒一次",Steps(g,HaltStatus(g,LanternParticle,120),give));
    }
    FirstResponse(g,regular,Spark());
    FirstResponse(g,enhanced,Seq(g,Spark(),LunarDischarge(g,LanternC2,.5,2.5,"current",20)));
    var attack=If(g,Has(g,LanternWall),"第一击消耗二命",Steps(g,Status(g,LanternWall,0),enhanced),regular);
    If(g,Is(g,LanternMode),"起手时处于幽焰显迹",attack,plain);
  }
  BlueprintNode LanternCharge(SkillCanvas g,HitData h,BlueprintNode plain){
    var enhanced=ActionHit(g,"幽焰显迹 · 重击",h with{Element="electro",NoInfusion=true},"charge","幽焰显迹",rate:TalentBy(g,1,7,"战技重击倍率"));
    return If(g,Has(g,Lantern),"幽焰显迹强化",enhanced,plain);
  }
  static void AlternateTiming(SkillCanvas root,BlueprintNode m,CastData p,BlueprintNode special,int length,int queue,Dictionary<string,int> after){
    void Pick(string key,int a,int b)=>root.Data(root.Choose(special,root.Const(b),root.Const(a),"切换动作帧"),m,key);
    Pick("length",p.Length,length);Pick("queue",p.Queue,queue);
    foreach(string key in p.Frames.Keys.Union(after.Keys)){
      m.Timing.Cancel.TryAdd(key,p.Length);
      Pick("after_"+key,p.Frames.GetValueOrDefault(key,p.Length),after.GetValueOrDefault(key,length));
    }
  }
  void LanternSkill(SkillCanvas root,BlueprintNode m,CastData p){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,Lantern));
    FlagInputs(root,LanternC1,LanternC2);
    var mode=Has(root,Lantern);
    root.Data(mode,m,"followup");root.Data(mode,m,"keepCooldown");
    var left=root.Op("max",root.Query("status",LanternCD),root.Const(1));
    root.Data(root.Choose(Has(root,LanternCD),left,root.Const(0),"北国枪阵单独冷却"),m,"followupCD");
    AlternateTiming(root,m,p,mode,42,26,new(){["attack"]=28,["burst"]=28,["dash"]=26,["jump"]=26,["walk"]=32});
    root.Chain(root.Entry("退场","swap"),root.Test(Has(root,Lantern),"处于幽焰显迹"),Status(root,Lantern,0),Status(root,LanternCD,0),Status(root,LanternSync,0));
    var g=root.Cue("spear",Title(1),0,false,"hits","元素战技");
    var prep=ActionHit(g,"幽焰显迹 · 唤起",p.Hits[0],"untyped","幽焰显迹");
    var start=Steps(g,prep,HaltStatus(g,Lantern,619),g.Timer(619,"结束接续冷却",Status(g,LanternCD,0),"independentCharacter"));
    var spec=Spell(1,0,"electro",4,23,0,snapshot:23,kind:"none") with{Shape="box",Length=6};
    var hit=ActionHit(g,LanternStorm,spec,"skill","北国枪阵");
    var cool=If(g,Is(g,LanternC1),LanternC1,Status(g,LanternCD,240),Status(g,LanternCD,360));
    var two=If(g,Is(g,LanternC2),LanternC2,HaltStatus(g,LanternWall,360));
    If(g,Has(g,Lantern),"再次施放时打出北国枪阵",ChainParts(g,hit,cool,HaltStatus(g,LanternSync,360),two),start);
  }
  void NightVisitor(SkillCanvas root,BlueprintNode m,CastData p){
    var follow=Has(root,LanternSync);
    root.Data(follow,m,"burstFollowup");
    root.Data(root.Choose(follow,root.Const(30),root.Const(80),"雷霆交响消耗 30 点能量"),m,"energyCost");
    root.Data(root.Choose(follow,root.Const(3),root.Const(4)),m,"energyAt");
    AlternateTiming(root,m,p,follow,81,50,new(){["attack"]=53,["skill"]=53,["dash"]=51,["jump"]=50,["walk"]=58});
    var g=root.Cue("symphony",Title(2),0,false,"hits","元素爆发");
    BlueprintNode Direct(string name,int row,int at,int snap=0){
      var h=Spell(2,row,"electro",7,at,0,0,snap,kind:"none") with{IgnoreDefense=1};
      return ActionHit(g,name,h,"directlunarcharged","月感电");
    }
    var cloud=g.Op("gt",g.Query("worldStatus","lunarcharged-cloud","雷云剩余帧"),g.Const(0));
    var second=If(g,g.Op("and",MoonsignFull(g),cloud),"满辉且场上存在雷云",Direct("雷霆交响 · 追加",4,62,44));
    var shortCast=ChainParts(g,Direct(LanternSync,3,44,44),second,Status(g,LanternSync,0));
    var initial=ActionHit(g,"旧仪 · 初始伤害",Spell(2,0,"electro",7,0,0,kind:"none"),"burst","元素爆发");
    BlueprintNode Mid(int i)=>Direct("旧仪 · 第 "+i+" 道月感电",1,17+9*(i-1));
    var extra=If(g,MoonsignFull(g),"满辉追加两击",Steps(g,Mid(3),Mid(4)));
    var full=ChainParts(g,initial,Mid(1),Mid(2),extra,Direct("旧仪 · 终结",2,71));
    If(g,Has(g,LanternSync),"选择雷霆交响或旧仪",shortCast,g.Timer(93,"旧仪 · 命中时取面板",full,"independentCharacter"));
  }
}
