namespace Rotation;
sealed partial class IceBlueprint {
 static SkillCanvas Passive(){
   var g=new SkillCanvas("新蕊与月茧之庇");
   Vars(g,Cap,Seed,Bond,Used,Age,Power);
   var team=g.N("summarize","队伍生命值上限之和",n=>{n.Key="maxHP";n.Text="sum";});Target(g,team,"team");
   var fixedCap=Expose(g,"固定容量（0 自动）",0);
   var capacity=g.Choose(g.Op("gt",fixedCap,g.Const(0)),fixedCap,g.Op("multiply",team,Expose(g,"队伍容量比例",.50)),"新蕊容量");
   var cap=g.Op("max",g.Const(1),g.Op("round",capacity),"四舍五入并至少为 1");
   g.Chain(Watch(g,"begin","战斗开始"),g.Write(Cap,cap),
     g.Write(Seed,g.Op("min",g.Get(Cap),Expose(g,"开场新蕊",0),"设定初始新蕊")));
   var mult=g.Choose(Has(g,Mark),Scale(g,g.Get(Power),.2,"每层增伤"),g.Const(0));
   g.Chain(g.Entry("固有天赋","init"),Stat(g,"苦痛 · 伤害提高","dmg%",mult));
   var loss=Watch(g,"afterLoss","结算后的真实扣除");
   var amount=ReadField(g,loss,"actual","实际扣除");
   var regular=g.Op("eq",ReadField(g,loss,"absorbed","代偿量"),g.Const(0));
   var stacks=g.Choose(Has(g,Mark),g.Op("add",g.Get(Power),g.Const(1)),g.Const(1));
   g.Chain(loss,g.Test(g.Op("gt",amount,g.Const(0)),"排除零损失"),g.Write(Power,stacks),Status(g,Mark,360),
     g.Test(regular,"代偿事务不回充"),Convert(g,amount));
   var check=Watch(g,"beforeLoss","队员致命受击");
   var transfer=Slot(g,Pet,g.Cmd("skillSurvive","由本次死龙代偿",fallback:1,configure:n=>n.Duration=0),"payer");
   g.Data(Expose(g,"死龙代偿倍率",1),transfer,"rate");
   var cocoon=g.Cmd("skillSurvive","月茧之庇",fallback:1,configure:n=>n.Duration=120);
   g.Data(Expose(g,"月茧救援期限帧",120),cocoon,"grace");
   g.Chain(check,TestField(g,check,"external","只保护受击"),TestField(g,check,"fatal","将要倒下"),transfer);
   g.Wire(transfer,g.Change(Age,Value(g,transfer,"paid","本次实际代偿")));
   g.Wire(transfer,Steps(g,g.Test(g.Op("not",Is(g,Used)),"每场仅一次"),cocoon,g.Set(Used,1)),"in","else");
   return g;
 }
 static SkillCanvas HealConversion(){
   var g=new SkillCanvas("有效治疗 · 按目标限额");Vars(g,Bond,Cap,Seed,Finishing,New);
   var action=Watch(g,"actionStart","新动作开始");
   var heal=Watch(g,"heal","队员受到治疗");
   var who=Property(g,heal,"id");
   var effective=g.Op("subtract",ReadField(g,heal,"amount","治疗量"),ReadField(g,heal,"overheal","溢出治疗"),"只计实际治疗");
   var limit=g.Op("multiply",g.Get(Cap),Expose(g,"每人每动作转化上限",.12));
   var prev=g.Test(g.Op("gt",effective,g.Const(0)),"发生实际治疗");
   g.Chain(heal,g.Test(g.Op("not",Is(g,Finishing)),"退场治疗不回充"),prev);
   for(int i=1;i<=4;i++){
     string key=Healing+i;Vars(g,key);
     var reset=g.Set(key,0);g.Wire(action,reset);action=reset;
     var isWho=g.Op("eq",who,g.Const(i),"第 "+i+" 位队员");
     var t=g.Test(isWho,"队员 "+i,true);
     if(i==1)g.Wire(prev,t);else g.Wire(prev,t,"in","else");
     var amount=g.Op("min",effective,g.Op("max",g.Const(0),g.Op("subtract",limit,g.Get(key))),"本次可转化量");
     g.Chain(t,g.Write(New,amount),g.Change(key,g.Get(New)),g.Test(Is(g,New),"尚有额度"),Convert(g,g.Get(New)));
     prev=t;
   }
   return g;
 }
 static SkillCanvas Haste(){
   var g=new SkillCanvas("生命过半时加速吐息");Vars(g,Speed);
   g.Chain(g.Entry("突破四","init"),g.Set(Speed,1));
   return g;
 }
 static SkillCanvas Constellation(int c){
   var g=new SkillCanvas(new[]{"","低血量追击","炽意与新蕊","冥月","安眠","幽骨","最后的冥蝶"}[c]);
   var start=g.Entry("命之座生效","init");
   switch(c){
    case 1:Vars(g,Grind);g.Chain(start,g.Set(Grind,1));break;
    case 2:Vars(g,Gift,Reserve);g.Chain(start,g.Set(Gift,2),g.Set(Reserve,1));break;
    case 3:g.Chain(start,Upgrade(g,"burst"),Upgrade(g,"attack",1));break;
    case 4:g.Chain(start,g.Cmd("skillHealBonus","受治疗加成提高","安眠",.20,configure:n=>n.Who="team"));break;
    case 5:g.Chain(start,Upgrade(g,"skill"));break;
    case 6:
      Vars(g,Frost);
      var reduce=g.Cmd("skillResist","冰元素抗性降低","冥蝶",-.2,configure:n=>{n.Duration=36000;n.Element="cryo";});
      Target(g,reduce,"enemies");g.Chain(start,g.Set(Frost,3),reduce);
      break;
   }
   return g;
 }
}
