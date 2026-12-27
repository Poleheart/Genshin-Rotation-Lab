namespace Rotation;

// Editable sample. This class runs only when the workshop creates a package.
// No hero identifier, action implementation or materialized damage is embedded
// in the executable plan. All mechanics below are ordinary editor operations.
static partial class SandroneBlueprint {
 const string Power="解算功率×10",Mode="法洁欧状态",Shots="射线计数",Divisor="增长除数",Limit="段数上限",Loss="累计损失×10",Tactics="战术层数",Enhance="第二发加成",Bonus="光束加成%",Life="改进战术计时";
 static void Shared(SkillCanvas g,params string[] names){
   foreach(string name in names){
     var (cap,initial)=name switch{
       Power or Loss=>(1000,0),Mode=>(3,0),Shots=>(256,0),Divisor=>(2,1),Limit=>(12,3),
       Tactics=>(10,0),Enhance=>(3,0),Bonus=>(100,0),_=>throw new ArgumentException(name)};
     g.Resource(name,cap,initial);
   }
 }
 static BlueprintNode Talent(SkillCanvas g,string key,string name)=>g.N("talent",name,n=>n.Table=[..Tables[key]]);
 static BlueprintNode Stars(SkillCanvas g,BlueprintNode kind,BlueprintNode basic,BlueprintNode conduct,BlueprintNode swirl){
   var first=g.Op("eq",kind,g.Const(1,"星超导"));
   var second=g.Op("eq",kind,g.Const(2,"星扩散"));
   var v=g.Choose(second,swirl,basic,"星扩散 / 普通");
   return g.Choose(first,conduct,v,"星超导 / 其他");
 }
 static BlueprintNode Particle(SkillCanvas g)=>g.Cmd("skillParticle","共享微粒冷却","冰微粒",1,configure:n=>{n.Element="cryo";n.ICD=150;n.Hitlag=true;});

 internal static async Task<J> Create(){
   var pkg=await ActorLibrary.New();
   var a=pkg["actor"];a["name"]="桑多涅 · 节点";a["type"]="CLAYMORE";a["normals"]=3;a["el"]="cryo";
   a["energy"]=60;a["stamina"]=0;a["charges"]=1;a["stars"]=5;a["asc"]="cr";a["growth"]="five";
   a["body"]="BODY_GIRL";a["region"]="ASSOC_TYPE_SNEZHNAYA_STAR";
   a["curve"][0]=new Arr(1029.5856,26.6266,58.57357,0);
   a["promotion"]=new Arr(new Arr(0,0,0),new Arr(882.77655,22.828234,50.2227),new Arr(1510.0126,39.048294,85.90725),
     new Arr(2346.3271,60.67504,133.48665),new Arr(2973.5632,76.8951,169.1712),
     new Arr(3600.799,93.115166,204.85574),new Arr(4228.035,109.33523,240.5403));
   void Bind(string key,SkillCanvas g,int length=0,int cd=0,bool physical=false){
     if(length!=0){
       var m=a["moves"][key];m["name"]=g.Doc.Name;m["frames"]=length;m["hit"]=0;m["cd"]=cd;
       m["element"]=physical?"physical":"cryo";m["recovery"]=0;
     }
     ActorLibrary.Bind(pkg,key,g.Layout());
   }
   for(int i=0;i<3;i++)Bind("attack"+(i+1),Normal(i),new[]{53,46,87}[i],physical:true);
   Bind("low_plunge",Plunge(false),85,physical:true);Bind("high_plunge",Plunge(true),87,physical:true);
   Bind("charge",Charge(),252);Bind("skill",Skill(),46,240);Bind("burst",Burst(),128,900);
   Bind("innate",Stellar());Bind("a1",A1());Bind("a4",A4());Bind("c1",C1());Bind("c2",C2());
   Bind("c3",Upgrade("不叹日落，不羡月升","attack"));Bind("c4",C4());
   Bind("c5",Upgrade("万象皆灰，唯理明畅","burst"));Bind("c6",C6());
   return pkg;
 }

