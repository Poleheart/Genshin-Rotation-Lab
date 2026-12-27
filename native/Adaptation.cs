namespace Rotation;

// Template construction helpers. Nothing here runs in a battle. The editor
// serializes the individual ports, links, timelines and nested groups.
abstract class Adaptation {
 protected static BlueprintNode Expose(SkillCanvas g,string title,double value)=>g.N("input",title,n=>n.Value=value);
 protected static BlueprintNode Scale(SkillCanvas g,BlueprintNode x,double k,string title=null)=>g.Op("multiply",x,g.Const(k),title);
 protected static BlueprintNode Is(SkillCanvas g,string key)=>g.Op("gt",g.Get(key),g.Const(0),key+"生效");
 protected static BlueprintNode Has(SkillCanvas g,string key)=>g.Op("gt",g.Query("hasStatus",key,key),g.Const(0),"持有"+key);
 protected static BlueprintNode Status(SkillCanvas g,string key,int frames)=>g.Cmd("skillStatus",key,key,configure:n=>n.Duration=frames);
 protected static BlueprintNode Seq(SkillCanvas g,BlueprintNode first,BlueprintNode next,string name="执行顺序"){
    var seq=g.N("skillSequence",name);g.Wire(seq,first,"in","first");g.Wire(seq,next);return seq;
 }
 protected static BlueprintNode If(SkillCanvas g,BlueprintNode pass,string name,BlueprintNode yes,BlueprintNode no=null){
    var test=g.Test(pass,name,no!=null);g.Wire(test,yes);if(no!=null)g.Wire(test,no,"in","else");return test;
 }
 protected static BlueprintNode Steps(SkillCanvas g,params BlueprintNode[] steps){g.Chain(steps);return steps[0];}
 protected static BlueprintNode Param(SkillCanvas g,string key,string label,string hint,int value=0)=>
   g.N("skillParam",label,n=>{n.Key=key;n.ParameterHint=hint;n.Value=value;});
 protected static BlueprintNode Repeat(SkillCanvas g,BlueprintNode count,BlueprintNode body,string name){
    var n=g.N("skillRepeat",name);g.Data(count,n,"count");g.Wire(n,body,"in","each");return n;
 }
 protected static BlueprintNode Slot(SkillCanvas g,string name,BlueprintNode n,string port="slot"){
    g.Wire(g.N("skillSlot",name,q=>q.Key=name),n,port,"slot");return n;
 }
 protected static BlueprintNode End(SkillCanvas g,string key)=>Slot(g,key,g.N("skillDismiss","结束 · "+key));
 protected static BlueprintNode Watch(SkillCanvas g,string key,string name)=>
    g.N("listen",name,n=>n.Signal=SharedNodes.Native["core."+key].Copy());
 protected static BlueprintNode Property(SkillCanvas g,BlueprintNode src,string key,string port="target"){
    var p=g.N("property",SharedNodes.Properties[key],n=>n.Text=key);g.Wire(src,p,"object",port);return p;
 }
 protected static BlueprintNode Members(SkillCanvas g,string key)=>g.N("objects",SharedNodes.Sets[key],n=>n.Text=key);
 protected static void Target(SkillCanvas g,BlueprintNode dst,string key,string port="objects")=>g.Wire(Members(g,key),dst,port,"objects");
 protected static BlueprintNode Count(SkillCanvas g,string key){
    var n=g.N("summarize","对象数量",q=>q.Text="count");Target(g,n,key);return n;
 }
 protected static BlueprintNode TestField(SkillCanvas g,BlueprintNode ev,string key,string name){
    var t=g.N("skillTest",name);g.Wire(ev,t,"test","field."+key);return t;
 }
 protected static BlueprintNode ReadField(SkillCanvas g,BlueprintNode ev,string key,string name){
    var x=g.N("add",name);g.Wire(ev,x,"a","field."+key);g.Data(g.Const(0),x,"b");return x;
 }
 protected static BlueprintNode Stat(SkillCanvas g,string name,string key,BlueprintNode amount,int frames=0,string who="self")=>
    g.Cmd("skillStat",name,name,value:amount,configure:n=>{n.Stat=key;n.Duration=frames;n.Who=who;});
 protected static BlueprintNode Upgrade(SkillCanvas g,string which,int amount=3)=>g.Cmd("skillTalent","提升战斗天赋",which,amount);
 protected static BlueprintNode Rank(SkillCanvas g,string name,double atTen){
    double[] k=[.56,.60,.64,.70,.74,.78,.84,.90,.95,1,1.05,1.10,1.16,1.22,1.28];
    return g.N("talent",name,n=>n.Table=k.Select(v=>Math.Round(v*atTen,7)).ToList());
 }
 protected static BlueprintNode Part(SkillCanvas g,string type,string label,Action<BlueprintNode> set=null)=>
    g.N(type,label,n=>{StrikeNodes.Init(n,true);set?.Invoke(n);});
 protected static BlueprintNode Shot(SkillCanvas g,string label,string element,string tag,BlueprintNode mult=null,BlueprintNode flat=null,
   string pick="all",bool split=false,double radius=12,string icd="none",BlueprintNode targets=null,bool bind=false,int delay=0,bool primary=false,string icdTag=null,string icdGroup=null){
    var probe=Part(g,"skillProbe","判定命中");
    if(targets==null||radius>0){
      var area=g.N("skillRange",radius+" 米",n=>{n.Text="circle";n.BoxW=radius;n.OffsetY=0;});g.Wire(area,probe,"area","area");
    }
    if(primary)g.Wire(Part(g,"skillCenter","主要目标的位置",n=>n.Text="primary"),probe,"center","setting");
    if(targets!=null)g.Wire(targets,probe,"objects","objects");
    if(pick!="all"){
      g.Wire(Part(g,"skillSort",pick switch{"random"=>"随机弹射","highestHP"=>"当前生命值最高",_=>"距离最近"},n=>n.Text=pick),probe,"sort","setting");
      g.Wire(Part(g,"skillLimit","单体",n=>n.Num=1),probe,"max","setting");
    }
    var d=Part(g,"skillDamage",label,n=>{n.Text=label;n.Value=0;n.Element=element;n.HitTag=tag;n.IgnoreInfusion=element!="physical";n.SplitDamage=split;});
    if(mult!=null)g.Data(mult,d);
    if(flat!=null)g.Data(flat,d,"flat");
    var launch=Part(g,"skillLaunch",label);
    g.Wire(d,launch,"damage","damage");g.Wire(probe,launch,"probe","probe");
    if(element!="physical"){
      var aura=Part(g,"skillAura","元素附着 1U",n=>{n.Shared=true;n.Value=1;});
      if(icdTag!=null)g.Wire(Part(g,"skillICD","附着冷却",n=>{n.Text="pair";n.IcdTag=icdTag;n.IcdGroup=icdGroup??"Default";}),aura,"icd","setting");
      else if(icd!="none")g.Wire(Part(g,"skillICD","附着冷却",n=>n.HitTag=icd),aura,"icd","setting");
      g.Wire(aura,launch,"aura","aura");
    }
    if(delay>0){
      StrikeNodes.Show(launch,"flight");
      g.Wire(Part(g,"skillFlight","延迟命中",n=>{n.Delay=delay;n.BoundFlight=bind;}),launch,"flight","setting");
    }
    return launch;
 }
 protected static void Bind(J pkg,string key,SkillCanvas g,int length=0,int cd=0,bool elemental=false){
    var a=pkg["actor"];
    if(length>0){
      if(ActorLibrary.OptionalSlots.Contains(key))a["moves"][key]??=ActorLibrary.OptionalMove(key,a["el"].Str());
      var move=a["moves"][key];move["frames"]=length;move["hit"]=0;move["cd"]=cd;move["recovery"]=0;
      move["name"]=g.Doc.Name;move["element"]=elemental||key is "skill" or "burst"?a["el"].Str():"physical";
    }
    GroupInterface.Sync(g.Doc);
    ActorLibrary.Bind(pkg,key,g.Layout());
 }
 protected static async Task<J> Actor(string name,string type,string element,int normals,string asc,int cost,double hp,double atk,double def){
    var pkg=await ActorLibrary.New();
    var a=pkg["actor"];a["name"]=name+" · 改编";a["type"]=type;a["normals"]=normals;a["el"]=element;
    a["stamina"]=20;a["energy"]=cost;a["charges"]=1;a["stars"]=5;a["asc"]=asc;a["growth"]="five";
    a["body"]=type=="CLAYMORE"?"BODY_MALE":"BODY_GIRL";
    a["curve"][0]=new Arr(hp,atk,def,0);
    var promo=new Arr();foreach(var scale in new double[]{0,.8574,1.4666,2.279,2.888,3.497,4.1066})
      promo.Add(new Arr(hp*scale,atk*scale,def*scale));
    a["promotion"]=promo;
    for(int i=4;i<=normals;i++)a["moves"]["attack"+i]=a["moves"]["attack3"].Copy();
    return pkg;
 }
}
