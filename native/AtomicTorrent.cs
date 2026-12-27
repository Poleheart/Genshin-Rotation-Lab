namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode BeamTimer(SkillCanvas g,string key,int first,int interval){
    return Slot(g,key,g.N("skillCycle",key,n=>{n.Delay=first;n.Num=interval;n.Duration=0;n.Max=0;n.PerCast=true;n.Text="replace";}));
  }
  static BlueprintNode Since(SkillCanvas g,BlueprintNode clock){
    var seconds=g.N("add","喷射已持续帧");
    g.Wire(clock,seconds,"a","elapsed");g.Data(g.Const(0),seconds,"b");return seconds;
  }
  const string WaterDrain="衡平推裁 · 生命值损耗";
  static void WaterTimers(SkillCanvas g){
    var end=WaterEnd(g);
    var cut=g.Op("lt",g.Get(WaterLimit),g.Get(WaterLength),"指定段数提前结束");
    BlueprintNode Emit(BlueprintNode time){
      var last=g.Op("and",cut,g.Op("eq",time,g.Get(WaterLimit)),"达到提前结束段数");
      return Seq(g,g.Invoke("wave"),If(g,last,"须接取消动作",WaterGate(g,true)));
    }
    var first=g.Timer(6,"第六帧首次喷射",Emit(g.Const(6)),"cast");
    var tick=BeamTimer(g,"衡平推裁 · 周期出伤",28,25);
    var elapsed=Since(g,tick);
    var remaining=g.Op("subtract",end,elapsed,"距结束帧数");
    var edge=g.Op("and",g.Op("gt",remaining,g.Const(0)),g.Op("lt",remaining,g.Const(25)),"末段不足 25 帧");
    var tail=g.Timer(20,"结束时补足最后一段",g.Invoke("wave"),"cast");g.Data(remaining,tail,"delay");
    var step=Seq(g,Emit(elapsed),If(g,edge,"末段提前结算",tail));
    g.Wire(tick,If(g,g.Op("le",elapsed,end),"未到喷射终点",step),"in","pulse");
    var drain=BeamTimer(g,WaterDrain,40,30);
    drain.PerCast=false;drain.Duration=1200;
    Target(g,drain,"self","clock");
    var hp=new AtomicEffects(g).Actor("hpRatio");
    var enough=g.Op("and",g.Op("le",Since(g,drain),WaterEnd(g)),g.Op("gt",hp,g.Const(.5)),"仍在喷射且生命值高于一半");
    var amount=Scale(g,g.Query("hp"),.08,"生命值上限的 8%");
    var loss=g.Cmd("skillDrain","衡平推裁 · 消耗生命值","衡平推裁",value:amount,configure:n=>n.Who="self");
    g.Wire(drain,If(g,enough,"扣除生命值",loss),"in","pulse");
    var absorb=BeamTimer(g,"六命 · 检查附近的源水之滴",18,18);
    Target(g,absorb,"self","clock");
    var left=g.Op("subtract",g.Get(WaterLength),Since(g,absorb),"剩余喷射帧数");
    var extend=g.Op("and",g.Op("ge",left,g.Const(0)),g.Op("le",left,g.Const(60)),"剩余时间不超过一秒");
    g.Wire(absorb,If(g,g.Op("and",extend,g.Op("lt",Since(g,absorb),g.Get(WaterLimit))),"延长衡平推裁",PickWater(g,true)),"in","pulse");
    g.Chain(first,tick,drain,If(g,Is(g,WaterC6),"解锁第六命",absorb));
  }
  static readonly string[] WaterReactions=["bloom","lunarbloom","crystallize","electrocharged","lunarcharged","lunarcrystallize","frozen","swirl","vaporize"];
  static string DragonKey(string element)=>"遗龙之荣 · "+StackOptions.Reactions[element];
  static BlueprintNode DragonLevel(SkillCanvas g){
    var values=new Queue<BlueprintNode>();values.Enqueue(g.Get(WaterC1));
    foreach(var kind in WaterReactions)values.Enqueue(g.Choose(Has(g,DragonKey(kind)),g.Const(1),g.Const(0),StackOptions.Reactions[kind]));
    while(values.Count>1)values.Enqueue(g.Op("add",values.Dequeue(),values.Dequeue(),"反应种数"));
    var value=values.Dequeue();
    return g.Choose(HasAsc(g,1),g.Op("min",g.Const(3),value,"层数上限"),g.Const(0),"遗龙之荣层数");
  }
  void Wave(SkillCanvas g){
    var levels=DragonLevel(g);
    var bonus=g.Const(1,"无增幅");
    foreach(var (i,v) in new[]{(1,1.1),(2,1.25),(3,1.6)})
      bonus=g.Choose(g.Op("ge",levels,g.Const(i)),g.Const(v),bonus,i+" 层增幅");
    var cd=g.Choose(Is(g,WaterC2),Scale(g,levels,.14,"每层暴击伤害增加 14%"),g.Const(0),"第二命暴击伤害");
    var baseRate=g.Op("multiply",Ratio(g,0,1,"衡平推裁倍率"),bonus,"按层数提高重击倍率");
    var special=g.N("skillHitStat","此击暴击伤害",n=>n.Stat="cd");g.Data(cd,special);
    var data=Spell(0,1,"hydro",3.5,0,0,kind:"pierce",icd:"charge") with{Shape="box",Length=15,Scaling="hp"};
    var direct=ActionHit(g,"衡平推裁",data,"charge","重击",rate:baseRate);
    var delay=g.Op("add",g.Get(WaterLead),g.Get(WaterDelay),"本次蓄力总帧数");
    var last=g.Op("add",delay,g.Get(WaterLength),"包括源水之滴延长的自然结束帧");
    var finish=g.Op("eq",new AtomicEffects(g).Actor("motionFrames"),last,"当前为自然收招");
    StrikeNodes.Show(direct,"finalPulse");g.Data(finish,direct,"finalPulse");
    var spin=ActionHit(g,"衡平推裁 · 旋转",data with{Shape="circle",Width=15,Length=0},"charge","重击",rate:baseRate);
    var extra=data with{Center="primary",Shape="circle",Width=.5,Length=0,Delay=29,Snapshot=29,ICD="pair",IcdTag="NeuvilletteC6",IcdGroup="Default"};
    var pair=new List<BlueprintNode>();
    for(int i=1;i<=2;i++){
      var hit=ActionHit(g,"洪流 · "+i,extra,"charge","洪流",rate:Scale(g,bonus,.1,"生命值上限的 10%"),keepCallbacks:true);
      g.Wire(hit,special,"in","before");pair.Add(hit);
    }
    const string key="洪流 · 触发间隔";
    var ready=g.Op("and",Is(g,WaterC6),g.Op("not",Has(g,key)),"六命已解锁且洪流就绪");
    var torrents=If(g,ready,"发射两道洪流",Steps(g,HaltStatus(g,key,120),pair[0],pair[1]));
    foreach(var hit in new[]{direct,spin}){
      g.Wire(hit,special,"in","before");g.Wire(hit,torrents,"in","contact");
    }
    var rotate=g.Op("eq",Param(g,"spin","旋转喷射","1 用半径 15 米圆形表示转圈扫过的范围，0 使用正面矩形。"),g.Const(1));
    If(g,rotate,"是否转圈",spin,direct);
  }
  static void WaterTraits(J pkg){
    var g=new SkillCanvas("古海孑遗的权柄");
    var trigger=Watch(g,"reaction","队伍触发元素反应");
    BlueprintNode chain=null;
    foreach(string type in WaterReactions){
      var key=DragonKey(type);
      var kind=g.N("eventKey",StackOptions.Reactions[type],n=>n.Key=type);
      if(type is "swirl" or "crystallize"){
        var hydro=g.N("eventElement","扩散或结晶的元素是水",n=>n.Element="hydro");
        g.Wire(trigger,hydro,"elementId","field.reactedElement");kind=g.Op("and",kind,hydro);
      }
      chain=If(g,kind,key,HaltStatus(g,key,1800),chain);
    }
    g.Wire(trigger,chain);AddTalent(pkg,"a1",g);
    TraitSwitch(pkg,"c1","一命 · 登场时持有一层遗龙之荣",WaterC1);
    TraitSwitch(pkg,"c2","二命 · 遗龙之荣提高暴击伤害",WaterC2);
    TraitSwitch(pkg,"c6","六命 · 延长衡平推裁并产生洪流",WaterC6);
    const string gate="四命 · 源水之滴间隔",index="四命 · 生成序号";
    var c=new SkillCanvas("四命 · 接受治疗时产生源水之滴");c.Resource(index,4);
    var heal=Watch(c,"heal","角色受到治疗");var p=new AtomicEffects(c);
    var self=c.Op("eq",Property(c,heal,"id"),p.Actor("id"),"自身受到治疗");
    var allowed=p.All(p.All(self,p.Actor("isActive")),c.Op("not",Has(c,gate)));
    var disk=Disk(c,"源水之滴的随机位置",1.3,3);
    var y=c.N("add","前方八米");c.Wire(disk,y,"a","y");c.Data(c.Const(8),y,"b");
    BlueprintNode place=null;
    for(int i=4;i>=1;i--){
      var slot="源水之滴 · 四命 "+i;
      var item=Slot(c,slot,c.N("skillHost",slot,n=>{n.Duration=878;n.Text="replace";n.ObjectClass=WaterClass;n.ShareClass=true;n.ScenePickup=true;}));
      c.Data(disk,item,"offsetX");c.Data(y,item,"offsetY");
      place=If(c,c.Op("eq",c.Get(index),c.Const(i)),"第四命 · 第 "+i+" 槽",item,place);
    }
    var next=c.Choose(c.Op("ge",c.Get(index),c.Const(4)),c.Const(1),c.Op("add",c.Get(index),c.Const(1)),"循环使用四个槽位");
    c.Chain(heal,c.Test(allowed,"在场且允许生成"),HaltStatus(c,gate,240),disk,c.Write(index,next),place);
    AddTalent(pkg,"c4",c);
  }
}
