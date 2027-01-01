namespace Rotation;

// Follow-up recipes use the same action ports and state nodes available to
// the workshop. No action selection or status key is interpreted by hero ID.
sealed partial class AtomicActors {
  const string Stage="已接续段数",Pause="等待下一次接续",StanceAtStart="本次使用强化动作";
  internal static Task<J> Lohen()=>new AtomicActors("lohen").Stance(true);
  internal static Task<J> Vesna()=>new AtomicActors("vesna").Stance(false);
  BlueprintNode SkillRate(SkillCanvas g,int row,string name){
    var rate=Ratio(g,1,row,name);
    g.Data(g.Query("rankSkill"),rate,"level");return rate;
  }
  void StanceAttack(J pkg,bool ice,string stance,string key,int[] rows,int[] marks,int length,string tag,string label){
    var g=Move(ActorLibrary.SlotName(key),length);
    if(ice&&key=="low_plunge"&&DashGroup(id)?["after"] is J after){
      var timing=g.Doc.Nodes.Single(n=>n.Type=="skillMotion");
      int next=marks[0]+after.I();
      timing.Timing.Cancel["dash"]=next;
      var active=Has(g,stance);
      g.Data(g.Choose(active,g.Const(length),g.Const(next),"奇谋期间保留专用时序"),timing,"after_dash");
      g.Data(g.Choose(active,g.Const(length-1),g.Const(Math.Min(length-1,next))),timing,"queue");
    }
    g.Resource(StanceAtStart,1,0,false,true);
    var start=g.Entry("锁定本击形态","begin");
    var mode=If(g,Has(g,stance),"按起手形态出招",g.Set(StanceAtStart,1),g.Set(StanceAtStart,0));
    if(ice){
      g.Resource(RideRank,15,0,false,true);
      g.Chain(start,g.Write(RideRank,StratagemRank(g)),mode);
    }else ParadeAttack(g,start,mode,key,tag,length);
    if(ice&&tag!="plunge")StratagemVars(g);
    if(key=="charge"&&ice){
      var cost=g.Choose(Has(g,stance),StratagemRate(g,8,"强化体力消耗"),Ratio(g,0,8,"常规体力消耗"),"起手体力消耗");
      g.Data(cost,g.Doc.Nodes.Single(n=>n.Type=="skillMotion"),"stamina");
    }
    for(int j=0;j<rows.Length;j++){
      var q=g.Cue("hit"+j,label+" · 第 "+(j+1)+" 击",marks[j]);
      var power=ice?StratagemRate(q,rows[j],"强化倍率",true):Ratio(q,0,rows[j],"强化倍率");
      var infused=ice&&tag!="plunge"
        ?Shot(q,label,"cryo",tag,power,radius:2.5,primary:true,icdTag:"NormalAttack",icdGroup:"EveryOtherFiveSeconds")
        :Hit(q,label,tag,ice?"cryo":"anemo",power);
      if(ice&&tag!="plunge")StratagemContact(q,infused,tag);
      var regular=If(q,Is(q,StanceAtStart),"选择本次攻击",infused,
        Hit(q,label,tag,"physical",Ratio(q,0,rows[j],"常规倍率")));
      if(!ice&&tag=="normal")If(q,q.Op("not",Is(q,ParadeCast)),"未施放变移",regular);
    }
    Bind(pkg,key,g,length);
  }
  async Task<J> Stance(bool ice){
    var pkg=await AtomicGrowth.Create(id,true);
    int normals=ice?5:6;
    string stance=ice?"奇谋":"巡风列装";
    pkg["actor"]["normals"]=normals;
    pkg["actor"]["stamina"]=Fixed(0,8);
    for(int i=1;i<=normals;i++){
      int[] rows=i==3?(ice?[3,3,3]:[3,3]):i==5&&ice?[5,6]:[i];
      var frames=Enumerable.Range(0,rows.Length).Select(j=>11+5*j).ToArray();
      StanceAttack(pkg,ice,stance,"attack"+i,rows,frames,28+rows.Length*3,"normal","普通攻击 "+i);
    }
    StanceAttack(pkg,ice,stance,"charge",ice?[7,7]:[7],ice?[24,30]:[24],48,"charge","重击");
    StanceAttack(pkg,ice,stance,"low_plunge",[10],[27],44,"plunge","下落攻击");
    StanceAttack(pkg,ice,stance,"high_plunge",[11],[27],44,"plunge","下落攻击");
    if(ice){
      StratagemTalents(pkg);StratagemSkill(pkg);StratagemBurst(pkg);
      return pkg;
    }
    ParadeTraits(pkg);ParadeSkill(pkg);ParadeBurst(pkg);
    return pkg;
  }
  static BlueprintNode At(SkillCanvas g,int n)=>g.Op("eq",g.Get(Stage),g.Const(n),"已接续 "+n+" 段");
  static BlueprintNode Third(SkillCanvas g)=>g.Op("ge",g.Get(Stage),g.Const(3),"已接续三段或以上");
}
