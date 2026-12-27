namespace Rotation;

sealed partial class AtomicActors {
  const string CraneLeap="鹤云幻化",CraneSteps="步天梯 · 跃升次数",CraneSeen="步天梯 · 本轮已命中",
    CraneWindow="知是留云僊",CraneFree="朝起鹤云 · 免冷却次数",CraneMode="步天梯 · 本轮免冷却",
    CraneParticle="闲云冲击波 · 产球冷却",CraneHeal="奥妙烹黍珠",CraneFeathers="霜翎 · 获得次数";
  static void CraneVars(SkillCanvas g){
    g.Resource(CraneSteps,3);g.Resource(CraneMode,1);g.Resource(CraneFree,8);
  }
  static void CraneTiming(SkillCanvas g,BlueprintNode m,BlueprintNode tier,int[] length,int[] queue,
    Dictionary<string,int[]> table,StepData fallback=null){
    void Frames(string key,int[] values,int basic){
      var chosen=ByTier(g,tier,"按步天梯次数选择帧数",values[0],values[1],values[2]);
      if(fallback!=null)chosen=g.Choose(g.Op("gt",tier,g.Const(0)),chosen,g.Const(basic),"闲云冲击波或普通下落攻击");
      g.Data(chosen,m,key);
    }
    Frames("length",length,fallback?.Length??0);Frames("queue",queue,fallback?.Queue??0);
    if(fallback!=null)foreach(var k in fallback.Frames.Keys)table.TryAdd(k,length);
    foreach(var (k,values) in table){
      int at=fallback==null?values[0]:fallback.Frames.GetValueOrDefault(k,fallback.Length);
      m.Timing.Cancel.TryAdd(k,at);
      Frames("after_"+k,values,at);
    }
  }
  static BlueprintNode CraneLock(SkillCanvas g,string tag,BlueprintNode duration=null){
    var node=g.Cmd("skillActionLock",ActorOps.ActionNames[tag]+(duration==null?" · 恢复":" · 等待鹤云幻化结束"),CraneLeap,
      configure:n=>{n.Duration=duration==null?0:220;n.Hitlag=true;n.HitTag=tag;n.WaitRecovery=true;});
    if(duration!=null)g.Data(g.Op("add",duration,g.Const(1),"鹤云幻化到期帧仍有效"),node,"duration");
    return node;
  }
  void CraneSkill(SkillCanvas g,BlueprintNode m,CastData p){
    CraneVars(g);
    var repeat=AllTrue(g,Has(g,CraneLeap),g.Op("lt",g.Get(CraneSteps),g.Const(3)));
    var free=AllTrue(g,Has(g,CraneWindow),Is(g,CraneFree));
    var follow=g.Op("or",repeat,free,"续跳或六命免冷却");
    g.Data(follow,m,"followup");g.Data(follow,m,"keepCooldown");
    var count=g.Choose(repeat,g.Op("add",g.Get(CraneSteps),g.Const(1)),g.Const(1),"本次步天梯段数");
    CraneTiming(g,m,count,[p.Length,243,178],[p.Queue,15,18],new(){
      ["attack"]=[221,243,178],["skill"]=[14,15,128],["burst"]=[40,60,126],["dash"]=[39,60,130],
      ["jump"]=[41,60,129],["walk"]=[43,66,125],["swap"]=[36,59,126],["high_plunge"]=[14,15,18],["low_plunge"]=[14,15,18]
    });
    var reset=g.Cmd("skillEnemyCount","下一轮重新选择目标",CraneSeen,0);Target(g,reset,"enemies");
    var initialize=Steps(g,reset,g.Write(CraneMode,g.Choose(free,g.Const(1),g.Const(0))),
      If(g,Is(g,CraneMode),"开启一轮免冷却步天梯",g.Add(CraneFree,-1)));
    var begin=If(g,g.Op("not",repeat),"新一轮步天梯",initialize);
    var time=ByTier(g,g.Get(CraneSteps),"腾空持续帧",220,238,179);
    var state=HaltStatus(g,CraneLeap,220);g.Data(time,state,"duration");
    var refund=Steps(g,g.Test(Is(g,CraneSteps),"未施放闲云冲击波"),g.Cmd("skillReduce","缩短战技冷却三秒","skill",180));
    var timer=g.Timer(220,"仅保留最后一次跃升的计时",refund,"character");g.Data(time,timer,"delay");
    BlueprintNode TagTargets(BlueprintNode targets,int delay){
      var each=Iterate(g,targets,"按敌人分别记录");
      var seen=g.N("property","本轮已命中",n=>{n.Text="enemyCount";n.Stat=CraneSeen;});
      g.Wire(g.N("eventData","当前敌人",n=>n.Text="current"),seen,"object","value");
      var record=g.Cmd("skillEnemyCount","锁定此敌人",CraneSeen,1);Target(g,record,"current");
      var strike=ActionHit(g,"步天梯",Spell(1,0,"anemo",1.5,delay,0,0,delay,"currentVictim","none"),"skill","步天梯");
      g.Wire(each,Steps(g,g.Test(g.Op("eq",seen,g.Const(0)),"同一敌人每轮至多命中一次"),record,strike),"in","each");
      return each;
    }
    var meters=RushMeters(g);
    var span=ByTier(g,g.Get(CraneSteps),"本段水平移动帧",14,15,18);
    var leap=Segment(g,"步天梯 · 腾跃",meters,14);leap.TravelRadius=1.5;
    g.Data(span,leap,"travelFrames");
    var check=PulseTask(g,"第三帧起检查沿途接触",3,1,12,TagTargets(Members(g,"travelContacts"),0),true);
    g.Data(g.Op("subtract",span,g.Const(2)),check,"count");
    var choose=If(g,g.Op("gt",meters,g.Const(0)),"踏空前行或原地跃升",Steps(g,leap,check),
      TagTargets(EnemiesIn(g,"步天梯范围内的敌人",1.5),3));
    g.Wire(g.Entry("步天梯起手","begin"),Seq(g,begin,Steps(g,g.Write(CraneSteps,count),state,CraneLock(g,"attack",time),CraneLock(g,"charge",time),timer,choose)));
  }
  void CraneFall(J pkg,string slot,SkillCanvas g,BlueprintNode m,StepData step,bool high){
    CraneVars(g);g.Resource(CraneFeathers,999999);
    var flying=Has(g,CraneLeap);
    g.Data(flying,m,"airPass");
    var count=g.Choose(flying,g.Get(CraneSteps),g.Const(0),"鹤云幻化时的跃升次数");
    CraneTiming(g,m,count,[65,70,76],[49,54,60],new(){
      ["attack"]=[57,60,66],["charge"]=[49,54,60],["skill"]=[56,55,64],["burst"]=[54,61,67],
      ["dash"]=[51,55,63],["jump"]=[56,62,68],["swap"]=[49,53,62]
    },step);
    ActionHit(g.Group("collision","下落期间伤害"),"下落期间伤害",step.Hits[0],"plunge","下落期间");
    var pass=g.Op("gt",Param(g,"collision","下落期间碰撞","普通下落攻击设为 1 可额外判定下落期间碰撞。"),g.Const(0));
    ActionHit(g.Group("impact","普通坠地冲击"),high?"高空下落攻击":"低空下落攻击",step.Hits[^1],"plunge","坠地冲击");
    var normal=Seq(g,If(g,pass,"判定碰撞",g.Invoke("collision")),g.Invoke("impact"));
    var charge=g.Get(CraneSteps);
    var radius=ByTier(g,charge,"冲击波半径",4,5,6.5);
    var rate=g.Choose(Same(g,CraneSteps,3),TalentBy(g,1,3,"三段倍率"),
      g.Choose(Same(g,CraneSteps,2),TalentBy(g,1,2,"二段倍率"),TalentBy(g,1,1,"一段倍率")));
    var wave=ActionHit(g,"闲云冲击波",Spell(1,1,"anemo",4,0,0,kind:"none"),"plunge","闲云冲击波",radius:radius,rate:rate);
    var crit=g.Cmd("skillHitStat","知是留云僊 · 暴击伤害",value:ByTier(g,charge,"暴击伤害加成",.15,.35,.7),configure:n=>n.Stat="cd");
    g.Respond(wave,"before",If(g,ConsAt(g,6),"六命 · 冲击波暴击伤害提升",crit));
    var orb=g.Cmd("skillParticle","产生五枚风元素微粒",CraneParticle,5,configure:n=>{n.Element="anemo";n.ICD=12;n.Hitlag=true;});
    var ratio=ByTier(g,charge,"四命治疗倍率",.5,.8,1.5);
    var heal=Healing(g,CraneHeal,g.Op("multiply",ratio,g.Query("atk")),"team",Given(g));
    var aid=If(g,AllTrue(g,ConsAt(g,4),g.Op("not",Has(g,CraneHeal))),"四命 · 五秒一次",Steps(g,heal,HaltStatus(g,CraneHeal,300)));
    g.Respond(wave,"contact",ChainParts(g,If(g,g.Op("not",Is(g,CraneMode)),"非免冷却战技能产球",orb),g.Add(CraneFeathers,1),aid));
    var impact=Steps(g,wave,Status(g,CraneLeap,0),CraneLock(g,"attack"),CraneLock(g,"charge"),g.Set(CraneSteps,0));
    var timer=g.Timer(35,"闲云冲击波坠地",impact,"independentCharacter");g.Data(ByTier(g,charge,"命中延迟",35,40,46),timer,"delay");
    g.Wire(g.Entry("下落攻击","begin"),If(g,flying,"鹤云幻化",timer,normal));
    Install(pkg,slot,g,step);
  }
}
