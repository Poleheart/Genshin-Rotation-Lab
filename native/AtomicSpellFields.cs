namespace Rotation;

sealed partial class AtomicActors {
  // Reapply to the character actually on the field at this pulse. Durations
  // stay attached to the recipient when the active index changes.
  static BlueprintNode PulseTask(SkillCanvas g,string title,int first,int every,int total,BlueprintNode work,bool character=false){
    var clock=g.N("skillCycle",title,n=>{n.Text="replace";n.Num=every;n.Delay=first;n.Max=total;n.Duration=0;});
    if(character)Target(g,clock,"self","clock");
    g.Wire(clock,work,"in","pulse");
    return clock;
  }
  static BlueprintNode Shred(SkillCanvas g,string title,string el,BlueprintNode reduction,int until,string who="target"){
    var target=g.Cmd("skillResist",title,title,value:reduction,configure:n=>{
      n.Element=el;n.Duration=until;n.Hitlag=true;
    });
    Target(g,target,who);
    return target;
  }
  const string GraceAtk="恩典 · 攻击力转化";
  void SpellFields(SkillCanvas root,bool burst){
    SkillCanvas Prepare(string name,int f=0,bool personal=false)=>root.Cue("field",name,f,personal,"field","持续效果");
    if(burst&&id=="nicole")GraceBurst(root);
    if(!burst&&id=="nicole"){
      root.Resource(GraceAtk,1000000).Real=true;
      var reset=root.Cue("resetGrace","重新施放 · 移除上次加成",0,false,"mechanics","清除上次加成");
      reset.Chain(reset.Set(GraceAtk,0),Status(reset,GraceWindow,0),Status(reset,GraceAwake,0),MemberMark(reset,GraceReady,0,"team"));
      var g=Prepare("生成护盾并保存攻击力提升",8,true);
      var baseShield=g.Op("multiply",g.Query("atk"),Ratio(g,1,0,"护盾倍率"),"攻击力转化");
      var shield=g.Cmd("skillShield","生成火元素护盾","护盾",value:g.Op("add",baseShield,Ratio(g,1,1,"基础盾量")),configure:n=>{
        n.Duration=1200;n.FollowActive=true;n.ShieldElement="pyro";
      });
      var raw=g.Op("multiply",new AtomicEffects(g).NonExtraTotal("atk"),Ratio(g,1,2,"攻击力提升比例"),"转化攻击力");
      var save=g.Write(GraceAtk,g.Op("min",raw,Ratio(g,1,3,"攻击力提升上限")));
      var add=g.Cmd("skillStat","全队攻击力提升",GraceAtk,value:g.Get(GraceAtk),configure:n=>{
        n.Duration=1200;n.Stat="atk";n.Who="team";n.Shared=true;
      });
      var extra=GiveStat(g,"二命 · 全队攻击力提升","atk",g.Choose(Has(g,GraceWindow),g.Const(300),g.Const(0)),1200,"team");extra.Hitlag=false;
      g.Chain(shield,save,add,Status(g,GraceWindow,1200),If(g,ConsAt(g,2),"二命",extra));
    }
    if(id=="faruzan"){if(burst)GaleField(root);else GaleSkill(root);}
  }
}
