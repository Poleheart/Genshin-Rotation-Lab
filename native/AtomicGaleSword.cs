namespace Rotation;

sealed partial class AtomicActors {
  BlueprintNode MarchEdge(SkillCanvas g,HitData basis,int row,int i,bool charge,bool special,BlueprintNode at){
    var kind=charge?"charge":"normal";
    var category=special?"苍噬":charge?"狂飙突进 · 重击":"狂飙突进 · 普通攻击";
    BlueprintNode Blow(bool converted){
      var id=charge?"VarkaExtraAttack":"VarkaNormalAttack";
      var data=basis with{Element=converted?i==1?"anemo":"pyro":"physical",NoInfusion=converted,
        ICD=converted?"pair":kind,IcdTag=converted?id+(i==1?"Wind":"Elem"):null,IcdGroup=converted?"Default":null};
      var hit=ActionHit(g,category,data,kind,category,rate:MarchRate(g,row,special),snapshotFrames:at,
        elementChoice:i==0&&converted?g.Get(MarchChoice):null,keepCallbacks:!charge);
      if(!charge){
        var p=new AtomicEffects(g);
        var magic=AllTrue(g,p.Actor("hexerei"),g.Op("ge",p.Team("sum","hexerei","魔导角色数"),g.Const(2)));
        var reduce=g.Cmd("skillReduce","缩短独立战技冷却","special_skill",value:g.Choose(magic,g.Const(60),g.Const(30),"魔导秘仪"));
        var pass=AllTrue(g,Has(g,MarchRush),g.Op("lt",g.Get(MarchHit),g.Const(15)));
        FirstResponse(g,hit,Steps(g,g.Test(pass,"每轮至多十五击"),g.Add(MarchHit,1),reduce));
      }
      return hit;
    }
    return i==1||special?Blow(true):If(g,MarchConverted(g),"队伍提供转化元素",Blow(true),Blow(false));
  }
  static BlueprintNode MarchWindup(SkillCanvas g){
    var f=new AtomicEffects(g);var state=f.Actor("motionState");
    BlueprintNode Was(string key)=>g.Op("eq",state,f.StateMenu(key));
    var delayed=new[]{"idle","swap","jump","dash"}.Select(Was).Aggregate((a,b)=>g.Op("or",a,b));
    var walk=g.Op("and",Was("walk"),Has(g,MarchRush),"狂飙突进行走后仍有前摇");
    return g.Choose(g.Op("or",delayed,walk),g.Const(5),g.Const(0),"双剑普通攻击前摇");
  }
  void MarchNormal(SkillCanvas root,HitData h,int i,int j,string title){
    var g=root.Cue("wind"+j,title,0,false,"hits","普通攻击");
    int row=i==0?0:2*i+j-1,hand=(j+(i is 1 or 2?1:0))%2;
    var at=g.Op("add",g.Const(h.At-(i==0?5:0)),MarchWindup(g),"本次普攻出手帧");
    var basic=ActionHit(g,title,h,"normal","普通攻击");
    var alt=MarchEdge(g,h,row,hand,false,false,at);
    var pending=g.Timer(h.At,"普通攻击出手",basic,"independentCharacter");
    g.Data(at,pending,"delay");
    If(g,Has(g,MarchRush),"狂飙突进 · 双剑",alt,pending);
  }
  static BlueprintNode AzureReady(SkillCanvas g)=>AllTrue(g,MarchForm(g),g.Op("or",Has(g,MarchFreeCharge),
    g.Op("gt",g.Query("specialCharges"),g.Const(0),"独立战技次数足够")));
  static BlueprintNode MarchLead(SkillCanvas g){
    var p=new AtomicEffects(g);var state=p.Actor("motionState");
    var fast=g.Op("or",g.Op("eq",state,p.StateMenu("normal")),g.Op("eq",state,p.StateMenu("charge")));
    return g.Choose(fast,g.Const(0),g.Const(14),"普攻或重击衔接省去前摇");
  }
  BlueprintNode AzureAttack(SkillCanvas g){
    var p=additions.Value[id]["charge"];
    BlueprintNode Enhanced(int i){
      int f=i<2?40:60;
      var data=p.Hits[i%2] with{Width=3,Poise=i%2==0?39:21,Snapshot=f,Delay=f};
      return MarchEdge(g,data,13+i,i%2,true,true,null);
    }
    return Steps(g,Enhanced(0),Enhanced(1),Enhanced(2),Enhanced(3),MarchAfter(g,true));
  }
  void MarchCharge(J pkg,StepData p){
    var root=new SkillCanvas("西风剑术 · 重击");MarchValues(root);
    pkg["actor"]["stamina"]=p.Cost;
    var ready=AzureReady(root);var lead=MarchLead(root);
    var basic=new Dictionary<string,int>(){["attack"]=58,["burst"]=58,["skill"]=59,["dash"]=41,["jump"]=41,["swap"]=49,["walk"]=49,["charge"]=67};
    var alt=new Dictionary<string,int>(){["attack"]=64,["burst"]=65,["skill"]=66,["dash"]=60,["jump"]=60,["swap"]=60,["charge"]=74};
    var m=root.Motion(41,basic);m.Timing.ChargeMode=p.Gate;
    root.Data(root.Choose(ready,root.Const(0),root.Const(50)),m,"stamina");
    void Change(string port,int a,int b)=>root.Data(root.Op("add",lead,root.Choose(ready,root.Const(b),root.Const(a))),m,port);
    Change("length",67,75);Change("queue",41,60);
    foreach(var (k,v) in basic)Change("after_"+k,v,alt.GetValueOrDefault(k,75));
    var g=root.Cue("pair","选择普通重击、双剑或强化重击",0,false,"hits","重击");
    // 14 帧仅计入动作长度、排队和衔接。出伤与快照自起手计时。
    BlueprintNode Normal(int i)=>ActionHit(g,"重击 · 第 "+(i+1)+" 击",p.Hits[i],"charge","普通重击");
    BlueprintNode Base(int i)=>MarchEdge(g,p.Hits[i],9+i,i,true,false,null);
    var regular=If(g,Has(g,MarchRush),"狂飙突进",Seq(g,Base(0),Base(1)),Steps(g,Normal(0),Normal(1)));
    If(g,AzureReady(g),"强化重击可用",AzureAttack(g),regular);
    Install(pkg,"charge",root,p);
  }
}
