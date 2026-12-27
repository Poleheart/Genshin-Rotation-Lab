namespace Rotation;

static partial class FurinaBlueprint {
 static SkillCanvas A1(){
   var g=new SkillCanvas(Overheal);
   var evt=Listen(g,"heal");
   var surplus=g.N("gt","出现溢出治疗");g.Wire(evt,surplus,"a","field.overheal");g.Data(g.Const(0),surplus,"b");
   var valid=g.N("or","面向全队或场上角色");g.Wire(evt,valid,"a","field.toTeam");g.Data(Property(g,evt,"isActive","target"),valid,"b");
   var clock=Clock(g,Overheal,120,120,36000,who:"self");
   var restore=g.Cmd("skillHealPercent","全队每 2 秒恢复 2%",Overheal,fallback:.02,configure:n=>n.Who="team");
   g.Wire(clock,If(g,Has(g,Overheal),"仍在持续",restore,Slot(g,Overheal,g.N("skillStopCycle","停止治疗"))),"in","pulse");
   g.Chain(evt,g.Test(g.Op("not",Property(g,evt,"isSelf","source")),"由其他角色提供"),g.Test(surplus),g.Test(valid),
     Sequence(g,"刷新时保留原节拍",If(g,Missing(g,Overheal),"首次触发",clock),Status(g,Overheal,240)));
   return g;
 }
 static SkillCanvas A4(){
   var g=new SkillCanvas("无人听的自白");Vars(g,Amp,Haste);
   var hp=g.Op("divide",g.Query("hp"),g.Const(1000),"每千点生命值上限");
   var dmg=g.Op("min",Times(g,hp,.007,"每千点提高 0.7%"),g.Const(.28,"伤害加成上限"));
   var gap=g.Op("min",Times(g,hp,.004,"每千点缩短 0.4%"),g.Const(.16,"间隔缩减上限"));
   var clock=Clock(g,"生命上限采样",0,30,36000,who:"self");
   g.Wire(g.Entry("战斗初始化","init"),clock);
   g.Wire(clock,Steps(g,g.Write(Amp,dmg),g.Write(Haste,gap)),"in","pulse");
   return g;
 }
 static SkillCanvas C1(){
   var g=new SkillCanvas("爱是难驯鸟，哀乞亦无用。");Vars(g,Cap,Starting,TotalCap);
   g.Chain(g.Entry("初始化","init"),g.Set(Cap,400),g.Set(TotalCap,400),g.Set(Starting,150));return g;
 }
 static SkillCanvas C2(){
   var g=new SkillCanvas("女人皆善变，仿若水中萍。");Vars(g,TotalCap,Speed,Cap,Fanfare);
   var extra=g.Op("max",g.Op("subtract",g.Get(Fanfare),g.Get(Cap)),g.Const(0),"超过加成上限的部分");
   var bonus=g.Choose(Has(g,Stage),Times(g,extra,.0035,"每点提高 0.35%"),g.Const(0),"生命上限加成");
   g.Chain(g.Entry("初始化","init"),g.Set(TotalCap,800),g.Write(Speed,g.Const(3.5,"获取速度")),
     g.Cmd("skillStat","生命值上限提高",value:bonus,configure:n=>n.Stat="hp%"));
   g.Observe("气氛值 · 生命值上限加成%",Times(g,bonus,100,"转百分比"));return g;
 }
 static SkillCanvas Upgrade(string title,string key){
   var g=new SkillCanvas(title);g.Chain(g.Entry("初始化","init"),g.Cmd("skillTalent","天赋等级提高三级",key,3));return g;
 }
 static SkillCanvas C4(){
   var g=new SkillCanvas("若非处幽冥，怎知生可贵！");Vars(g,Gain);
   const string key="四命回能冷却";
   g.Chain(g.Entry("沙龙成员命中或歌者治疗","change",variable:Gain),g.Test(Missing(g,key),"回能冷却结束"),
     Status(g,key,300),g.Cmd("skillEnergy","恢复 4 点元素能量","若非处幽冥，怎知生可贵！",fallback:4));
   return g;
 }
 static SkillCanvas C6(){
   var root=new SkillCanvas("诸君听我颂，共举爱之杯！");Vars(root,Uses,Contact,Form);
   root.Chain(root.Entry("施放孤心沙龙","preSkill"),root.Set(Uses,0),Status(root,Focus,600));
   var g=root.Group("pneuma","芒 · 损耗当前生命值");
   var each=g.N("forObjects","逐位队员");Target(g,each,"team");
   var drain=g.Cmd("skillDrain","扣除当前生命的 1%",Focus,value:Times(g,Property(g,each,"currentHP"),.01,"当前生命值比例"));
   Target(g,drain,"current");g.Wire(each,drain,"in","each");
   var heal=root.Group("heal","荒 · 每位角色独立计时");
   var start=Status(heal,OusiaHeal,174);
   for(int i=0;i<4;i++){
     string key="荒性治疗 · 第"+(i+1)+"位";
     var clock=Clock(heal,key,60,60,36000,who:"member",index:i);
     var pulse=heal.Cmd("skillHealScaled",key,"万众瞩目 · 荒",value:Times(heal,heal.Query("hp"),.04,"生命上限的 4%"));
     Target(heal,pulse,"member",i);
     var stop=Slot(heal,key,heal.N("skillStopCycle","治疗到期"));
     heal.Wire(clock,If(heal,Has(heal,OusiaHeal),"荒性治疗持续中",pulse,stop),"in","pulse");
     heal.Wire(start,clock);start=clock;
   }
   var extend=root.Cmd("skillExtend","追加 174 帧且保留节拍",OusiaHeal,configure:n=>n.Duration=174);
   var ousia=If(root,Has(root,OusiaHeal),"已开始持续治疗",extend,root.Invoke("heal"));
   var onHit=If(root,Is(root,Form),"当前为芒",root.Invoke("pneuma"),ousia);
   var record=Steps(root,root.Add(Uses,1),If(root,root.Op("ge",root.Get(Uses),root.Const(6)),"第六次结束",Status(root,Focus,0)));
   root.Chain(root.Entry("强化攻击命中敌人","change",variable:Contact),root.Test(Missing(root,InfusionCD),"命中冷却结束"),
     Status(root,InfusionCD,6),Sequence(root,"先结算命中效果，再消耗次数",onHit,record));
   root.Observe("万众瞩目剩余帧",root.Query("status",Focus));root.Observe("荒性治疗剩余帧",root.Query("status",OusiaHeal));return root;
 }
}
