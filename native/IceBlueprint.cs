namespace Rotation;

// The workshop serializes ordinary groups, timelines and value ports. The
// simulation has no knowledge of this template's names or character ID.
sealed partial class IceBlueprint:Adaptation {
 const string Seed="新蕊",Cap="新蕊上限",Pet="死龙",World="遗世冥域",Zone="冥域范围",Beat="吐息周期",
   Counter="吐息段数",Bond="本次死龙",Link="连携指令",Finishing="正在退场",Exit="退场次数",Power="苦痛增伤",Mark="苦痛",
   Used="月茧已用",Healing="治疗转化量",New="本次恢复",Gift="炽意",Free="免耗次数",Reserve="连携回补",Speed="疾行",
   Grind="临界追击",Frost="额外弹射",Next="回补就绪",Age="代偿合计";
 static void Vars(SkillCanvas g,params string[] keys){
   foreach(var key in keys){
     var max=key switch{
       Seed or Cap or New or Bond or Age=>100000000,
       Counter or Power or Frost=>3,Gift or Free=>2,Exit=>1000000,
       _ when key.StartsWith(Healing)=>100000000,_=>1
     };
     var v=g.Resource(key,max);
     v.Real=key is Seed or New or Age||key.StartsWith(Healing);
     v.Exposed=key is Seed or Cap or Counter or Bond or Exit or Used or Power or Free or Age;
   }
 }
 static BlueprintNode ReadPet(SkillCanvas g)=>Slot(g,Pet,g.N("skillSummonRead","读取死龙"));
 static BlueprintNode Value(SkillCanvas g,BlueprintNode source,string field,string label){
    var add=g.N("add",label);g.Wire(source,add,"a",field);g.Data(g.Const(0),add,"b");return add;
 }
 static BlueprintNode PetValue(SkillCanvas g,string field,string label)=>Value(g,ReadPet(g),field,label);
 static BlueprintNode Order(SkillCanvas g){
    var cmd=Slot(g,Pet,g.N("skillOrder","命令本次死龙"));g.Data(g.Get(Bond),cmd,"instance");return cmd;
 }
 static BlueprintNode Life(SkillCanvas g,BlueprintNode delta,string label){
    var life=Slot(g,Pet,g.Cmd("skillVitality",label,value:delta));g.Data(g.Get(Bond),life,"instance");return life;
 }
 static BlueprintNode Pool(SkillCanvas g,BlueprintNode delta)=>g.Write(Seed,
    g.Op("min",g.Get(Cap),g.Op("add",g.Get(Seed),delta),"不超过新蕊上限"));
 static BlueprintNode Convert(SkillCanvas g,BlueprintNode delta){
    return If(g,Is(g,Bond),"死龙在场",Life(g,delta,"转化为死龙生命值"),Pool(g,delta));
 }
 static BlueprintNode Ratio(SkillCanvas g,BlueprintNode ratio)=>g.Op("multiply",g.Query("hp"),ratio,"生命值上限乘倍率");
 static BlueprintNode PerEnemy(SkillCanvas g,string name,string tag,BlueprintNode ratio,bool bounce=false){
   var each=g.N("forObjects","分别检查每名敌人");
   var hp=Property(g,each,"hpRatio","object");
   var bonus=g.Choose(g.Op("le",hp,g.Const(.5)),g.Const(1.4),
     g.Choose(g.Op("le",hp,g.Const(.8)),g.Const(1.2),g.Const(1)),"低生命值追击");
   var mult=g.Op("multiply",ratio,g.Choose(Is(g,Grind),bonus,g.Const(1)));
   var shot=Shot(g,name,"cryo",tag,flat:Ratio(g,mult),targets:Members(g,"current"),icd:tag);
   if(!bounce){
     Target(g,each,"enemies");g.Wire(each,shot,"in","each");return each;
   }
   var range=g.N("skillRange","弹射范围",n=>{n.Text="circle";n.BoxW=12;n.OffsetY=0;});
   var pick=g.N("filterSet","圈内仍存活",n=>{n.Text="player";n.Element="any";n.Status="stable";n.Num=0;});
   Target(g,pick,"enemies","input");g.Wire(range,pick,"area","area");
   var frozen=g.N("snapshotSet","只冻结本段候选");g.Wire(pick,frozen,"input","objects");
   var count=g.N("summarize","候选数量",n=>n.Text="count");g.Wire(frozen,count,"objects","objects");
   g.Wire(frozen,each,"objects","objects");
   var rnd=g.N("draw","均匀抽取一名",n=>{n.Text="real";n.BoxW=0;n.BoxL=1;});
   var index=g.Op("floor",g.Op("multiply",rnd,count));
   var match=g.Test(g.Op("eq",Value(g,each,"index","当前序号"),index),"本次选中的敌人");
   g.Wire(each,match,"in","each");g.Wire(match,shot);
   return Steps(g,frozen,rnd,each);
 }
 static SkillCanvas Basic(string tag,int index,double ratio,int frame){
   string name=tag switch{"normal"=>"凋零之月 · "+index,"charge"=>"重击 · 蝶影",_=>index==1?"低空下落攻击":"高空下落攻击"};
   var root=new SkillCanvas(name);
   var g=root.Cue("strike",name,frame);
   var hit=Shot(g,name,"cryo",tag,flat:Ratio(g,Rank(g,"生命值倍率",ratio)),pick:tag=="normal"?"near":"all",radius:tag=="normal"?10:5,icd:tag=="normal"?"normal":"none");
   if(tag=="charge"){
     Vars(root,Bond,Link);
     g.Chain(hit,g.Test(Is(g,Bond),"死龙在场"),g.Set(Link,0),Order(g));
   }
   return root;
 }
 static BlueprintNode Pay(SkillCanvas g,double scale){
    var each=g.N("forObjects","逐人消耗当前生命");Target(g,each,"team");
    var current=Property(g,each,"currentHP","object");
    var cost=g.Op("multiply",current,Expose(g,"队员消耗比例",scale));
    var floor=g.Op("max",g.Const(0),g.Op("subtract",current,g.Const(1)),"至少保留 1 点生命");
    var drain=g.Cmd("skillDrain","实际扣除生命值","冥蝶 · 队员消耗",value:g.Op("min",cost,floor));
    Target(g,drain,"current");g.Wire(each,drain,"in","each");return each;
 }
 static void Spread(SkillCanvas g){
    var one=g.N("filterSet","最近的主目标",n=>{n.Text="player";n.Element="any";n.Status="distance";n.Num=1;});
    Target(g,one,"enemies","input");
    var saved=g.N("snapshotSet","冻结主目标");g.Wire(one,saved,"input","objects");
    var others=g.N("combineSet","排除主目标",n=>n.Text="except");
    Target(g,others,"enemies","left");g.Wire(saved,others,"right","objects");
    var first=Shot(g,"冥蝶 · 主目标","cryo","skill",flat:Ratio(g,Rank(g,"主目标倍率",.50)),targets:saved,radius:10,icd:"skill");
    var near=Shot(g,"冥蝶 · 邻近目标","cryo","skill",flat:Ratio(g,Rank(g,"邻近倍率",.30)),targets:others,radius:5,icd:"skill");
    g.Chain(Pay(g,.3),saved,first,near);
 }
 static void Duo(SkillCanvas g){
    var hit=PerEnemy(g,"冥龙之环拥 · 遐蝶","skill",Rank(g,"连携倍率",.30));
    var refund=Steps(g,g.Set(Next,0),Pool(g,Scale(g,g.Get(Cap),.30,"回补 30%")));
    g.Chain(Pay(g,.4),hit,g.Set(Link,1),Order(g),g.Set(Link,0),If(g,Is(g,Next),"本次连携可回补",refund));
 }
 static SkillCanvas Skill(){
   var root=new SkillCanvas("冥蝶，拂掠的幽骨");
   Vars(root,Bond,Link,Cap,Seed,Next,Grind);
   Spread(root.Group("spread","常态 · 逐人扣除与扩散"));
   Duo(root.Group("duo","强化 · 双人连携"));
   var g=root.Cue("mode","按本次死龙选择战技",19);
   If(g,Is(g,Bond),"死龙在场",g.Invoke("duo"),g.Invoke("spread"));
   return root;
 }
 internal static async Task<J> Create(){
   var pkg=await Actor("遐蝶","CATALYST","cryo",3,"cr",60,1300,18,58);
   for(int i=0;i<3;i++)
     Bind(pkg,"attack"+(i+1),Basic("normal",i+1,new[]{.08,.09,.13}[i],new[]{11,13,22}[i]),new[]{29,32,48}[i],elemental:true);
   Bind(pkg,"charge",Basic("charge",0,.20,33),55,elemental:true);
   Bind(pkg,"low_plunge",Basic("plunge",1,.18,28),64,elemental:true);
   Bind(pkg,"high_plunge",Basic("plunge",2,.25,36),72,elemental:true);
   Bind(pkg,"skill",Skill(),54,240);Bind(pkg,"burst",Burst(),72,540);
   Bind(pkg,"innate",Passive());Bind(pkg,"a1",HealConversion());Bind(pkg,"a4",Haste());
   for(int c=1;c<=6;c++)Bind(pkg,"c"+c,Constellation(c));
   return pkg;
 }
}
