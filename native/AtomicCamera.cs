namespace Rotation;

sealed partial class AtomicActors {
  const string CamPress="瞬时剪影",CamHold="聚焦印象",CamA1="冲击力瞬间",CamC1="以核实为约束",CamC2="以求真为职守",
    CamBoost="取景命中敌人数",CamC4="以督促为责任",CamC6="以有趣相关为要义",CamCount="本轮爆发回能次数";
  const string CamOwnHeal="临事场域与协同拍摄正在治疗";
  // A weapon can also heal under this actor's name. Only the two camera
  // attacks start verification. The extra healing does not re-trigger it.
  static BlueprintNode CameraCare(SkillCanvas g,BlueprintNode heal)=>
    Seq(g,Steps(g,g.Set(CamOwnHeal,1),heal),g.Set(CamOwnHeal,0),"仅本次拍摄的治疗触发核实");
  void CameraTraits(J pkg){
    TraitSwitch(pkg,"c2",CamC2,CamC2);TraitSwitch(pkg,"c4",CamC4,CamC4);
    var g=new SkillCanvas(CamA1);g.Resource(CamA1,4);
    var ev=Watch(g,"exit","敌人退场");
    var reset=g.Timer(720,"首次触发十二秒后清零",g.Set(CamA1,0),"independentCharacter");
    g.Chain(ev,g.Test(TargetMark(g,CamHold,"target"),"敌人带有聚焦印象"),
      g.Test(g.Op("lt",g.Get(CamA1),g.Const(4)),"每轮至多四次"),
      Seq(g,If(g,g.Op("not",Is(g,CamA1)),"开始计时",reset),Steps(g,g.Add(CamA1,1),g.Cmd("skillReduce","战技冷却缩短两秒","skill",120))));
    g.Observe("冲击力瞬间 · 已触发次数",g.Get(CamA1));
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas(CamC1);g.Resource(CamOwnHeal,1);
    var heal=Watch(g,"heal","临事场域镜头提供治疗");
    BlueprintNode RepeatHeal(){
      var h=Healing(g,"核实 · 追加治疗",Scale(g,g.Query("atk"),.8),"self",Given(g));Target(g,h,"target");return h;
    }
    var cycle=g.N("skillCycle","每两秒再次治疗原接受者",n=>{n.Delay=120;n.Num=120;n.Max=36000;n.Duration=0;n.Text="replace";n.ParallelCycle=true;});
    Slot(g,CamC1,cycle);Target(g,cycle,"target","clock");
    var marked=MarkOf(g,heal,CamC1,false,"target");
    g.Wire(cycle,If(g,marked,"核实仍在持续",RepeatHeal(),End(g,CamC1)),"in","pulse");
    g.Chain(heal,g.Test(g.Op("and",OwnSource(g,heal),Is(g,CamOwnHeal))),g.Test(g.Op("not",marked),"每名角色独立核实"),
      MemberMark(g,CamC1,360,"target"),RepeatHeal(),cycle);
    AddTalent(pkg,"c1",g);
    g=new SkillCanvas(CamC6);g.Resource(CamOwnHeal,1);
    var hit=Watch(g,"damage","场上角色普攻、重击命中");
    var follow=Spell(1,0,"cryo",3.5,0,0,center:"origin",kind:"none") with{Factor=.02,Defense=true,Deployable=true};
    var shot=ActionHit(g,"温亨廷先生 · 协同拍摄",follow,"burst","协同拍摄",rate:g.Const(1.8));
    var set=WithinRange(g,"active","命中位置附近的场上角色",5,"origin");set.Overlap=true;
    var nearby=g.Op("gt",NumberOf(g,set,"范围内角色"),g.Const(0));
    var restore=Healing(g,"协同拍摄治疗",Scale(g,g.Query("atk"),.42),"active",Given(g));
    var work=Steps(g,shot,If(g,nearby,"处于协同拍摄治疗范围",CameraCare(g,restore)));
    var gate=AllTrue(g,Property(g,hit,"isActive","source"),TypeIs(g,"normal","charge"),TargetMark(g,CamHold,"target"),g.Op("not",InTime(g,CamC6)));
    var followUp=g.Timer(14,"命中十四帧后在原落点跟拍",work,"independent");
    Target(g,followUp,"target","landing");
    g.Chain(hit,g.Test(gate,"前台角色命中聚焦印象目标"),HaltStatus(g,CamC6,360),followUp);
    g.Observe("协同拍摄 · 冷却帧",g.Op("max",g.Const(0),g.Query("status",CamC6)));
    AddTalent(pkg,"c6",g);
  }
  static (BlueprintNode aimed,BlueprintNode focus,BlueprintNode landing) CameraTiming(SkillCanvas g){
    var hold=g.Op("min",g.Const(809),g.Op("max",g.Const(0),Param(g,"hold","最大画幅瞄准","0 点按，1 至 809 达到最大画幅。1 为最快完成取景。")));
    var early=g.Op("min",g.Const(80),g.Op("max",g.Const(0),Param(g,"short_hold","提前松开","1 至 80 额外取景帧，适用长按拍照倍率、瞬时剪影与 12 秒冷却，优先于 hold。")));
    var focus=AllTrue(g,g.Op("gt",hold,g.Const(0)),g.Op("eq",early,g.Const(0)));
    var aimed=g.Op("or",focus,g.Op("gt",early,g.Const(0)));
    var landing=g.Choose(focus,g.Op("add",hold,g.Const(111)),g.Op("add",early,g.Const(31)),"拍照命中帧");
    return (aimed,focus,landing);
  }
  void CameraSkill(SkillCanvas root,BlueprintNode m,CastData p){
    root.Resource(CamC2,1);root.Resource(CamBoost,3,0,false,true);
    var (held,focus,landing)=CameraTiming(root);
    void Pair(string key,int press,int hold)=>root.Data(root.Choose(held,root.Op("add",landing,root.Const(hold-111)),root.Const(press)),m,key);
    Pair("length",49,137);Pair("queue",41,130);
    root.Data(root.Choose(focus,root.Const(1080),root.Const(720)),m,"cooldown");
    root.Data(root.Op("subtract",landing,root.Const(2)),m,"cooldownDelay");
    foreach(string a in new[]{"attack","charge","skill","burst","walk","swap","dash","jump"}){
      m.Timing.Cancel.TryAdd(a,p.Length);
      Pair("after_"+a,p.Frames.GetValueOrDefault(a,49),a switch{"attack" or "charge"=>132,"skill" or "burst"=>130,"walk"=>136,"swap"=>134,_=>137});
    }
    var g=root.Cue("frame","取景 · 点按或者持续构图",0,false,"photo","取景");
    // Press and hold refresh the same C2 contribution. Its count belongs to
    // the shot that last connected, even while a new shot is being framed.
    var bonus=GiveStat(g,CamC2,"atk%",Scale(g,g.Get(CamBoost),.1),720);
    var mode=CameraTiming(g);
    BlueprintNode Frame(bool hold,bool early=false){
      string key=hold?CamHold:CamPress;
      var h=p.Hits[0];
      var shot=hold||early?ActionHit(g,early?"提前松开 · 瞬时剪影":"最大画幅 · 聚焦印象",h with{X=1.3,Width=4.5,Length=30},"skill","长按",rate:TalentBy(g,1,3,"长按伤害倍率"),
        flightFrames:mode.landing,targetLimit:5):ActionHit(g,"点按 · 瞬间构图",h,"skill","点按");
      FirstResponse(g,shot,g.Cmd("skillParticle","拍照命中时仅产球一次","战技产球",hold?5:3,configure:n=>n.Element="cryo"));
      var data=Spell(1,hold?2:0,"cryo",100,0,0,kind:"none",center:"current",icd:"pair") with{IcdTag="CharlotteMark",IcdGroup="CharlotteMark"};
      var tick=ActionHit(g,key,data,"skill",key,candidates:Members(g,"current"));
      var loop=g.N("skillCycle",key+" · 每 90 帧伤害",n=>{n.Delay=0;n.Num=90;n.Max=36000;n.Duration=0;n.Text="replace";});
      var slot=g.N("skillSlot","每个敌人独立记录",n=>{n.Key="取景标记";n.PerObject=true;});
      // Only the first wait follows enemy hitlag. Later ticks use the world clock.
      g.Wire(slot,loop,"slot","slot");
      var stop=g.N("skillDismiss","标记消失时停止伤害");g.Wire(slot,stop,"slot","slot");
      g.Wire(loop,If(g,TargetMark(g,key),"标记仍有效",tick,stop),"in","pulse");
      var read=Part(g,"skillHitRead","本次目标序号");g.Wire(shot,read,"ref","hit");
      var firstFive=g.N("le","最多标记五名敌人");g.Wire(read,firstFive,"a","ordinal");g.Data(g.Const(5),firstFive,"b");
      var mark=Steps(g,MarkFor(g,hold?CamPress:CamHold,0),MarkFor(g,key,hold?774:408),g.Timer(90,"首次伤害跟随敌人停顿",loop,"independentEnemy"));
      g.Respond(shot,"contact",If(g,firstFive,"标记敌人",mark));
      var ready=g.Op("and",Is(g,CamC2),g.Op("lt",g.Get(CamBoost),g.Const(3)));
      g.Respond(shot,"contact",If(g,ready,"命中至多三名敌人时提高攻击力",Steps(g,g.Add(CamBoost,1),bonus)));
      return shot;
    }
    If(g,mode.aimed,"长按取景",If(g,mode.focus,"已达最大画幅",Frame(true),Frame(false,true)),Frame(false));
  }
  void CameraBurst(SkillCanvas root,CastData p){
    const string initial="临事场域 · 全队治疗量",dot="临事场域 · 持续治疗量",bonus="临事场域 · 治疗加成";
    root.Resource(CamOwnHeal,1);root.Resource(CamC4,1);root.Resource(CamCount,5);
    foreach(string k in new[]{initial,dot,bonus})root.Resource(k,1000000).Real=true;
    var g=root.Cue("flash","临事场域 · 施放时记录伤害与治疗",0,false,"camera","定格");
    BlueprintNode Amount(int index)=>g.Op("add",g.Op("multiply",g.Query("atk"),TalentBy(g,2,index,"治疗攻击力倍率")),TalentBy(g,2,index+1,"固定治疗量"));
    var snap=Part(g,"skillCaptureStats","施放时的快照");
    const string field="临事场域";
    var anchor=Slot(g,field,g.N("skillHost","记录施放时前方 4.5 米的取景中心",n=>{n.Duration=250;n.Text="replace";n.SpawnY=4.5;}));
    var shots=new List<BlueprintNode>{anchor,g.Write(initial,Amount(0)),g.Write(dot,Amount(2)),g.Write(bonus,Given(g)),snap};
    var check=g.Group("enhance","四命 · 命中取景标记");
    var active=AllTrue(check,Is(check,CamC4),check.Op("or",TargetMark(check,CamPress),TargetMark(check,CamHold)));
    var reset=check.Timer(1200,"首次触发二十秒后重置",check.Set(CamCount,0),"independent");
    var start=If(check,check.Op("not",Is(check,CamCount)),"开始计时",reset);
    var more=check.Cmd("skillHitStat","命中标记目标增伤",fallback:.1,configure:n=>n.Stat="dmg%");
    var free=check.Op("lt",check.Get(CamCount),check.Const(5));
    check.Chain(check.Test(active,"命中带有印记的敌人"),more,check.Test(free,"四命 · 每二十秒至多回能五次"),
      Seq(check,start,Steps(check,check.Cmd("skillEnergy","恢复能量",CamC4,2),check.Add(CamCount,1))));
    root.Observe("以督促为责任 · 已恢复次数",root.Get(CamCount));
    var set=NearbyMembers(g,field,7,"active");set.Overlap=true;
    var nearby=g.Op("gt",NumberOf(g,set,"范围内角色数量"),g.Const(0));
    for(int i=0;i<p.Hits.Count;i++){
      var h=p.Hits[i];
      var hit=ActionHit(g,i==0?Title(2):"温亨廷先生 · "+i,h with{At=0,Delay=i==0?h.Delay:h.At},"burst","临事场域",stored:i==0?null:snap);
      g.Respond(hit,"before",g.Invoke("enhance"));
      if(i==0){
        shots.Add(hit);
        shots.Add(g.Timer(h.Delay,"立即治疗全队",CameraCare(g,Healing(g,"定格治疗",g.Get(initial),"team",g.Get(bonus))),"independent"));
      }else{
        var heal=Healing(g,"临事场域治疗",g.Get(dot),"active",g.Get(bonus));
        shots.Add(hit);
        var pulse=If(g,nearby,"场上角色位于临事场域",CameraCare(g,heal));
        shots.Add(g.Timer(h.At,"第 "+i+" 次拍摄与治疗",pulse,"independent"));
      }
    }
    g.Chain([..shots]);
  }
}
