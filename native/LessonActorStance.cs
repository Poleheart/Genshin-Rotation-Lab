namespace Rotation;

sealed partial class FrostGraphs {
  internal const string Stance="普通攻击起手形态", Full="霜印额外上限", FirstPulse="已结算首次脉冲",
      Shell="首次脉冲霜印", Flat="满层附加值", Refund="首次脉冲回能", RepeatRate="寒星追击倍率", Pursuit="寒星 · 延迟追击";
  internal static void Forms(J package,double percent=150,int cancel=20){
    var zone=Read(package,"burst");var call=ZoneCall(zone);var g=SkillCanvas.LessonPart(zone);
    if(!zone.Nodes.Any(n=>n.Type=="skillVar"&&n.Key==Inside)){
      g.Resource(Inside,1);
      BlueprintNode Select(int value)=>Steps(g,g.Set(Inside,value),g.Cmd("skillSetNormal","下一段从 A1 开始",fallback:1));
      g.Respond(call,Socket("enter"),Select(1));
      g.Respond(call,Socket("leave"),Select(0));
      g.Respond(call,Socket("end"),Select(0));
      Save(package,"burst",zone);
    }
    for(int i=1;i<=3;i++){
      var key="attack"+i;
      var d=Read(package,key);
      var root=SkillCanvas.LessonPart(d);
      var motion=d.Nodes.FirstOrDefault(n=>n.Type=="skillMotion");
      if(motion!=null){motion.Timing.Queue=Math.Min(29,cancel-1);motion.Timing.Cancel["dash"]=cancel;}
      var existing=Nodes(d).FirstOrDefault(n=>n.Type=="constant"&&n.Name=="境内倍率");
      if(existing!=null)existing.Value=percent/100;
      else{
        root.Resource(Inside,1);
        root.Resource(Stance,1,0,false,true);
        root.Chain(root.Entry("起手锁定形态","begin"),root.Write(Stance,root.Get(Inside)));
        var group=d.Groups.FirstOrDefault(x=>x.Nodes.Any(n=>n.Type=="skillDamage"))
          ??throw new InvalidDataException("请先打开第 "+i+" 段的源图，找到普通攻击伤害请求所在的节点组。");
        var h=SkillCanvas.LessonPart(d,group);
        var damage=group.Nodes.First(x=>x.Type=="skillDamage");
        var edge=group.Links.Single(e=>e.To.Node==damage.Id&&e.To.Port=="value");
        var chosen=h.Choose(Is(h,Stance),h.Const(percent/100,"境内倍率"),h.Const(1),"以起手形态结算");
        var result=h.N("multiply","本段最终倍率");
        edge.To=new(result.Id,"a");h.Data(chosen,result,"b");h.Data(result,damage);
      }
      Save(package,key,d);
    }
  }

