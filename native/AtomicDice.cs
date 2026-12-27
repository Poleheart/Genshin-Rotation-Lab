namespace Rotation;

sealed partial class AtomicActors {
  void ExquisiteThrow(SkillCanvas root){
    root.Resource(DieFly,36000);root.Resource(DieTrigger,999999);root.Resource(DieShots,5);
    root.Resource(DieC2,1);root.Resource(DieC6,1);root.Resource(DieA4,1);
    var travel=Param(root,"travel","玄掷玲珑飞行帧","首枚水箭的飞行时间，后两枚各相隔 6 帧。",20);
    root.Chain(root.Entry("施放渊图玲珑骰","begin"),root.Write(DieFly,travel),If(root,Is(root,DieC6),"六命开启运筹帷幄",
      Steps(root,Status(root,DieMastermind,1200),root.Set(DieShots,5))));
    var g=root.Cue("die","玄掷玲珑生效",76,false,"die","协同与增伤");
    var age=g.Op("subtract",g.Const(900),g.Query("status",DieWindow),"爆发已经过帧");
    var seconds=g.Op("floor",Scale(g,age,1d/60),null,"已持续整数秒");
    var progress=g.Op("add",g.Const(.01),Scale(g,seconds,.035),"初始 1%，每秒提高 3.5%");
    var dmg=g.Op("min",g.Const(.5),progress,"至多 50%");
    var boost=g.Cmd("skillAttackMod","当前场上角色的伤害加成",DieA4,value:dmg,configure:n=>{
      n.Duration=900;n.Who="active";n.Stat="dmg%";n.HitTag="any";
    });
    g.Chain(Status(g,DieWindow,900),g.Test(Is(g,DieA4)),boost);

    var h=root.Group("throw","玄掷玲珑 · 三枚水箭");
    var amount=h.Op("multiply",h.Query("hp"),TalentBy(h,2,1,"协同攻击倍率"),"生命值转伤害");
    var die=Spell(2,1,"hydro",.5,0,0,center:"primary",kind:"pierce",icd:"pair") with{
      Rate=[],IcdTag="YelanBurst",IcdGroup="YelanBurst"
    };
    var loop=h.N("skillRepeat","发射三枚水箭",n=>n.Num=3);
    var time=h.Op("add",h.Get(DieFly),Scale(h,h.Op("subtract",loop,h.Const(1)),6,"每枚增加六帧"),"本箭飞行帧");
    var hit=ActionHit(h,DieWindow,die,"burst","水箭",flightFrames:time,flat:amount);
    h.Wire(loop,hit,"in","each");
    var bonus=die with{ICD="none",IcdTag=null,IcdGroup=null,Delay=17};
    var extra=ActionHit(h,"入彀者迷",bonus,"burst","额外水箭",flat:Scale(h,h.Query("hp"),.14,"生命值上限的 14%"));
    h.Chain(loop,h.Test(Is(h,DieC2)),h.Test(h.Op("not",InTime(h,DieC2)),"额外水箭就绪"),Status(h,DieC2,108),extra);
    root.Wire(root.Entry("络命丝逐目标触发","change",variable:DieTrigger),root.Invoke("throw"));
    var normal=root.Group("normal","普攻触发并设置协同间隔");
    normal.Chain(normal.Invoke("throw"),HaltStatus(normal,DieGap,60));
    FollowNormals(root,DieWindow,"supportB","normal",DieGap);
  }
}