 static SkillCanvas Normal(int i){
   var g=new SkillCanvas("事象数式·自明演绎 · 第"+(i+1)+"段");
   int hit=new[]{24,25,49}[i];double width=new[]{4.3,2.7,2.5}[i];
   var t=g.Motion(hit,new(){["aim"]=hit,["skill"]=hit,["burst"]=hit,["dash"]=hit,["jump"]=hit,["swap"]=hit,
      ["attack"]=new[]{30,31,69}[i],["walk"]=new[]{38,46,79}[i]},true);
   if(i==0)t.Timing.Support=[24,17];
   string name=new[]{"普通攻击一段","普通攻击二段","普通攻击三段"}[i];
   var p=new LaunchOptions{ICD="normal",Snapshot=hit,Poise=new[]{102,89.9,137.5}[i],Blunt=true,
      DefenseHalt=true,Hitlag=i==2?.12*60:6,Factor=.01};
   var shot=g.Cue("normal","起手 · "+name,0,false);
   shot.Launch(name,Talent(shot,"attack"+(i+1),"普通攻击倍率"),"normal","physical",p,width,i==0?2.5:0,new[]{.5,.15,2}[i],hit);
   return g;
 }
 static SkillCanvas Plunge(bool high){
   var g=new SkillCanvas(high?"高空下落攻击":"低空下落攻击");
   g.Motion(47,high?new(){["attack"]=58,["skill"]=59,["burst"]=58,["dash"]=47,["walk"]=86,["swap"]=71}
                :new(){["attack"]=57,["skill"]=56,["burst"]=56,["dash"]=47,["swap"]=69});
   var optional=g.Cue("path","下落期间",0,false,"path","路径");
   var collision=optional.Test(optional.Op("gt",optional.Clock("param","collision"),optional.Const(0)),"路径接触目标");
   optional.Chain(collision,optional.Launch("下落期间伤害",Talent(optional,"collision","下落倍率"),"plunge","physical",new(){Snapshot=41,Blunt=true},1,delay:41));
   var hit=g.Cue("impact","坠地冲击",0,false);
   hit.Launch(high?"高空坠地冲击":"低空坠地冲击",Talent(hit,high?"highPlunge":"lowPlunge","冲击倍率"),"plunge","physical",
      new(){Snapshot=47,Blunt=true,Poise=high?200:150},high?5:3,y:1,delay:47);
   return g;
 }

 static SkillCanvas Skill(){
   var g=new SkillCanvas("事象数式·游衍解析");
   Shared(g,Power,Enhance);
   g.Motion(6,new(){["attack"]=10,["burst"]=6,["dash"]=26,["swap"]=27},false,"jump","walk");
   g.Chain(g.Entry("施放减去 70 点","begin"),g.Add(Power,-700));
   g.Cue("repair","维修 10 点",6,false,"repair","维修").Add(Power,-100);
   g.CallAt("repair","维修 10 点",12,false,"repair","维修");g.CallAt("repair","维修 10 点",18,false,"repair","维修");
   var p=g.Cue("shots","棱晶弹双发",19);
   LaunchOptions Options(int offset=0)=>new(){Center="primary",Snapshot=5+offset,Travel="travel"};
   var first=p.Launch("棱晶弹",Talent(p,"skill","战技倍率"),"skill","cryo",Options(),.5,delay:15,onHit:Particle(p));
   var kind=p.Query("radiance");
   var mult=Stars(p,kind,Talent(p,"skill","战技倍率"),Talent(p,"skillSSC","星超导倍率"),Talent(p,"skillSSw","星扩散倍率"));
   var bonus=p.Op("add",p.Const(1),p.Get(Enhance),"读取突破一强化");
   var second=p.Launch("棱晶弹",p.Op("multiply",mult,bonus),"skill","cryo",Options(24),.5,delay:39,reaction:kind);
   p.Chain(first,second);
   return g;
 }
 static SkillCanvas Burst(){
   var g=new SkillCanvas("事象数式·万理证毕");
   Shared(g,Bonus);
   g.Motion(100,new(){["attack"]=101,["skill"]=100,["dash"]=103,["jump"]=103,["walk"]=105,["swap"]=102}).Timing.EnergyDelay=7;
   var bombard=g.Cue("area","轰炸 1",123);
   bombard.Launch("轰炸",Talent(bombard,"burst","轰炸倍率"),"burst","cryo",new(){Center="primary",ICD="burst"},7.3);
   g.CallAt("area","轰炸 2",135);g.CallAt("area","轰炸 3",147);
   var ray=g.Cue("ray","负温聚能光束",177,true,"ray","光束");
   var kind=ray.Query("radiance");
   var bonus=ray.Op("add",ray.Const(1),ray.Op("multiply",ray.Get(Bonus),ray.Const(.01)),"读取起手结算的战术");
   var mult=Stars(ray,kind,Talent(ray,"burstRay","末段倍率"),
      ray.Op("multiply",Talent(ray,"burstRaySSC","星超导倍率"),bonus),ray.Op("multiply",Talent(ray,"burstRaySSw","星扩散倍率"),bonus));
   ray.Launch("负温聚能光束",mult,"burst","cryo",new(){Center="primary",ICD="burst",Blunt=true,Poise=70,AlternatePoise=100},7.5,reaction:kind);
   return g;
 }
}
