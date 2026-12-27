namespace Rotation;

sealed partial class AtomicActors {
  void RollOnHit(SkillCanvas g,BlueprintNode launch){
    if(id is not ("jean" or "klee"))return;
    bool jean=id=="jean";
    var draw=g.N("draw","本次命中判定",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    var unlocked=g.Op("ge",g.Query("asc"),g.Const(1,"解锁突破阶段"),"已解锁固有天赋");
    var threshold=g.Const(.5,"触发概率");
    var rolled=g.Op(jean?"lt":"ge",draw,threshold,"触发判定");
    BlueprintNode ready,success;
    if(jean){
      ready=FirstContact(g,launch);
      var request=Part(g,"skillAttackRead","命中所用快照");
      g.Wire(launch,request,"ref","attack");
      var amount=g.N("multiply","按攻击力计算基础治疗量");
      g.Wire(request,amount,"a","atk");g.Data(g.Const(.15,"治疗倍率"),amount,"b");
      success=g.Cmd("skillHealScaled","顺风而行 · 全队治疗","顺风而行",value:amount,configure:n=>n.Who="team");
    }else{
      var cd="砰砰礼物冷却";
      ready=g.Op("eq",g.Query("hasStatus",cd,"冷却中"),g.Const(0),"冷却完毕");
      var start=Status(g,cd,300);start.Hitlag=true;
      success=Steps(g,start,CollectSpark(g,false));
    }
    g.Wire(draw,If(g,rolled,"概率命中",success));
    var gate=If(g,g.Op("and",unlocked,ready,"允许抽样"),"命中后判定",draw);
    g.Wire(launch,gate,"in","contact");
  }
}
