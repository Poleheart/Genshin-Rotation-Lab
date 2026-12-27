namespace Rotation;

sealed partial class AtomicActors {
  // Each timeline event and the motion header have their own data scope. A
  // shared delta within one scope can drive several independent frame inputs.
  sealed class TimingOffsets(SkillCanvas g,StepData data){
    readonly Dictionary<string,BlueprintNode> conditions=[],deltas=[];
    readonly AtomicEffects fields=new(g);
    internal bool PartialCombo;
    BlueprintNode state,hold;
    internal bool Changes(string port)=>data.Shifts?.ContainsKey(port)==true;
    BlueprintNode State(string key){
      if(conditions.TryGetValue(key,out var cached))return cached;
      if(key=="hold")return conditions[key]=g.Op("and",State("skill"),
        hold??=g.Op("gt",g.Query("priorArg","hold","上一动作的长按参数"),g.Const(0)),"长按战技后");
      var menu=fields.StateMenu(key);
      var value=state??=fields.Actor("motionState");
      var test=g.Op("eq",value,menu,menu.Name+"衔接");
      if(key=="walk"&&data.Origin=="dual")test=g.Op("and",test,g.Op("not",Has(g,MarchRush)),"狂飙突进行走后仍有前摇");
      if(PartialCombo&&key=="normal")test=g.Op("and",test,g.Op("gt",g.Query("normalIndex"),g.Const(0)),"非末段普攻");
      return conditions[key]=test;
    }
    BlueprintNode Delta(Dictionary<string,int> shifts){
      string identity=string.Join("/",shifts.Select(k=>k.Key+"="+k.Value));
      if(deltas.TryGetValue(identity,out var previous))return previous;
      var options=new Dictionary<string,int>(shifts);
      bool different=options.GetValueOrDefault("skill")!=options.GetValueOrDefault("hold");
      if(!different)options.Remove("hold");
      var amount=g.Const(0,"不调整");
      foreach(var group in options.Where(x=>x.Key!="hold").GroupBy(e=>e.Value)){
        var test=group.Select(x=>State(x.Key)).Aggregate((left,right)=>g.Op("or",left,right,"同一衔接偏移"));
        amount=g.Choose(test,g.Const(group.Key,"衔接偏移帧"),amount,"按起手前动作取偏移");
      }
      if(different)amount=g.Choose(State("hold"),g.Const(options.GetValueOrDefault("hold"),"长按后偏移"),amount,"区分点按与长按");
      return deltas[identity]=amount;
    }
    internal BlueprintNode Frame(string port,int at)=>
      g.Op("add",g.Const(at,"基础帧数"),Delta(data.Shifts[port]),"本次帧数");
    internal void Connect(string source,BlueprintNode node,string port,int at){
      if(Changes(source))g.Data(Frame(source,at),node,port);
    }
  }
  static void ConnectFrames(SkillCanvas source,BlueprintNode motion,StepData step,bool partial=false){
    var frames=new TimingOffsets(source,step){PartialCombo=partial};
    frames.Connect("length",motion,"length",step.Length);
    frames.Connect("queue",motion,"queue",step.Queue);
    foreach(var (name,frame) in step.Frames)frames.Connect("after_"+name,motion,"after_"+name,frame);
  }
  void ChargeAction(J pkg,StepData step){
    if(id=="wanderer"){SkyCharge(pkg,step);return;}
    if(id=="ifa"){TonicHold(pkg,step);return;}
    if(id=="varka"){MarchCharge(pkg,step);return;}
    if(id=="aratakiitto"){OniCharge(pkg,step);return;}
    if(id=="wriothesley"){WardenCharge(pkg,step);return;}
    if(id=="arlecchino"){MasqueCharge(pkg,step);return;}
    if(id=="hutao"){ButterflyCharge(pkg,step);return;}
    if(id=="varesa"){RushChargeAction(pkg,step);return;}
    if(id=="mavuika"){RideCharge(pkg,step);return;}
    if(id=="noelle"){MaidCharge(pkg,step);return;}
    if(step.Origin=="estimated"||id=="danica"){SpinningCharge(pkg,step);return;}
    var source=new SkillCanvas(Title(0)+" · 重击");
    var motion=id=="skirk"?VoidBladeMotion(source,step,-1):id=="cyno"?PactMotion(source,step,-1):id=="raidenshogun"?ShogunMotion(source,step,"charge"):source.Motion(step.Queue,new(step.Frames),step.Speed);
    motion.Timing.ChargeMode=step.Gate;
    if(id=="nahida")source.Resource(KarmaRequest,999999);
    if(id=="iansan")TrainingMotion(source,motion,step,false);
    if(id=="kachina"){
      source.Resource(DrillRide,1);
      source.Data(source.Choose(Is(source,DrillRide),source.Const(0),source.Const(step.Cost),"搭乘时不消耗体力"),motion,"stamina");
    }
    if(id=="xilonen")source.Data(source.Op("not",CanSkate(source)),motion,"canStart");
    if(id is "mualani" or "kinich")source.Data(source.Op("not",Night(source)),motion,"canStart");
    if(id=="kamisatoayato")source.Data(source.Op("not",Has(source,Kanka)),motion,"canStart");
    if(id=="ningguang")JadeMotion(source,motion,true);
    else ConnectFrames(source,motion,step,id=="klee");
    if(id=="klee"){SparkCharge(source,motion);SparkChainCharge(source,step);}
    if(id=="yanfei")SealCharge(source,motion);
    if(FlameTraveler)source.Resource(FlameC6,1);
    if(IceTraveler)ShardCharge(source,step);
    else if(IsTraveler(id))JourneyCharge(source,step);
    if(id=="mona")AstralInputs(source);
    if(id=="qiqi")HeraldInputs(source);
    if(id=="emilie")AromaVars(source);
    if(id=="xiao")MaskMeleeStart(source);
    if(id=="alhaitham")MirrorInputs(source,true);
    pkg["actor"]["stamina"]=step.Cost;
    if(id=="zhongli")FlagInputs(source,SteleGold);
    if(id=="lisa")source.Resource(ConductCharge,1);
    if(id=="sucrose")source.Resource(BreezeCount,999999);
    if(id=="sangonomiyakokomi")PearlVars(source);
    if(id=="barbara")source.Resource(RingC4,1);
    if(id=="kamisatoayaka"){FrostTargets(source,step);Install(pkg,"charge",source,step);return;}
    for(int i=0;i<step.Hits.Count;i++){
      var h=step.Hits[i];
      string title=h.Polarity!=null?"灵息之刺":step.Hits.Count==1?"重击":"重击 · 第 "+(i+1)+" 击";
      bool timed=h.At!=0||step.Shifts?.ContainsKey("at"+i)==true;
      var g=source.Cue("charge"+i,title,0,false,"charged","重击 · 发射");
      var adjust=new TimingOffsets(g,step){PartialCombo=id=="klee"};
      var head=ActionHit(g,title,h,h.AsNormal?"normal":"charge","重击",adjust,i);
      if(id=="klee"){
        var special=ActionHit(g,"嘭嘭轰击",h,"charge","特殊重击",adjust,i,coefficient:BoomScale(g));
        head=If(g,AllTrue(g,AstralWitch(g),SparkAvailable(g)),"课业 · 持有火花时转为特殊重击",special,head);
      }
      if(id=="luminepyro"){
        var enhanced=ActionHit(g,title,h with{ICD="pair",IcdTag="TravelerEnhancedCA",IcdGroup="Default"},"charge","强化重击",adjust,i);
        head=If(g,g.Op("and",Is(g,FlameC6),Night(g)),"六命独立附着冷却",enhanced,head);
      }
      if(id=="skirk")head=VoidSlash(g,h,i,head);
      if(id=="iansan")head=SwiftFlight(g,head,false);
      if(id=="zibai")head=MoonPhaseCharge(g,h,i,head);
      if(id=="flins")head=LanternCharge(g,h,head);
      if(id=="cyno")head=PactCharge(g,h,head);
      if(id=="raidenshogun")head=ShogunCharge(g,h,head);
      if(id=="emilie")head=AromaMelee(g,head,h,"charge");
      if(IceTraveler)head=ShardMelee(g,head,h,"charge");
      else if(IsTraveler(id))head=JourneyStrike(g,head,h,adjust,i);
      if(id=="lisa")g.Respond(head,"contact",If(g,Is(g,ConductCharge),"诱导余震",Conduct(g)));
      if(id=="ningguang")JadeExtras(g,head,h);
      if(h.Polarity!=null){
        const string interval="灵息之刺触发间隔";
        head=If(g,g.Op("not",Has(g,interval)),"始基力就绪",Steps(g,HaltStatus(g,interval,360),head));
      }
      if(timed){
        var delay=g.Timer(h.At,"出手前摇",head,id is "nicole" or "klee"?"independent":"independentCharacter");
        adjust.Connect("at"+i,delay,"delay",h.At);
      }
    }
    if(id=="keqing")WedgeCharge(source);
    Install(pkg,"charge",source,step);
  }
}
