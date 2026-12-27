namespace Rotation;

static partial class FurinaBlueprint {
 static BlueprintNode Listen(SkillCanvas g,string id)=>g.N("listen",SharedNodes.Native["core."+id].Name,n=>n.Signal=SharedNodes.Native["core."+id].Copy());
 static BlueprintNode Event(SkillCanvas g,string key)=>g.N("eventData",SharedNodes.Fields[key],n=>n.Text="field."+key);
 static BlueprintNode ChangeAmount(SkillCanvas g)=>g.Op("subtract",Event(g,"amount"),Event(g,"overheal"),"扣除溢出治疗量");
 static void FanfareCredit(SkillCanvas root){
   var g=root.Group("credit","按事件时生命上限入账");
   var share=g.Op("divide",ChangeAmount(g),Event(g,"maxHP"),"本次实际生命变化占比");
   var gain=g.Op("multiply",Times(g,share,100,"换算为气氛值"),g.Get(Speed),"命之座获取倍率");
   var total=g.Op("min",g.Op("add",g.Get(Fanfare),gain),g.Get(TotalCap),"含二命溢出上限");
   g.Chain(g.Test(Has(g,Stage),"普世欢腾仍在持续"),g.Write(Fanfare,total));
   var w=root.Group("window","首批延迟与后续合并");
   var arm=Steps(w,w.Set(Queued,1),w.Timer(1,"同帧合并后开窗",Steps(w,Status(w,Debounce,35,false),w.Set(Queued,0)),"recast"));
   var newWindow=If(w,w.Op("and",Missing(w,Debounce),w.Op("not",Is(w,Queued))),"仅安排一次开窗",arm);
   var delay=w.Choose(Has(w,Debounce),w.Query("status",Debounce,"距窗口结束"),w.Const(6,"首批延迟"),"本次入账延迟");
   var later=w.Timer(6,"保留本次生命变化",w.Invoke("credit"),"recast");
   w.Data(delay,later,"delay");
   w.Chain(w.Test(Has(w,Stage),"普世欢腾生效"),w.Test(w.Op("gt",ChangeAmount(w),w.Const(1e-9,"忽略浮点尾差")),"实际生命变化大于零"),
           Sequence(w,"同步窗口与入账",newWindow,later));
   foreach(string id in new[]{"drain","hurt","heal"})root.Chain(Listen(root,id),root.Invoke("window"));
 }
 static SkillCanvas Burst(){
   var g=new SkillCanvas("万众狂欢");Vars(g,Fanfare,Starting,Cap,TotalCap,Speed,Queued);
   var motion=g.Motion(111,new(){["attack"]=113,["charge"]=113,["skill"]=114,["dash"]=115,["jump"]=115,["swap"]=111});
   motion.Timing.EnergyDelay=7;
   var cast=g.Cue("reset","先取生命值，再重置气氛",0,false,"hit","爆发伤害");
   var hit=Shot(cast,"万众狂欢","burst",5,flat:ScaledHP(cast,"burstDMG","爆发倍率"),delay:98);
   cast.Chain(hit,cast.Set(Fanfare,0),Status(cast,Stage,0),Status(cast,Debounce,0,false),cast.Set(Queued,0));
   var start=g.Cue("curtain","普世欢腾 · 开幕",95,true,"buff","普世欢腾");
   start.Chain(start.Write(Fanfare,start.Get(Starting)),Status(start,Stage,1092));
   var capped=g.Op("min",g.Get(Fanfare),g.Get(Cap),"只计有效气氛值");
   var effective=g.Choose(Has(g,Stage),capped,g.Const(0),"普世欢腾期间");
   var dmg=g.Op("multiply",effective,Talent(g,"burstFanfareDMGRatio","每点气氛值的伤害加成"));
   var heal=g.Op("multiply",effective,Talent(g,"burstFanfareHBRatio","每点气氛值的受治疗加成"));
   g.Chain(g.Entry("全队动态加成","init"),g.Cmd("skillAttackMod","造成的伤害提升",value:dmg,configure:n=>{n.Who="team";n.Stat="dmg%";}),
           g.Cmd("skillHealBonus","受治疗加成提高",value:heal,configure:n=>n.Who="team"));
   g.Observe("气氛值",g.Choose(Has(g,Stage),g.Get(Fanfare),g.Const(0),"持续期间总气氛值"));
   g.Observe("普世欢腾剩余帧",g.Query("status",Stage));
   g.Observe("气氛值 · 伤害加成%",Times(g,dmg,100,"转百分比"));
   g.Observe("气氛值 · 受治疗加成%",Times(g,heal,100,"转百分比"));
   FanfareCredit(g);
   return g;
 }
}
