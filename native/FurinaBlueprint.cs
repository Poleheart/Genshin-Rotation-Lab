namespace Rotation;

// Workshop authoring only. The saved character contains ordinary editable
// graphs and generic actions, with no prototype or native character delegate.
static partial class FurinaBlueprint {
 const string Form="始基力 · 芒",Refresh="沙龙换场",Salon="孤心沙龙",Singer="众水的歌者",
   Fanfare="气氛值",Stage="普世欢腾",Debounce="入账窗口",Queued="等待开窗",
   Starting="初始气氛",Cap="气氛加成上限",TotalCap="气氛累计上限",Speed="气氛获取系数",
   Amp="沙龙伤害加成",Haste="歌者间隔缩减",Gain="四命触发",Focus="万众瞩目",Contact="万众瞩目命中",
   Uses="万众瞩目次数",OusiaHeal="荒性持续治疗",InfusionCD="万众瞩目命中间隔",Overheal="停不了的圆舞";
 static readonly string[] Guests=["海薇玛夫人","乌瑟勋爵","谢贝蕾妲小姐"];
 static void Vars(SkillCanvas g,params string[] names){
   foreach(var key in names){
     var (max,initial,real)=key switch{
       Form or Queued=>(1,0,false),Uses=>(6,0,false),Starting=>(400,0,false),
       Cap or TotalCap=>(10000,300,false),Speed=>(100,1,true),Fanfare=>(10000,0,true),
       Amp or Haste=>(10,0,true),Refresh or Gain or Contact or Thorn=>(1000000,0,false),
       _=>throw new ArgumentException(key)};
     var variable=g.Resource(key,max,initial);
     variable.Real=real;
     // Internal counters are still available to the debugger. Show effective status values in combat.
     variable.Exposed=key==Uses;
   }
 }
 static BlueprintNode Talent(SkillCanvas g,string key,string label)=>g.N("talent",label,n=>n.Table=[..Tables[key]]);
 static BlueprintNode Is(SkillCanvas g,string key)=>g.Op("gt",g.Get(key),g.Const(0),key);
 static BlueprintNode Has(SkillCanvas g,string key)=>g.Op("gt",g.Query("hasStatus",key,key),g.Const(0),"状态生效");
 static BlueprintNode Missing(SkillCanvas g,string key)=>g.Op("not",Has(g,key),title:"未持有 · "+key);
 static BlueprintNode Status(SkillCanvas g,string key,int frames,bool hitlag=true)=>g.Cmd("skillStatus",key,key,
    configure:n=>{n.Duration=frames;n.Hitlag=hitlag;});
 static BlueprintNode Times(SkillCanvas g,BlueprintNode a,double n,string title)=>g.Op("multiply",a,g.Const(n),title);
 static BlueprintNode ScaledHP(SkillCanvas g,string k,string title)=>g.Op("multiply",Talent(g,k,title),g.Query("hp"),"生命上限乘倍率");
 static BlueprintNode Sequence(SkillCanvas g,string title,BlueprintNode first,BlueprintNode last){
   var seq=g.N("skillSequence",title);g.Wire(seq,first,"in","first");g.Wire(seq,last);return seq;
 }
 static BlueprintNode If(SkillCanvas g,BlueprintNode pass,string title,BlueprintNode yes,BlueprintNode no=null){
   var test=g.Test(pass,title,no!=null);g.Wire(test,yes);if(no!=null)g.Wire(test,no,"in","else");return test;
 }
 static BlueprintNode Steps(SkillCanvas g,params BlueprintNode[] steps){g.Chain(steps);return steps[0];}
 static BlueprintNode Part(SkillCanvas g,string type,string title,Action<BlueprintNode> config=null)=>g.N(type,title,n=>{
   StrikeNodes.Init(n,true);config?.Invoke(n);
 });

