namespace Rotation;

static partial class SandroneBlueprint {
 static SkillCanvas Stellar(){
   var g=new SkillCanvas("星耀祝礼·唯理为光");
   var v=g.Op("min",g.Op("multiply",g.Op("divide",g.Query("atk"),g.Const(100)),g.Const(.007)),g.Const(.14,"加成上限"),"星反应基础加成");
   g.Chain(g.Entry("星反应","init"),g.Cmd("skillEnable","启用星超导","stellarconduct"),g.Cmd("skillEnable","启用星扩散","stellarswirl"),
     g.Cmd("skillBaseBonus","全队星反应","星辉",value:v,configure:n=>{n.HitTag="stellar";n.Who="team";}));
   return g;
 }
 static SkillCanvas A1(){
   var g=new SkillCanvas("悠久的演算机关");
   Shared(g,Power,Tactics,Loss,Enhance,Bonus);
   var positive=g.Op("gt",g.Query("radiance"),g.Const(0),"处于星辉状态");
   var threshold=g.Op("ge",g.Get(Power),g.Const(500,"50 点功率"));
   var eligible=g.Op("and",positive,threshold);
   g.Chain(g.Entry("战技施放前","preSkill"),g.Write(Enhance,g.Choose(eligible,g.Const(3,"额外三倍"),g.Const(0))));
   var expiry=g.Group("clear","清空改进战术");
   expiry.Chain(expiry.Set(Loss,0),expiry.Set(Tactics,0),expiry.Cmd("skillStatus","移除计时",Life,configure:n=>n.Duration=0));
   var diff=g.Clock("difference");
   var stacks=g.Op("toNumber",g.Op("floor",g.Op("divide",g.Get(Loss),g.Const(100,"10 点功率"))));
   g.Chain(g.Entry("实际功率下降","change",variable:Power),g.Test(g.Op("lt",diff,g.Const(0)),"只计算损失"),
       g.Change(Loss,g.Op("abs",diff)),g.Write(Tactics,stacks),
       g.Test(g.Op("eq",g.Query("hasStatus",Life,"共享计时已启动"),g.Const(0)),"首笔损失"),
       g.Cmd("skillStatus","共享 60 秒计时",Life,configure:n=>n.Duration=3600),
       g.Timer(3600,"到期清零",g.Invoke("clear"),"owner","expire"));
   g.Chain(g.Entry("爆发施放前","preBurst"),g.Set(Bonus,0),
       g.Test(g.Op("gt",g.Query("radiance"),g.Const(0)),"星辉状态消耗全部层数"),
       g.Write(Bonus,g.Op("multiply",g.Get(Tactics),g.Const(10,"每层 10%"))),
       g.Cmd("skillDropTask","撤销旧到期任务","expire"),g.Invoke("clear"));
   return g;
 }
 static SkillCanvas A4(){
   var g=new SkillCanvas("淑女的行事准则");
   var v=g.Op("min",g.Op("multiply",g.Query("nonExtraAtk"),g.Const(.08)),g.Const(160,"精通上限"));
   g.Chain(g.Entry("攻击力转精通","init"),g.Cmd("skillStat","元素精通","精通转化",value:v,configure:n=>{n.Stat="em";n.Shared=true;}));
   return g;
 }
 static SkillCanvas Upgrade(string label,string slot){
   var g=new SkillCanvas(label);g.Chain(g.Entry("战斗天赋","init"),g.Cmd("skillTalent","战斗天赋 +3",slot,3));return g;
 }
 static SkillCanvas C1(){
   var g=new SkillCanvas("鎏金未凋，夕暮已远");Shared(g,Limit,Divisor,Mode);
   var buff=g.Choose(g.Op("eq",g.Get(Mode),g.Const(1,"解算模式")),g.Const(.3),g.Const(0));
   g.Chain(g.Entry("解算强化","init"),g.Set(Limit,6),g.Set(Divisor,2),
       g.Cmd("skillReact","队伍星反应伤害","星辉强化",value:buff,configure:n=>{n.HitTag="stellar";n.Who="team";}));
   return g;
 }
 static SkillCanvas C2(){
   var g=new SkillCanvas("回望镜中，时岁翩然");Shared(g,Shots);
   var capped=g.Op("min",g.Get(Shots),g.Const(3,"层数上限"));
   var value=g.Op("add",g.Const(.4),g.Op("multiply",capped,g.Const(.2,"每层暴伤")));
   var bonus=g.Choose(g.Op("gt",g.Query("radiance"),g.Const(0)),value,g.Const(0));
   g.Chain(g.Entry("射线暴击伤害","init"),
     g.Cmd("skillAttackMod","暴击伤害","射线强化",value:bonus,configure:n=>{n.HitTag="beam";n.Stat="cd";}));
   return g;
 }
 static SkillCanvas C4(){
   var g=new SkillCanvas("世事皆数，昼来夜往");
   var kind=g.Query("reaction");
   var eligible=g.Op("and",g.Op("ge",kind,g.Const(1)),g.Op("le",kind,g.Const(3)));
   var isConduct=g.Op("eq",kind,g.Const(1));
   var tag=g.Choose(isConduct,g.Const(1),g.Const(2));
   var value=g.Choose(isConduct,g.Const(1.25,"星超导"),g.Const(1.875,"星扩散"));
   g.Chain(g.Entry("本人造成伤害","damage"),g.Test(eligible,"符合星反应类型"),
     g.Test(g.Op("eq",g.Query("hasStatus","协同间隔","协同冷却中"),g.Const(0)),"冷却就绪"),
     g.Cmd("skillStatus","4 秒内不可再触发","协同间隔",configure:n=>{n.Duration=240;n.Hitlag=true;}),
     g.Launch("棱晶共鸣炮（命之座第4层）",value,"charge","cryo",new(){Center="victim",Snapshot=15,Units=0},1,delay:15,reaction:tag));
   return g;
 }
 static SkillCanvas C6(){
   var g=new SkillCanvas("水仙梦醒，且望晨光");Shared(g,Shots);
   var kind=g.Query("radiance");
   var mult=Stars(g,kind,g.Const(1),g.Const(.8),g.Const(1.2));
   g.Chain(g.Entry("冷凝射线发射前","change",variable:Shots),g.Test(g.Op("ge",g.Get(Shots),g.Const(3)),"第三束起追加"),
     g.Launch("集束型冷凝射线（命之座第6层）",mult,"charge","cryo",
        new(){Blunt=true,ICD="beam",Snapshot=3,Poise=30,AlternatePoise=45},ShotWidth,ClusterLength,ShotOffsetY,3,kind,true));
   var value=g.Choose(g.Op("gt",g.Query("radiance"),g.Const(0)),g.Const(.2),g.Const(0));
   g.Chain(g.Entry("星反应擢升","init"),g.Cmd("skillElevation","本人星反应擢升","擢升",value:value,configure:n=>n.HitTag="stellar"));
   return g;
 }
}
