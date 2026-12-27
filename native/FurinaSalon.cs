namespace Rotation;

static partial class FurinaBlueprint {
 static BlueprintNode Expose(SkillCanvas g,string name,double value)=>g.N("input",name,n=>n.Value=value);
 static BlueprintNode SetOf(SkillCanvas g,string key,int index=0)=>g.N("objects",key=="member"?"第 "+(index+1)+" 位":SharedNodes.Sets[key],
    n=>{n.Text=key;n.Num=index;});
 static void Target(SkillCanvas g,BlueprintNode command,string key,int index=0,string port="objects")=>
   g.Wire(SetOf(g,key,index),command,port,"objects");
 static BlueprintNode Property(SkillCanvas g,BlueprintNode source,string key,string output="object"){
   var n=g.N("property",SharedNodes.Properties[key],x=>x.Text=key);g.Wire(source,n,"object",output);return n;
 }
 static BlueprintNode Slot(SkillCanvas g,string id,BlueprintNode node,string port="slot"){
   g.Wire(g.N("skillSlot",id,n=>n.Key=id),node,port,"slot");return node;
 }
 static BlueprintNode Clock(SkillCanvas g,string id,int first,int gap,int count=0,string host=null,string who=null,int index=0){
   var cycle=Slot(g,id,g.N("skillCycle",id,n=>{n.Delay=first;n.Num=gap;n.Max=count;n.Duration=0;}));
   if(host!=null)Slot(g,host,cycle,"host");
   if(who!=null)Target(g,cycle,who,index,"clock");
   return cycle;
 }
 // Separate slot readers avoid feedback data links on the scheduler.
 static BlueprintNode ReadClock(SkillCanvas g,string id)=>Slot(g,id,g.N("skillCycleRead",id));
 static void WatchTicks(SkillCanvas g,string id,string label)=>g.Wire(ReadClock(g,id),g.N("skillReadout",label),"value","ticks");
 static BlueprintNode Host(SkillCanvas g,string name){
   var host=Slot(g,name,g.N("skillHost",name));
   var left=g.Query("status",Salon,"沙龙剩余帧");
   g.Data(g.Op("add",left,g.Const(1),"含状态最后一帧"),host,"duration");return host;
 }
 static BlueprintNode Dismiss(SkillCanvas g,string name)=>Slot(g,name,g.N("skillDismiss","召回 · "+name));
 static SkillCanvas Skill(){
   var root=new SkillCanvas(Salon);Vars(root,Form,Refresh,Amp,Haste,Gain);
   var motion=root.Motion(18,new(){["attack"]=53,["charge"]=53,["dash"]=18,["jump"]=18,["walk"]=42,["swap"]=53});
   var form=Is(root,Form);
   void Frames(string port,int p,int o)=>root.Data(root.Choose(form,root.Const(p,"芒"),root.Const(o,"荒"),"芒与荒 · 衔接帧"),motion,port);
   Frames("length",57,54);Frames("queue",15,18);Frames("after_dash",15,18);Frames("after_walk",41,42);
   foreach(string key in new[]{"attack","charge","swap"})Frames("after_"+key,56,53);
   var ousia=root.Group("ousia","荒 · 水泡与沙龙");
   var bubble=Shot(ousia,"孤心沙龙 · 水泡","skill",5,flat:ScaledHP(ousia,"skillOusiaBubble","水泡倍率"),delay:18);
   ousia.Chain(bubble,Status(ousia,Salon,1754,false),ousia.Timer(18,"水泡命中后登场",ousia.Add(Refresh,1),"recast"),
       ousia.Cmd("skillUseCD","战技冷却","skill",1200));
   var pneuma=root.Group("pneuma","芒 · 众水的歌者");
   pneuma.Chain(Status(pneuma,Salon,1746,false),pneuma.Timer(10,"歌者登场",pneuma.Add(Refresh,1),"recast"),
       pneuma.Timer(10,"芒性冷却起点",pneuma.Cmd("skillUseCD","战技冷却","skill",1200),"recast"));
   var e=root.Cue("start","孤心沙龙 · 起手",0,false,"cast","元素战技");
   If(e,Is(e,Form),"芒性起手",e.Invoke("pneuma"),e.Invoke("ousia"));
   for(int i=0;i<Guests.Length;i++){
      root.Resource(Guests[i]+" · 人数",4,0,false);
      Guest(root,i);
   }
   HealingSinger(root);
   var members=Steps(root,root.Invoke("guest1"),root.Invoke("guest2"),root.Invoke("guest3"));
   var summon=Sequence(root,"先召回歌者",Dismiss(root,Singer),members);
   var solo=root.Invoke("singer");
   foreach(var name in Guests.Reverse())solo=Sequence(root,"切换至歌者",Dismiss(root,name),solo);
   root.Chain(root.Entry("重施或始基力改变","change",variable:Refresh),root.Test(Has(root,Salon),"战技有效"),
      If(root,Is(root,Form),"当前为芒",solo,summon));
   root.Observe("孤心沙龙剩余帧",root.Query("status",Salon));
   return root;
 }
 static BlueprintNode Schedule(SkillCanvas g,BlueprintNode first,BlueprintNode draw){
   var z=g.Op("add",Times(g,draw,1.0403,"标准差"),g.Const(4.073023273,"均值"));
   var offset=g.Op("pow",g.Op("max",z,g.Const(0)),g.Op("divide",g.Const(1),g.Const(.728,"分布参数")),"反变换");
   offset=g.Op("min",g.Op("subtract",offset,g.Const(7)),g.Const(7),"随机偏移 · ±7 帧");
   return g.Op("round",g.Op("add",first,offset),title:"相对目标帧 · 整体取整");
 }
 static void Guest(SkillCanvas root,int i){
   string name=Guests[i],key=name+" · 人数",id=name+" · 周期";
   string talent=new[]{"skillChevalmarin","skillUsher","skillCrabaletta"}[i];
   var g=root.Group("guest"+(i+1),name+" · 计时与攻击");
   var host=Host(g,name);
   var baseFrame=Expose(g,"首次基准帧",new[]{72.3333,74.5,71.5926}[i]);
   var period=Expose(g,"周期均值",new[]{97.5858,202.138,313.859}[i]);
   var cost=Expose(g,"扣血比例",new[]{.016,.024,.036}[i]);
   var first=g.N("draw","首次随机偏移",n=>n.Text="combatNormal");
   var cycle=Clock(g,id,72,1,host:name);
   g.Wire(host,first,"in","created");g.Wire(first,cycle);g.Data(Schedule(g,baseFrame,first),cycle,"first");
   var each=g.N("forObjects","逐人判断生命值");Target(g,each,"team");
   var hp=Property(g,each,"maxHP");
   var drain=g.Cmd("skillDrain",name+" · 损耗生命值",name,value:g.Op("multiply",hp,cost,"按队员生命上限"));
   Target(g,drain,"current");
   var protect=g.Op("and",Property(g,each,"isActive"),g.Op("gt",g.Query("burstState"),g.Const(0)),"前台正在施放爆发");
   var count=Steps(g,g.Test(g.Op("gt",Property(g,each,"hpRatio"),Expose(g,"生命比例门槛",.5)),"严格高于 50%"),
       g.Add(key,1),g.Test(g.Op("not",protect),"允许损耗生命值"),drain);
   g.Wire(each,count,"in","each");
   var factor=g.Op("add",g.Const(1),g.Op("multiply",g.Get(key),Expose(g,"每人增幅",.1),"合格人数乘增幅"),"本击倍率系数");
   var dmg=g.Op("multiply",ScaledHP(g,talent,"成员攻击倍率"),factor,"按本次合格人数增加伤害");
   var hit=Shot(g,name,"skill",new[]{.5,2.5,3.5}[i],flat:dmg,bonus:g.Get(Amp),icd:i==2?"none":"pair",
       delay:new[]{20,40,41}[i],attached:true,primary:true,publicFlight:true);
   var particle=g.Cmd("skillParticle","水元素微粒 · 共享冷却","沙龙微粒",1,configure:n=>{n.Element="hydro";n.ICD=150;n.Hitlag=true;});
   g.Wire(hit,particle,"in","contact");g.Wire(particle,g.Add(Gain,1));
   var next=g.N("draw","下一次随机偏移",n=>n.Text="combatNormal");
   var time=ReadClock(g,id);
   var elapsed=g.N("multiply","触发次数乘周期均值");g.Wire(time,elapsed,"a","ticks");g.Data(period,elapsed,"b");
   var target=Schedule(g,g.Op("add",baseFrame,elapsed,"相对创建帧"),next);
   var gap=g.N("subtract","距下次触发帧");g.Data(target,gap,"a");g.Wire(time,gap,"b","elapsed");
   var retime=Slot(g,id,g.N("skillRetime","按绝对进度重排"));
   g.Data(gap,retime,"duration");
   g.Wire(cycle,Steps(g,g.Test(g.Op("not",Is(g,Form)),"仅荒性发起新攻击"),g.Set(key,0),each,hit,next,retime),"in","pulse");
   WatchTicks(root,id,name+" · 出手次数");
   root.Observe(name+" · 合格人数",root.Get(key));
 }
 static void HealingSinger(SkillCanvas root){
   var g=root.Group("singer",Singer+" · 前台治疗");
   var host=Host(g,Singer);
   var cycle=Clock(g,"歌者 · 周期",63,120,host:Singer);
   g.Wire(host,cycle,"in","created");
   g.Data(Expose(g,"首次治疗帧",63),cycle,"first");
   var gap=g.Op("round",g.Op("multiply",g.Op("subtract",g.Const(1),g.Get(Haste)),Expose(g,"治疗基础间隔",120),"缩短后间隔"),title:"间隔取整");
   g.Data(gap,cycle,"interval");
   var amount=g.Op("add",Talent(g,"skillSingerHealFlat","固定治疗量"),ScaledHP(g,"skillSingerHealScale","治疗倍率"));
   var heal=g.Cmd("skillHealScaled",Singer+" · 治疗",Singer,value:amount,configure:n=>n.Who="active");
   g.Wire(cycle,If(g,Is(g,Form),"仅芒性提供治疗",heal),"in","pulse");g.Wire(heal,g.Add(Gain,1));
   WatchTicks(root,"歌者 · 周期","众水的歌者 · 治疗次数");
 }
}
