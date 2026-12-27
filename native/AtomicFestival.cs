namespace Rotation;

sealed partial class AtomicActors {
  const string EmberDance="焰硝庭火舞",SparkRise="袖火百景图",SparkStacks="袖火百景图 · 层数",SparkShare="炎昼风物诗",
    SparkMark="琉金火光",SparkRed="赤玉琉金",SparkVolley="长野原龙势流星群",SparkCraft="花火职人心得",SparkGate="琉金火光 · 引爆间隔";
  static void FestivalTraits(J pkg){
    TalentFlags(pkg,("a1",SparkRise),("a4",SparkShare),("c4",SparkCraft),("c6",SparkVolley));
    TraitSwitch(pkg,"c1",SparkRed,SparkRed);
    var c=new SkillCanvas("万灯送火");
    var hit=Watch(c,"damage","火元素攻击造成伤害");
    var pyro=c.N("eventElement","火元素",n=>n.Element="pyro");
    var ok=AllTrue(c,OwnSource(c,hit),pyro,TypeIs(c,"normal","charge","burst"));
    var buff=GiveStat(c,c.Doc.Name,"pyro%",c.Const(.25),360);buff.Hitlag=false;
    c.Chain(hit,c.Test(ok,"自身火元素攻击"),TestField(c,hit,"crit","伤害暴击"),buff);
    AddTalent(pkg,"c2",c);
  }
  static void FestivalSkill(SkillCanvas g){
    g.Resource(SparkStacks,10);
    var bonus=GiveStat(g,SparkRise,"pyro%",g.Choose(InTime(g,SparkRise),Scale(g,g.Get(SparkStacks),.02),g.Const(0)));
    g.Wire(g.Entry("初始化袖火百景图","init"),bonus);
    var reset=If(g,g.Op("not",Has(g,SparkRise)),"旧层数已失效",g.Set(SparkStacks,0));
    g.Chain(g.Entry("施放焰硝庭火舞","begin"),HaltStatus(g,EmberDance,611),reset);
    g.Wire(g.Entry("宵宫退场","swap"),Status(g,EmberDance,0));
  }
  static void FestivalInputs(SkillCanvas root){
    FlagInputs(root,SparkRise,SparkVolley);
    root.Resource(SparkStacks,10);
  }
  static BlueprintNode FestivalLayer(SkillCanvas g){
    var reset=If(g,g.Op("not",Has(g,SparkRise)),"重新开始叠层",g.Set(SparkStacks,0));
    var add=Steps(g,g.Add(SparkStacks,1),Status(g,SparkRise,180));
    return Steps(g,g.Test(AllTrue(g,Is(g,SparkRise),Has(g,EmberDance),HasFront(g)),"庭火舞期间前台命中"),Seq(g,reset,add));
  }
  void FestivalShot(SkillCanvas g,BlueprintNode normal,StepData p,int j){
    g.Respond(normal,"contact",FestivalLayer(g));
    var orb=g.Cmd("skillParticle","焰硝矢命中产生火元素微粒","焰硝庭火舞 · 产球间隔",1,configure:n=>{n.ICD=120;n.Hitlag=true;n.Element="pyro";});
    const string paid="本轮起手时庭火舞生效";
    var started=g.N("skillCounterRead",paid,n=>{n.Text="cast";n.Key=paid;});
    g.Respond(normal,"contact",If(g,g.Op("gt",started,g.Const(0)),"强化起手的箭矢可以产球",orb));
    if(j!=0)return;
    var total=p.Hits.Select(x=>g.N("talent","本段普通攻击倍率",n=>n.Table=[..x.Rate])).Aggregate((a,b)=>g.Op("add",a,b));
    var h=p.Hits[0];
    var time=g.Op("add",Param(g,"travel","飞行帧数","普通攻击箭矢飞行帧数",10),g.Const(h.Snapshot+5),"第一支箭后五帧");
    var extra=ActionHit(g,SparkVolley,h with{Element="pyro",ICD="normal",Snapshot=0,Travel=false},"normal","追加焰硝矢",
      rate:Scale(g,total,.6,"本段总倍率的六成"),snapshotFrames:g.Const(0),flightFrames:time,keepCallbacks:true);
    g.Respond(extra,"contact",FestivalLayer(g));
    var roll=DrawReal(g,"每段普攻独立判定一次");
    var draw=Steps(g,roll,g.Test(g.Op("lt",roll,g.Const(.5)),"一半概率追加焰硝矢"),extra);
    var record=g.N("skillCounterWrite","为本轮所有箭矢记录产球资格",n=>{n.Text="cast";n.Key=paid;n.Value=1;});
    var prepare=Steps(g,record,If(g,Is(g,SparkVolley),"六命 · 普攻起手判定",draw));
    g.Wire(normal,If(g,Has(g,EmberDance),"起手时处于庭火舞状态",prepare));
  }
  void FestivalSnapshot(SkillCanvas g,BlueprintNode snapshot){
    var el=g.N("menuValue","焰硝矢 · 火元素",n=>MenuCatalog.Configure(n,"attack/element","pyro"));
    var active=Has(g,EmberDance);
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(active,snapshot,"snapshotWhen");
    g.Data(g.Choose(active,TalentBy(g,1,0,"焰硝矢倍率系数"),g.Const(1),"快照时取强化倍率"),snapshot,"snapshotScale");
  }
  static void FestivalTransfer(SkillCanvas g){
    var marked=g.N("filterSet","标记持有者",n=>{n.Element="any";n.Text="player";n.Status="stable";n.WithStatus=SparkMark;});
    g.Wire(Members(g,"enemies"),marked,"input","objects");
    BlueprintNode Value(string k,string stat,string title){
      var node=g.N("summarize",title,n=>{n.Text="max";n.Key=k;n.Stat=stat;});
      g.Wire(marked,node,"objects","objects");return node;
    }
    var id=Value("id","","持有者的对象编号");
    var key=g.Op("subtract",g.Op("negate",id),g.Const(1),"转换为敌人编号");
    g.Observe("琉金火光目标",g.Op("max",g.Const(0),key));
    g.Observe("琉金火光剩余帧",Value("gameStatusLeft",SparkMark,"标记剩余帧"));
    g.Observe("琉金火光引爆间隔",Value("gameStatusLeft",SparkGate,"引爆冷却剩余帧"));

    var exit=Watch(g,"exit","持有琉金火光的敌人倒下");
    var bonus=GiveStat(g,SparkRed,"atk%",g.Const(.2),1200);bonus.Hitlag=false;
    var award=If(g,Is(g,SparkRed),"赤玉琉金",bonus);
    var nearest=g.N("filterSet","离原持有者最近的其他敌人",n=>{
      n.Text="victim";n.Element="any";n.Status="distance";n.Num=1;n.WithoutStatus=SparkMark;
    });
    g.Wire(Members(g,"undefeated"),nearest,"input","objects");
    var next=Iterate(g,nearest,"转移至最近的一名敌人");
    BlueprintNode Left(string k){
      var left=g.N("property",k+" · 原持有者剩余帧",n=>{n.Text="gameStatusLeft";n.Stat=k;});
      g.Wire(exit,left,"object","target");return left;
    }
    BlueprintNode Move(string k){
      var remaining=Left(k);
      var inherit=MarkFor(g,k,1);g.Data(remaining,inherit,"duration");
      return If(g,g.Op("gt",remaining,g.Const(0)),k+"仍有剩余",inherit);
    }
    g.Wire(next,Seq(g,Move(SparkGate),Move(SparkMark),"继承引爆间隔与剩余时间"),"in","each");
    BlueprintNode Remove(string k){
      var clear=g.Cmd("skillMarkEnemy","移除旧目标的"+k,k,configure:n=>n.Duration=0);
      Target(g,clear,"target");return clear;
    }
    var clearOld=Steps(g,Remove(SparkMark),Remove(SparkGate));
    g.Chain(exit,g.Test(TargetMark(g,SparkMark,"target"),"敌人持有琉金火光"),Seq(g,award,Seq(g,next,clearOld)));
  }
  void FestivalBurst(SkillCanvas root,CastData p){
    const string share="炎昼风物诗 · 本轮攻击力提升";
    FlagInputs(root,SparkRed,SparkShare,SparkCraft);root.Resource(SparkStacks,10);
    root.Resource(share,1).Real=true;
    const string captured="炎昼风物诗 · 施放时层数";
    root.Resource(captured,10,0,false);
    var stacks=root.Choose(Has(root,SparkRise),root.Get(SparkStacks),root.Const(0),"有效袖火百景图层数");
    root.Observe("袖火百景图层数",stacks);
    root.Chain(root.Entry("施放琉金云间草","begin"),root.Write(captured,stacks));
    FestivalTransfer(root);
    var g=root.Cue("blaze","琉金云间草 · 命中与标记",0,false,"attacks","爆发与标记");
    var shot=ActionHit(g,Title(2),p.Hits[0],"burst","琉金云间草");
    var mark=MarkFor(g,SparkMark,600);
    g.Data(g.Choose(Is(g,SparkRed),g.Const(840),g.Const(600),"一命延长四秒"),mark,"duration");
    const string selected="本次爆发已附加火光";
    var done=g.N("skillCounterRead",selected,n=>{n.Text="cast";n.Key=selected;});
    var pending=g.Op("eq",done,g.Const(0));
    var live=g.Op("gt",EnemyValue(g,"hpRatio","","命中后生命值比例"),g.Const(0));
    var lockMark=g.N("skillCounterWrite","本次爆发只标记一次",n=>{n.Text="cast";n.Key=selected;n.Value=1;});
    g.Respond(shot,"contact",Steps(g,g.Test(g.Op("and",pending,live),"首个未被击败的敌人"),lockMark,mark));
    var value=g.Op("add",g.Const(.1),Scale(g,g.Get(captured),.01),"袖火百景图每层额外提高 1%");
    var grant=GiveStat(g,SparkShare,"atk%",g.Get(share),900);Target(g,grant,"others");
    var team=Steps(g,g.Test(Is(g,SparkShare),"炎昼风物诗开启"),g.Write(share,value),grant);
    g.Chain(g.Timer(75,"展开时提高队友攻击力",team,"independent"),shot);
    var ev=Watch(root,"damage","队友攻击命中琉金火光标记的敌人");
    var ready=AllTrue(root,TargetMark(root,SparkMark,"target"),root.Op("not",TargetMark(root,SparkGate,"target")),
      root.Op("gt",FieldNumber(root,ev,"amount","队友造成的伤害"),root.Const(0)),root.Op("not",OwnSource(root,ev)),TypeIs(root,"normal","charge","plunge","skill","hold","burst"));
    var h=Spell(2,0,"pyro",3,1,60,center:"target",icd:"burst");
    var blast=ActionHit(root,"琉金火光爆炸",h,"burst","琉金火光");
    var interval=root.Cmd("skillMarkEnemy","火光每两秒至多引爆一次",SparkGate,configure:n=>{n.Duration=120;n.Hitlag=true;});
    Target(root,interval,"target");
    var reduce=root.Cmd("skillReduce","缩短焰硝庭火舞冷却","skill",72);
    root.Chain(ev,root.Test(ready,"队友引爆火光"),blast,interval,If(root,Is(root,SparkCraft),"花火职人心得",reduce));
    var fallen=Watch(root,"fallen","队员倒下");
    var clear=root.Cmd("skillMarkEnemy","清除敌人身上的琉金火光",SparkMark,configure:n=>n.Duration=0);
    Target(root,clear,"enemies");
    var reset=root.Cmd("skillMarkEnemy","移除引爆间隔",SparkGate,configure:n=>n.Duration=0);
    Target(root,reset,"enemies");
    root.Chain(fallen,root.Test(Property(root,fallen,"isSelf"),"宵宫倒下"),clear,reset);
  }
  static void KindlingLevels(List<StepData> levels){
    var pair=levels[2];
    foreach(int offset in new[]{18,36}){
      var hits=pair.Hits.Select(h=>h with{Delay=h.Delay+offset,Snapshot=h.Snapshot+offset}).ToList();
      var frames=pair.Frames.ToDictionary(x=>x.Key,x=>x.Value+offset);
      levels.Add(pair with{Hits=hits,Frames=frames,Length=pair.Length+offset,Queue=pair.Queue+offset});
    }
  }
}
