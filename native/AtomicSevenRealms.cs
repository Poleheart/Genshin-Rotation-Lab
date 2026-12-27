namespace Rotation;

sealed partial class AtomicActors {
  const string Pirouette="翩转",LotusStep="七域舞步 · 已完成步数",LunarPrayer="祷月",TranquilRing="净天水环",
    LotusFollow="本步属于翩转",LotusEnd="完成第三段舞步次数",LotusOne="却月的轻舞",LotusFour="挽漪的节音",LotusPower="挽漪的节音 · 爆发强化";
  static BlueprintNode HasDance(SkillCanvas g)=>g.Op("or",Has(g,Pirouette),Has(g,LunarPrayer),"翩转或祷月状态");
  static void LotusTiming(SkillCanvas g,BlueprintNode motion,int index,StepData normal=null){
    bool sword=normal!=null;
    FlagInputs(g,LotusOne,LotusFour);g.Resource(LotusStep,2);g.Resource(LotusEnd,99999);
    g.Resource(LotusFollow,1,0,false,true);
    var dancing=sword?HasDance(g):Has(g,Pirouette);
    if(sword){
      // The dance has its own three-step counter. Ordinary attacks resume
      // from the unmodified normal combo when Lunar Prayer wears off.
      g.Data(g.Choose(dancing,g.Const(index+1),g.Const(0)),motion,"nextNormal");
    }else{
      g.Data(dancing,motion,"followup");g.Data(dancing,motion,"keepCooldown");
    }
    var forms=sword?new TimingForm[]{Sword(20,14,18),Sword(23,12,23),Sword(60,35,55)}:
      [new(33,26,new(){["attack"]=27,["skill"]=27,["dash"]=26,["jump"]=27,["swap"]=31}),
       new(62,32,new(){["attack"]=40,["skill"]=32,["burst"]=40,["dash"]=36,["jump"]=37}),
       new(63,57,new(){["dash"]=57,["jump"]=57,["swap"]=61})];
    static TimingForm Sword(int length,int mark,int next)=>new(length,mark,new(){
      ["aim"]=mark,["attack"]=next,["skill"]=mark,["burst"]=mark,["dash"]=mark,["jump"]=mark,["swap"]=mark});
    var first=g.Op("eq",g.Get(LotusStep),g.Const(0));
    var second=g.Op("eq",g.Get(LotusStep),g.Const(1));
    var values=new Dictionary<(int,int,int,int),BlueprintNode>();
    void Frame(string key,int basis,Func<TimingForm,int> read){
      var f=(basis,read(forms[0]),read(forms[1]),read(forms[2]));
      if(!values.TryGetValue(f,out var value)){
        var step=g.Choose(first,g.Const(f.Item2),g.Choose(second,g.Const(f.Item3),g.Const(f.Item4)),"按舞步段数选取帧数");
        values[f]=value=g.Choose(dancing,step,g.Const(basis),"舞步或常态");
      }
      g.Data(value,motion,key);
    }
    int length=normal?.Length??22;
    Frame("length",length,f=>f.Length);Frame("queue",normal?.Queue??17,f=>f.Queue);
    foreach(var key in forms.SelectMany(f=>f.After.Keys))motion.Timing.Cancel.TryAdd(key,length);
    foreach(var (key,f) in motion.Timing.Cancel)Frame("after_"+key,f,t=>t.After.GetValueOrDefault(key,t.Length));
  }
  void Haftkarsvar(SkillCanvas root,BlueprintNode motion,CastData p){
    LotusTiming(root,motion,0);
    var g=root.Cue("start","翩转与旋舞步",0,false,"dance","旋舞步");
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","起舞");
    DrawParticles(g,hit,"hydro",1,.5,6);
    LotusDance(g,Steps(g,g.Set(LotusStep,0),HaltStatus(g,Pirouette,600),hit),false);
    root.Chain(root.Entry("退场解除翩转与祷月","swap"),Status(root,Pirouette,0),Status(root,LunarPrayer,0),root.Set(LotusStep,0));
    root.Observe(LotusStep,root.Choose(HasDance(root),root.Get(LotusStep),root.Const(0)));
    foreach(string key in new[]{Pirouette,LunarPrayer,TranquilRing})root.Observe(key+"剩余帧",root.Query("status",key,key+"剩余帧"));
  }
  void LotusDance(SkillCanvas g,BlueprintNode basic,bool sword){
    var active=sword?HasDance(g):Has(g,Pirouette);
    var mode=g.Write(LotusFollow,g.Choose(Has(g,Pirouette),g.Const(1),g.Const(0)));
    var last=LotusStepHit(g,sword,2);
    var close=Steps(g,g.Set(LotusStep,0),If(g,Is(g,LotusFollow),"翩转的第三步",
      g.Timer(sword?30:40,"完成舞步",LotusFinish(g,sword),"independentCharacter")));
    var third=Steps(g,last,close);
    var first=Steps(g,LotusStepHit(g,sword,0),g.Set(LotusStep,1));
    var second=Steps(g,LotusStepHit(g,sword,1),g.Set(LotusStep,2));
    var act=If(g,g.Op("eq",g.Get(LotusStep),g.Const(0)),"第一步",first,
      If(g,g.Op("eq",g.Get(LotusStep),g.Const(1)),"第二步或第三步",second,third));
    If(g,active,sword?"剑舞步或普通攻击":"旋舞步或起舞",Steps(g,mode,act),basic);
  }
  BlueprintNode LotusFinish(SkillCanvas g,bool sword){
    BlueprintNode end;
    if(sword)end=HaltStatus(g,LunarPrayer,480);
    else{
      var aura=HaltStatus(g,TranquilRing,720);
      g.Data(g.Choose(Is(g,LotusOne),g.Const(1080),g.Const(720),"一命延长六秒"),aura,"duration");
      var h=Spell(1,0,"hydro",2.5,1,0,icd:"pair",kind:"none") with{
        IcdTag="NilouTranquilityAura",IcdGroup="Nilou",Rate=[]};
      BlueprintNode Apply()=>ActionHit(g,TranquilRing,h,"untyped","水元素附着",rate:g.Const(0),skipStats:true);
      var stop=End(g,TranquilRing);
      var pulse=If(g,Has(g,TranquilRing),"净天水环仍在",Apply(),stop);
      var cycle=Slot(g,TranquilRing,PulseTask(g,"每半秒施加水元素",30,30,36000,pulse,true));
      end=Steps(g,aura,Apply(),cycle);
    }
    return Steps(g,g.Add(LotusEnd,1),Status(g,Pirouette,0),end);
  }
  BlueprintNode LotusStepHit(SkillCanvas g,bool sword,int i){
    int mark=(sword?new[]{14,12,35}:new[]{21,29,43})[i],row=(sword?3:0)+i;
    string title=i==2?sword?"水月":"水轮":(sword?"剑舞步":"旋舞步")+" · 第 "+(i+1)+" 段";
    var h=Spell(1,row,"hydro",sword?new[]{1.75,1.8,2}[i]:2.7,mark,0,snapshot:mark,
      kind:sword&&i==2?"pierce":"none",center:sword&&i==2?"primary":"owner",icd:"pair") with{
      Scaling="hp",IcdTag="ElementalArt",IcdGroup="Default",
      X=!sword&&i==2?.2:0,Y=(sword?new[]{0,.5,0}:new[]{.3,.6,-2})[i]};
    if(sword?i==0:i==2)h=h with{Shape="box",Length=sword?2.2:5.2};
    var snap=sword&&i==2?g.Op("add",g.Const(mark),Param(g,"travel","水月飞行帧","祷月或翩转的第三段剑舞步额外飞行时间")):null;
    var hit=ActionHit(g,title,h,"skill",title,snapshotFrames:snap,rate:TalentBy(g,1,row,"舞步生命值倍率"),keepCallbacks:true);
    if(sword&&i==2)g.Respond(hit,"before",If(g,Is(g,LotusOne),"一命 · 水月伤害提高",
      g.Cmd("skillHitStat","水月伤害提升",fallback:.65,configure:n=>n.Stat="dmg%")));
    var particle=g.Cmd("skillParticle","舞步产生水元素微粒","翩转产球",1,configure:n=>{n.Element="hydro";n.ICD=6;n.Hitlag=true;});
    var result=particle;
    if(i==2){
      var refund=Steps(g,g.Cmd("skillEnergy","回复元素能量",LotusFour,15),HaltStatus(g,LotusPower,480));
      result=Seq(g,If(g,Is(g,LotusFour),"四命 · 第三步命中",refund),particle);
    }
    FirstResponse(g,hit,If(g,Is(g,LotusFollow),"翩转期间出手",result));
    return hit;
  }
}