 // A strike remains a cluster of typed editor nodes. Shared conventions live
 // only in the authoring helper. Each connection survives package round trips.
 static BlueprintNode Shot(SkillCanvas g,string label,string tag,double radius,BlueprintNode mult=null,BlueprintNode flat=null,
    string element="hydro",double length=0,double y=0,string icd="none",int delay=0,bool attached=false,
    double halt=0,double poise=0,string strike=null,BlueprintNode infusion=null,BlueprintNode bonus=null,
    bool aura=true,bool primary=false,bool ignore=false,bool publicFlight=false,Action<BlueprintNode> range=null,string arkhe=null){
   var area=g.N("skillRange",length>0?"矩形范围":"圆形范围",n=>{n.Text=length>0?"box":"circle";n.BoxW=radius;n.BoxL=length;n.OffsetY=y;});
   range?.Invoke(area);
   var probe=Part(g,"skillProbe","判定命中");g.Wire(area,probe,"area","area");
   if(primary)g.Wire(Part(g,"skillCenter","主要目标的位置",n=>n.Text="primary"),probe,"center","setting");
   var damage=Part(g,"skillDamage",label,n=>{n.Value=0;n.Element=element;n.HitTag=tag;n.Text=label;n.IgnoreInfusion=ignore;n.StrikeKind=strike;n.Arkhe=arkhe;});
   if(mult!=null)g.Data(mult,damage);
   if(flat!=null)g.Data(flat,damage,"flat");
   if(bonus!=null)g.Data(bonus,damage,"bonus");
   if(infusion!=null){
     g.Data(g.Choose(infusion,g.Const(Array.IndexOf(SkillImpact.Elements,"hydro"),"水"),g.Const(Array.IndexOf(SkillImpact.Elements,"physical"),"物理"),"伤害元素"),damage,"element");
     g.Data(infusion,damage,"ignoreInfusion");
   }
   var launch=Part(g,"skillLaunch",label);
   g.Wire(probe,launch,"probe","probe");g.Wire(damage,launch,"damage","damage");
   if(aura){
     var apply=Part(g,"skillAura","沿用伤害元素 · 1U",n=>{n.Shared=true;n.Value=1;});
     if(icd!="none"){
       var cd=Part(g,"skillICD","附着冷却",n=>{
         if(icd=="pair"){n.Text="custom";n.ICD=1800;n.Max=2;n.Key="salon."+label;}
         else n.HitTag=icd;
       });
       g.Wire(cd,apply,"icd","setting");
     }
     g.Wire(apply,launch,"aura","aura");
   }
   var travel=publicFlight?Expose(g,"飞行帧",delay):null;
   void Setting(string id,string type,string title,Action<BlueprintNode> config){
     var part=Part(g,type,title,config);StrikeNodes.Show(launch,id);g.Wire(part,launch,id,"setting");
     if(publicFlight&&id is "flight" or "snapshot")g.Data(travel,part,id=="flight"?"delay":"snapshot");
   }
   if(delay>0){
     Setting("snapshot","skillSnapshot","命中时快照",n=>n.Delay=delay);
     Setting("flight","skillFlight",attached?"随召唤物取消":"命中延迟",n=>{n.Delay=delay;n.BoundFlight=attached;});
   }
   if(halt>0)Setting("halt","skillHalt","卡肉",n=>{n.Value=halt;n.Shared=tag=="normal";n.OffsetY=tag=="normal"?.01:0;});
   if(poise>0){
     Setting("poise","skillPoise","削韧",n=>n.Value=poise);
     Setting("blunt","skillBlunt","钝击",n=>n.Shared=true);
   }
   return launch;
 }

 internal static async Task<J> Create(){
   var pkg=await ActorLibrary.New();
   var a=pkg["actor"];a["name"]="芙宁娜 · 节点";a["type"]="SWORD_ONE_HAND";a["normals"]=4;a["el"]="hydro";
   a["energy"]=60;a["stamina"]=20;a["charges"]=1;a["stars"]=5;a["asc"]="cr";a["growth"]="five";
   a["body"]="BODY_GIRL";a["region"]="ASSOC_TYPE_FONTAINE";
   a["curve"][0]=new Arr(1191.65,18.9924,54.14615,0);
   a["promotion"]=new Arr(new Arr(0,0,0),new Arr(1021.7321,16.283075,46.4265),new Arr(1747.6997,27.85263,79.41375),
     new Arr(2715.6565,43.2787,123.39675),new Arr(3441.624,54.848255,156.384),
     new Arr(4167.592,66.41781,189.37125),new Arr(4893.559,77.987366,222.3585));
   a["moves"]["attack4"]=a["moves"]["attack3"].Copy();
   void Bind(string key,SkillCanvas g,int length=0,int cd=0){
     if(length!=0){
       var m=a["moves"][key];m["name"]=g.Doc.Name;m["frames"]=length;m["hit"]=0;m["cd"]=cd;
       m["element"]=key is "skill" or "burst"?"hydro":"physical";m["recovery"]=0;
     }
     GroupInterface.Sync(g.Doc);
     ActorLibrary.Bind(pkg,key,g.Layout());
   }
   for(int i=0;i<4;i++)Bind("attack"+(i+1),Normal(i),new[]{34,28,48,58}[i]);
   Bind("charge",Charge(),253);Bind("low_plunge",Plunge(false),75);Bind("high_plunge",Plunge(true),76);
   Bind("skill",Skill(),54);Bind("burst",Burst(),121,900);
   Bind("innate",Innate());Bind("a1",A1());Bind("a4",A4());Bind("c1",C1());Bind("c2",C2());
   Bind("c3",Upgrade("秘密藏心间，无人知我名。","burst"));Bind("c4",C4());
   Bind("c5",Upgrade("我已有觉察，他名即是…！","skill"));Bind("c6",C6());
   return pkg;
 }
}
