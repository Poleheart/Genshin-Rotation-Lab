namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode CreateClearDrop(SkillCanvas g){
    BlueprintNode Drop(int slot){
      var point=Disk(g,"第 "+(slot+1)+" 枚的散布",.3,3);
      return SpawnWater(g,slot,point,g.Const(0),g.Const(3.5),4,i=>"源水之滴 · 露滴 "+(i+1));
    }
    var branch=Drop(3);
    for(int i=2;i>=0;i--)branch=If(g,g.Op("eq",g.Get(ClearDrops),g.Const(i)),"生成第 "+(i+1)+" 枚",Drop(i),branch);
    var next=Seq(g,branch,Steps(g,g.Add(ClearDrops,1),HaltStatus(g,ClearGate,60)),"记录生成数与冷却");
    var fewer=g.Op("lt",g.Get(ClearDrops),g.Const(4),"本次还未生成四枚");
    return If(g,g.Op("and",HasAsc(g,1),g.Op("and",fewer,g.Op("not",Has(g,ClearGate)))),"无染的澈水",next);
  }
  BlueprintNode Dripping(SkillCanvas g,BlueprintNode ticks){
    var a=new AtomicEffects(g);
    var power=g.Op("multiply",TalentBy(g,1,2,"充盈 · 露滴附加倍率"),g.Query("hp"),"额外伤害");
    var loss=Scale(g,g.Query("hp"),.04,"生命值上限的 4%");
    var drain=g.Cmd("skillDrain","充盈 · 损耗生命值","充盈",value:loss,configure:n=>n.Who="self");
    var add=g.Change(SurgeBoost,Scale(g,loss,.45,"喷发激流的提高值"));
    var accumulate=If(g,HasAsc(g),"澄明的净水 · 至多 5000",add);
    var deduct=If(g,g.Op("not",Has(g,DripGate)),"本秒首次充盈",Seq(g,accumulate,Steps(g,drain,HaltStatus(g,DripGate,54))));
    var consume=Steps(g,g.Write(DripFlat,power),deduct);
    var above=g.Op("gt",a.Actor("hpRatio"),g.Const(.5),"生命值超过一半");
    var pay=If(g,above,"充盈就绪",consume,g.Set(DripFlat,0));
    var h=Spell(1,1,"hydro",.3,1,0,center:"primary",kind:"slash",icd:"pair") with{
      Shape="box",Y=-.4,Length=1.3,IcdTag="TravelerDewdrop",IcdGroup="TravelerDewdrop"
    };
    var travel=Param(g,"travel","露滴飞行帧","长按时每枚露滴的额外飞行时间，默认 6 帧。",6);
    var delay=g.Op("add",g.Const(1),g.Op("max",g.Const(0),travel),"露滴命中延迟");
    var hit=ActionHit(g,"露滴",h,"hold","水纹剑 · 长按",flat:g.Get(DripFlat),flightFrames:delay,keepCallbacks:true);
    var restore=If(g,g.Op("and",ConsAt(g,4),g.Op("not",Has(g,WardGate))),"四命 · 命中补充护盾",
      Steps(g,HaltStatus(g,WardGate,120),g.Invoke("waterShield")));
    FirstResponse(g,hit,Seq(g,CreateClearDrop(g),restore));
    var clock=PulseTask(g,"每 15 帧发射一枚露滴",54,15,22,Seq(g,pay,hit),true);
    g.Data(ticks,clock,"count");
    return clock;
  }
}