  static BlueprintNode Cap(SkillCanvas g)=>g.Op("add",g.Const(3),g.Get(Full),"当前霜印上限");
  static BlueprintNode Limit(SkillCanvas g,BlueprintNode requested)=>
      g.Op("min",requested,g.Op("subtract",Cap(g),g.Get(SealName),"可获得的层数"),"限制加层数量");
  static BlueprintNode Named(SkillCanvas g,string key,int maximum=100000,bool real=false){
    var v=g.Doc.Nodes.FirstOrDefault(n=>n.Type=="skillVar"&&n.Key==key)??g.Resource(key,maximum);
    v.Max=maximum;v.Real=real;return v;
  }
  static void Trait(J pkg,string slot,string key,int amount,int max=100000,bool real=false){
    var g=new SkillCanvas(TraitNames[slot]);
    BlueprintNode action;
    if(slot is "c3" or "c5")action=Upgrade(g,key,amount);
    else{
      Named(g,key,max,real);
      action=g.Write(key,g.Const(real?amount/100d:amount,"课程表 · "+key));
    }
    g.Chain(g.Entry("满足突破或命座条件","init"),action);
    Mount(pkg,slot,g);
  }
  internal static void Passives(J package,int first=1,int flat=100,int plus=1,int eLevel=3,
      int refund=8,int qLevel=3,int chase=80,int delay=12){
    Trait(package,"a1",Shell,first);
    Trait(package,"a4",Flat,flat);
    Trait(package,"c2",Full,plus,10);
    Trait(package,"c3","skill",eLevel);
    Trait(package,"c4",Refund,refund);
    Trait(package,"c5","burst",qLevel);
    Trait(package,"c6",RepeatRate,chase,100000,true);
    var e=Read(package,"skill");var q=Read(package,"burst");var z=Read(package,"charge");
    var es=SkillCanvas.LessonPart(e);var qs=SkillCanvas.LessonPart(q);var zs=SkillCanvas.LessonPart(z);
    foreach(var root in new[]{es,qs,zs}){
      Named(root,SealName,13);
      Named(root,Full,10);
    }
    Named(zs,ChargeStock,13);
    Named(zs,Flat);Named(zs,RepeatRate,100000,true);
    Named(qs,Shell);Named(qs,Refund);
    if(!q.Nodes.Any(n=>n.Type=="skillVar"&&n.Key==FirstPulse)){
      // E and the passive share the same limit, but use separate sources.
      var delta=Nodes(e).FirstOrDefault(n=>n.Type=="skillAdd"&&n.Stack==SealName)
        ??throw new InvalidDataException("未找到战技的霜印加层节点，请打开战技组调整上限。");
      var sub=e.Groups.FirstOrDefault(x=>x.Nodes.Contains(delta));
      var hit=SkillCanvas.LessonPart(e,sub);
      var amount=(sub?.Links??e.Links).FirstOrDefault(l=>l.To.Node==delta.Id&&l.To.Port=="value");
      var room=hit.Op("subtract",Cap(hit),hit.Get(SealName),"离霜印上限的空间");
      var gain=hit.N("min","本次获得的霜印");hit.Data(room,gain,"b");
      if(amount!=null)amount.To=new(gain.Id,"a");else hit.Data(hit.Const(delta.Value),gain,"a");
      hit.Data(gain,delta);
      // A fresh guard for every cast. Enemy count is read after the single
      // request settles. A miss does not close the gate.
      qs.Resource(FirstPulse,1);
      qs.Respond(ZoneCall(q),"then",qs.Set(FirstPulse,0));
      var pulse=q.Nodes.FirstOrDefault(n=>n.Type=="skillLaunch")??throw new InvalidDataException("请先接通结界的脉冲攻击。");
      var gate=Complete(qs,pulse);
      var bonus=qs.Group("once","首次有效脉冲 · 计数与回能");
      bonus.Chain(bonus.Test(bonus.Op("not",Is(bonus,FirstPulse)),"这一轮首次有效"),
        bonus.Set(FirstPulse,1),bonus.Change(SealName,Limit(bonus,bonus.Get(Shell))),
        bonus.Test(Is(bonus,Refund),"四命已启用"),
        bonus.Cmd("skillEnergy","为结界创建者恢复能量","雪回",value:bonus.Get(Refund),configure:n=>n.Who="self"));
      qs.Wire(gate,qs.Invoke("once"));
      // The charged hit takes the count at cast start. Full-stack bonuses
      // and the one follow-up are keyed to the primary settled attack.
      var group=z.Groups.FirstOrDefault(b=>b.Nodes.Any(n=>n.Type=="skillAdd"&&n.Stack==SealName))
        ??throw new InvalidDataException("请在重击时间轴的命中组里保留有效命中后扣层。");
      var c=SkillCanvas.LessonPart(z,group);
      var strike=group.Nodes.FirstOrDefault(n=>n.Type=="skillLaunch"&&group.Links.Any(l=>l.From.Node==n.Id&&l.From.Port=="complete"))
        ??throw new InvalidDataException("请在有层的重击发射节点使用「全部结算完成」回调。");
      var damage=group.Nodes.Single(x=>x.Id==group.Links.Single(l=>l.To.Node==strike.Id&&l.To.Port=="damage").From.Node);
      var full=c.Op("ge",c.Get(ChargeStock),Cap(c),"起手时霜印已满");
      c.Data(c.Choose(full,c.Get(Flat),c.Const(0),"盈霜 · 一份附加值"),damage,"flat");
      var spend=group.Nodes.Single(n=>n.Type=="skillAdd"&&n.Stack==SealName);
      var read=Part(c,"skillAttackRead","本次原发攻击");c.Wire(strike,read,"ref","attack");
      var notFollow=c.N("not","排除追击");c.Wire(read,notFollow,"a","follow");
      var parent=c.N("eq","无父命中");c.Wire(read,parent,"a","parent");c.Data(c.Const(0),parent,"b");
      var ok=c.Op("and",c.Op("and",full,Is(c,RepeatRate)),c.Op("and",notFollow,parent),"六命且满层原发");
      var extra=Shot(c,Pursuit,"cryo","charge",c.Get(RepeatRate),radius:8,delay:delay);
      c.Respond(spend,"then",If(c,ok,"仅追加一次",extra));
    }else{
      var flight=Nodes(z).FirstOrDefault(n=>n.Type=="skillFlight");
      if(flight!=null)flight.Delay=delay;
    }
    Save(package,"skill",e);Save(package,"burst",q);Save(package,"charge",z);
  }
  internal static async Task<J> Hard(){
    var p=await Medium();Table(p);Zone(p);Pulses(p);Share(p);Forms(p);Passives(p);return p;
  }
}
