namespace Rotation;

// Small, editable proofs for 05A. Full kits live in the later milestones.
// No name, element or template identifier is interpreted by the simulator.
static partial class ObjectExamples {
  static BlueprintDoc Doc(string name)=>new(){Name=name,Id=Blueprint.NewObjectId(),Kind="skill",Ability=new()};
  static BlueprintNode Add(BlueprintDoc d,string id,string type,string name,int x,int y){
    var n=new BlueprintNode{Id=id,Type=type,Name=name,X=x,Y=y};SkillImpact.Init(n);d.Nodes.Add(n);return n;
  }
  static void Wire(BlueprintDoc d,string a,string port,string z,string input="in")=>BuffClosure.Link(d,a,port,z,input);
  static void ObjectSlot(BlueprintDoc d,string id,string key,string label,int x,int y,params string[] targets){
    Add(d,id,"skillSlot",label,x,y).Key=key;
    foreach(var target in targets)Wire(d,id,"slot",target,"slot");
  }
  static void Strike(BlueprintDoc d,string from,string socket,string title,string el,string tag,int x,int y){
    Add(d,"area","skillRange","半径 8 米",x,y+175);
    Add(d,"probe","skillProbe","范围内目标",x+320,y+175);
    var damage=Add(d,"damage","skillDamage",title,x+320,y+335);
    damage.Text=title;damage.HitTag=tag;damage.Element=el;damage.Value=1;
    var amount=Add(d,"mult","input","攻击力倍率",x,y+335);
    amount.Value=100;amount.Unit="percent";
    var launch=Add(d,"launch","skillLaunch","提交"+(el=="hydro"?"水元素":el=="cryo"?"冰元素":"火元素")+"伤害",x+640,y);
    launch.Launch.ICD=tag;
    Wire(d,from,socket,"launch");Wire(d,"area","area","probe","area");
    Wire(d,"mult","value","damage","value");Wire(d,"probe","probe","launch","probe");Wire(d,"damage","damage","launch","damage");
  }
  internal static BlueprintDoc Summon(){
    var d=Doc("05A · 召唤物周期与存续");
    var entry=Add(d,"entry","skillEntry","战技起手",10,10);entry.Event="begin";
    var spawn=Add(d,"create","skillSpawn","潮汐使者",335,10);
    spawn.Duration=105;spawn.Delay=15;spawn.Num=30;
    ObjectSlot(d,"slot","tide","使者的槽位",10,147,"create","read");
    Wire(d,"entry","then","create");
    foreach(var (id,label,value,y) in new[]{("duration","存续时间",105,300),("first","首次触发",15,450),("interval","周期",30,600)}){
      var n=Add(d,id,"input",label+"（帧）",10,y);n.Value=value;Wire(d,id,"value","create",id);
    }
    Add(d,"read","skillObject","使者状态",335,352);
    Add(d,"left","skillReadout","使者剩余帧",665,565);
    Add(d,"ticks","skillReadout","使者触发次数",665,705);
    Wire(d,"read","remaining","left","value");Wire(d,"read","ticks","ticks","value");
    Strike(d,"create","pulse","潮汐脉冲","hydro","skill",655,12);
    return d;
  }
  internal static BlueprintDoc Realm(bool dragon){
    var title=dragon?"遗世冥域":"时墟铁墓";var cost=dragon?10000:12;
    var d=Doc("05A · "+title+" · 互斥验证");
    var v=Add(d,"meter","skillVar",dragon?"新蕊":"火种",10,10);
    v.Shared=true;v.Key=v.Name;v.Value=v.Max=dragon?10000:15;
    var r=Add(d,"realm","skillRealm",title,330,10);r.Num=cost;r.Stack=v.Key;r.Duration=dragon?540:720;
    ObjectSlot(d,"field","realm","境界槽",10,dragon?285:155,"realm","info");
    Add(d,"info","skillObject","境界状态",330,dragon?505:192);
    Add(d,"left","skillReadout",title+"剩余帧",650,dragon?703:497);Wire(d,"info","remaining","left","value");
    if(dragon){
      var s=Add(d,"dragon","skillSpawn","死龙 · 周期验证",658,10);
      s.Duration=540;s.Delay=0;s.Num=180;
      ObjectSlot(d,"pet","dragon","死龙槽",330,182,"dragon","stop");
      Wire(d,"realm","begin","dragon");
      Add(d,"stop","skillDismiss","随境界收回",658,247);
      Wire(d,"realm","end","stop");
      Add(d,"release","skillDismiss","随死龙结束",978,485);
      Wire(d,"field","slot","release","slot");Wire(d,"dragon","end","release");
      Strike(d,"dragon","pulse","死龙 · 测试吐息","cryo","burst",975,10);
    }else Strike(d,"realm","begin","时墟铁墓 · 测试命中","pyro","burst",660,10);
    return d;
  }
  internal static BlueprintDoc Extra(string slot,bool renew){
    var d=Doc("05A · "+(renew?"刷新存续":"主动结束"));
    Add(d,"begin","skillEntry","动作起手",10,10).Event="begin";
    var op=Add(d,"change",renew?"skillRenew":"skillDismiss",renew?"刷新为 90 帧":"提前结束",335,10);
    op.Duration=90;
    ObjectSlot(d,"slot",slot,"本角色 · "+slot,10,160,"change");
    Wire(d,"begin","then","change");return d;
  }
  internal static async Task<J> Actor(string mode){
    var pkg=await ActorLibrary.New();
    var a=pkg["actor"];var moves=a["moves"];bool summon=mode=="summon",dragon=mode=="dragon";
    a["name"]=summon?"潮汐使者 · 召唤验证":dragon?"遐蝶 · 境界验证":"白厄 · 境界验证";
    var el=summon?"hydro":dragon?"cryo":"pyro";
    a["el"]=el;a["type"]=summon||dragon?"CATALYST":"CLAYMORE";
    foreach(var (k,m) in moves.Pairs())m["element"]=k=="burst"||k=="skill"||dragon?el:"physical";
    if(summon){
      moves["skill"]["name"]="潮汐使者";moves["skill"]["cd"]=120;
      moves["charge"]["name"]="续时";moves["burst"]["name"]="召回";
      ActorLibrary.Bind(pkg,"skill",Summon());
      ActorLibrary.Bind(pkg,"charge",Extra("tide",true));
      ActorLibrary.Bind(pkg,"burst",Extra("tide",false));
    }else{
      moves["burst"]["name"]=dragon?"遗世冥域":"时墟铁墓";
      moves["charge"]["name"]=dragon?"收回死龙":"提前收尾";
      ActorLibrary.Bind(pkg,"burst",Realm(dragon));
      ActorLibrary.Bind(pkg,"charge",Extra(dragon?"dragon":"realm",false));
    }
    return pkg;
  }
}
