namespace Rotation;

sealed partial class AtomicActors {
  void OverhealPower(J pkg){
    var g=new SkillCanvas("步踏梅花 · 溢出治疗");
    var heal=Watch(g,"heal","自身受到治疗");
    var self=g.Op("eq",Property(g,heal,"id"),new AtomicEffects(g).Actor("id"));
    var overflow=g.Op("gt",FieldNumber(g,heal,"overheal","溢出治疗量"),g.Const(0));
    g.Chain(heal,g.Test(AllTrue(g,self,overflow),"治疗自身时有溢出"),GiveStat(g,g.Doc.Name,"atk%",g.Const(.2),300));
    AddTalent(pkg,"c2",g);
  }
  void BlossomBurst(SkillCanvas root,CastData p){
    const string count="安神秘法 · 已治疗的次数",amount="安神秘法 · 单次治疗量";
    root.Resource(count,5,0,false,true);root.Resource(amount,999999,0,false,true).Real=true;
    FlagInputs(root,Incense);
    var g=root.Cue("spirit","安神秘法与血梅香",0,false,"attacks","元素爆发 · 命中");
    var low=g.Op("le",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5),"施放时生命值不高于一半");
    var baseRate=g.N("talent","常规倍率",n=>n.Table=[..p.Hits[0].Rate]);
    var ratio=g.Choose(low,Ratio(g,2,0,"低生命值倍率"),baseRate);
    var percent=g.Choose(low,Ratio(g,2,2,"低生命值治疗比例"),Ratio(g,2,1,"常规治疗比例"));
    var hit=ActionHit(g,Title(2),p.Hits[0],"burst","安神秘法",rate:ratio);
    g.Chain(g.Write(amount,g.Op("multiply",g.Query("hp"),percent)),hit);
    var heal=Healing(g,"安神秘法",g.Get(amount),"self",Given(g));
    var restore=If(g,g.Op("lt",g.Get(count),g.Const(5)),"最多五个目标",Steps(g,g.Add(count,1),heal));
    g.Respond(hit,"contact",Seq(g,If(g,Is(g,Incense),"二命 · 本次目标附加血梅香",BloodMark(g)),restore));
  }
  void EchoBurst(SkillCanvas root,CastData p){
    const string levels="黯声回响 · 雷元素伤害层数",seen="灵式超感 · 已计入目标";
    root.Resource(EchoTrigger,99999);root.Resource(levels,4);
    var g=root.Cue("echo","黯声回响 · 声波与超感",0,false,"attacks","超音灵眼");
    var vulnerable=ConsAt(g,2);
    BlueprintNode Strike(int index){
      var shot=ActionHit(g,index==0?"技能伤害":"声波碰撞",p.Hits[index],"burst","黯声回响");
      var old=g.N("property","本轮已命中过此敌人",n=>{n.Text="enemyCount";n.Stat=seen;});
      g.Wire(g.N("eventData","当前命中对象",n=>n.Text="current"),old,"object","value");
      var record=g.Cmd("skillEnemyCount","本轮已命中此敌人",seen,1);Target(g,record,"current");
      var fresh=AllTrue(g,vulnerable,g.Op("eq",old,g.Const(0)));
      g.Respond(shot,"contact",If(g,fresh,"二命 · 每名敌人只增加一次",Steps(g,record,g.Add(levels,1))));
      return shot;
    }
    var four=ConsAt(g,4);
    var clock=PulseTask(g,"声波碰撞",60,60,9,Strike(1));
    var interval=g.Choose(four,g.Const(45),g.Const(60),"四命 · 间隔缩短 25%");
    g.Data(interval,clock,"first");g.Data(interval,clock,"interval");
    g.Data(g.Choose(four,g.Const(12),g.Const(9)),clock,"count");
    var refund=g.Timer(36,"施放后返还",g.Cmd("skillEnergy","四命 · 回复能量","黯声回响",8),"independentCharacter");
    var gain=GiveStat(g,levels,"electro%",Scale(g,g.Get(levels),.08),540);
    var follow=EchoSense(g,true);
    var reset=g.Cmd("skillEnemyCount","重置本轮命中记录",seen,0);Target(g,reset,"enemies");
    var boost=If(g,vulnerable,"二命 · 雷元素伤害加成",Steps(g,reset,g.Set(levels,1),gain));
    ChainParts(g,boost,Strike(0),clock,If(g,four,"四命返能",refund),If(g,AllTrue(g,HasAsc(g,1),ConsAt(g,6)),"六命 · 超感",follow));
  }
}
