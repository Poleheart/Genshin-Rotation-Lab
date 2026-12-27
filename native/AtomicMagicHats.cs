namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode ReadHat(SkillCanvas g,string key)=>Slot(g,key,g.N("skillSummonRead","读取"+key));
  static BlueprintNode HatFlag(SkillCanvas g,BlueprintNode source,string property,string name){
    var n=g.N("not",name);g.Wire(source,n,"a",property);return n;
  }
  static BlueprintNode FirstHat(SkillCanvas g,bool create,string one=HatOne,string two=HatTwo,string unlocked=HatC1){
    var first=ReadHat(g,one);var second=ReadHat(g,two);
    var empty=HatFlag(g,first,"alive","甲槽空闲");
    var secondEmpty=HatFlag(g,second,"alive","乙槽空闲");
    var earlier=g.N("lt","甲先生成");
    g.Wire(first,earlier,"a","id");g.Wire(second,earlier,"b","id");
    var firstFull=g.Op("not",empty);
    if(!create)return g.Op("and",firstFull,g.Op("or",secondEmpty,earlier),"选取先生成的一只");
    var prefer=g.Op("and",g.Op("not",secondEmpty),earlier,"两槽均有时替换最早实例");
    return g.Op("or",g.Op("not",Is(g,unlocked)),g.Op("or",empty,prefer),"判定是否解锁乙槽");
  }
  static BlueprintNode HatDelay(SkillCanvas g,string arg,int defaultFrames,string title){
    var specified=g.Op("gt",g.Query("hasStartArg",arg),g.Const(0));
    return g.Choose(specified,g.Query("startArg",arg,title),g.Const(defaultFrames),title+"或默认值");
  }
  static BlueprintNode HatDamage(SkillCanvas g,string slot,int duration){
    var amount=g.Op("min",g.Const(1000000000),g.Query("startArg","hat_dmg","单次承受的伤害"));
    var age=g.Op("max",g.Const(1),HatDelay(g,"hat_frame",60,"受击帧"));
    var choice=g.Op("min",g.Const(2),g.Op("max",g.Const(0),g.Query("startArg","hat_slot","受击槽位")));
    var applies=g.Op("or",g.Op("eq",choice,g.Const(0)),g.Op("eq",choice,g.Const(slot==HatOne?1:2)),"全部或指定槽位");
    var scheduled=g.Op("and",g.Op("gt",amount,g.Const(0)),g.Op("lt",age,g.Const(duration)),"存续期间受到伤害");
    var spend=Slot(g,slot,g.Cmd("skillVitality","猫猫帽受击 · 扣除耐久",value:Scale(g,amount,-1)));
    var timer=g.Timer(60,"随当前猫猫帽退场取消",spend,"cast");g.Data(age,timer,"delay");
    return If(g,g.Op("and",applies,scheduled),"安排猫猫帽受击",timer);
  }
  void HatSpawn(SkillCanvas root,bool burst){
    var g=root.Group("hat","登记怪笑猫猫帽 · 优先使用空槽");
    BlueprintNode Create(string slot,string key){
      var part=root.Group(key,"创建与退场 · "+slot);
      int duration=burst?245:238;
      var host=Slot(part,slot,part.N("skillHost",slot,n=>{n.Duration=duration;n.Text="replace";}));
      var hpRate=Ratio(part,0,2,"怪笑猫猫帽继承生命值");
      part.Data(part.Query("rankAttack"),hpRate,"level");
      var hp=part.Op("multiply",part.Query("hp"),hpRate,"生成时耐久");
      part.Data(hp,host,"maxHP");part.Data(hp,host,"hp");
      if(!burst)part.Data(part.Get(Paid),host,"payload");
      var snapshot=Part(part,"skillCaptureStats","生成时保存角色面板");
      var save=Slot(part,slot,part.N("skillStorePanel","将面板保存到本次实例"));
      part.Wire(host,snapshot,"in","created");
      part.Wire(snapshot,save);part.Wire(snapshot,save,"stored","stored");
      part.Wire(save,HatDamage(part,slot,duration));
      var load=Slot(part,slot,part.N("skillLoadPanel","退场前读取本次实例的面板"));
      part.Wire(host,load,"in","finish");
      var read=ReadHat(part,slot);
      var spent=part.N("gt","创建时扣过生命值");part.Wire(read,spent,"a","payload");part.Data(part.Const(0),spent,"b");
      var active=part.Op("and",spent,Is(part,HatA1),"惊险演出有效");
      var rate=part.Op("add",HatRatio(part),part.Choose(active,part.Const(.8,"额外攻击倍率"),part.Const(0)),"礼花术弹 · 最终倍率");
      BlueprintNode Fire(bool skill){
        var h=Spell(0,0,"pyro",skill?3.5:1,skill?13:36,skill?90:0,kind:skill?"blunt":"none",
          center:burst&&skill?"owner":"primary",icd:skill?"lyneyFire":"lyneyHat");
        var label=skill?"礼花术弹 · 引爆":"礼花术弹";
        var travel=skill?null:part.Op("min",part.Const(3600),part.Op("max",part.Const(0),HatDelay(part,"pyrotechnic_travel",36,"礼花术弹飞行帧")));
        var launch=ActionHit(part,label,h,"charge",label,stored:load,rate:rate,keepCallbacks:true,flightFrames:travel);
        StrikeNodes.Show(launch,"payload");
        part.Data(part.Choose(active,part.Const(3),part.Const(0),"惊险演出 · 本次回能"),launch,"payload");
        var data=Part(part,"skillAttackRead","读取发射时的回能值");
        part.Wire(launch,data,"ref","attack");
        var gain=part.Cmd("skillEnergy","礼花术弹首次命中时回能",HatA1);
        part.Wire(data,gain,"value","payload");
        var ready=part.N("gt","惊险演出触发");part.Wire(data,ready,"a","payload");part.Data(part.Const(0),ready,"b");
        var refund=If(part,part.Op("and",ready,FirstContact(part,launch)),"第一次命中且需要回能",gain);
        return HatContact(part,launch,refund);
      }
      var normal=HatFlag(part,read,"dismissed","到期、被摧毁或被替换");
      part.Wire(load,If(part,normal,"礼花术弹发射方式",Fire(false),Fire(true)));
      return g.Invoke(key);
    }
    If(g,FirstHat(g,true),"选择实例槽",Create(HatOne,"one"),Create(HatTwo,"two"));
  }
  void HatSkill(J pkg){
    var root=new SkillCanvas(Title(1));
    HatInputs(root);root.Resource(FireStacks,5,0,false);
    var motion=root.Motion(41,new(){["attack"]=42,["aim"]=42,["skill"]=42,["burst"]=42,["dash"]=43,["jump"]=42,["walk"]=42,["swap"]=41});
    motion.Timing.CooldownDelay=15;
    var shortCast=Has(root,Parade);
    root.Data(shortCast,motion,"followup");
    root.Data(shortCast,motion,"keepCooldown");
    void Time(string port,int normal,int stop)=>root.Data(root.Choose(shortCast,root.Const(stop),root.Const(normal),"爆发中提前结束"),motion,port);
    Time("length",43,39);Time("queue",41,7);
    var alt=new Dictionary<string,int>{{"attack",14},{"aim",14},{"skill",14},{"dash",8},{"jump",7},{"swap",28}};
    foreach(var (key,value) in motion.Timing.Cancel)Time("after_"+key,value,alt.GetValueOrDefault(key,39));
    ParadeEnd(root);
    var begin=root.Cue("main","元素战技与爆发提前结束",0,false,"start","起手");
    var g=root.Group("skill","引爆怪笑猫猫帽与治疗");
    var mult=g.Op("add",Ratio(g,1,0,"战技倍率"),g.Op("multiply",Ratio(g,1,1,"每层倍率"),g.Get(FireStacks)),"战技最终倍率");
    var h=Spell(1,0,"pyro",5.5,0,0,kind:"none") with {Y=5.5};
    var strike=ActionHit(g,Title(1),h,"skill","元素战技",rate:mult);
    var particles=g.Cmd("skillParticle","产生火元素微粒","战技产球",5,configure:n=>{n.ICD=18;n.Element="pyro";n.Hitlag=true;});
    g.Wire(strike,If(g,FirstContact(g,strike),"首次命中",particles),"in","contact");
    var heal=g.Cmd("skillHealScaled","按消耗层数治疗",Title(1),value:g.Op("multiply",g.Query("hp"),Scale(g,g.Get(FireStacks),.2,"每层回复 20% 生命值上限")),configure:n=>n.Who="self");
    BlueprintNode Dismiss(string slot)=>If(g,g.Op("not",HatFlag(g,ReadHat(g,slot),"alive","空槽")),"引爆"+slot,End(g,slot));
    BlueprintNode Both(string a,string b)=>Seq(g,Dismiss(a),Dismiss(b),"依次引爆");
    var detonate=If(g,FirstHat(g,false),"最早的先引爆",Both(HatOne,HatTwo),Both(HatTwo,HatOne));
    g.Wire(strike,Seq(g,detonate,heal,"引爆后治疗"));
    var normal=Steps(begin,begin.Write(FireStacks,begin.Get(Props)),begin.Set(Props,0),begin.Timer(18,"第 18 帧命中",begin.Invoke("skill"),"independentCharacter"));
    If(begin,Has(begin,Parade),"爆发期间提前结束",begin.Invoke("end"),normal);
    Bind(pkg,"skill",root,43,900);
  }
  const string MarkCat="怪笑帽帽猫命中记录";
  void ParadeEnd(SkillCanvas root){
    HatSpawn(root,true);
    var g=root.Group("end","解除怪笑帽帽猫 · 引爆礼花");
    var boom=Spell(2,1,"pyro",6,6,0,snapshot:6,kind:"none");
    var rate=Ratio(g,2,1,"烟花倍率");g.Data(g.Query("rankBurst"),rate,"level");
    var fire=ActionHit(g,"大魔术·灵迹巡游 · 引爆礼花",boom,"burst","爆发烟花",rate:rate);
    var clear=g.Cmd("skillMarkEnemy","清除本次爆发命中记录",MarkCat,configure:n=>n.Duration=0);
    Target(g,clear,"enemies");
    g.Chain(g.Test(Has(g,Parade),"尚未结束"),Status(g,Parade,0),clear,fire,g.Invoke("hat"),g.Add(Props,1));
  }
  void HatBurst(J pkg){
    var root=new SkillCanvas(Title(2));HatInputs(root);
    root.Motion(101,new(){["attack"]=297,["aim"]=297,["skill"]=101,["dash"]=287,["jump"]=285,["swap"]=283}).Timing.EnergyDelay=8;
    ParadeEnd(root);
    var g=root.Cue("start","变为怪笑帽帽猫",100,true,"parade","变身");
    var check=g.N("skillCycle","每 9 帧检查一次目标",n=>{n.Text="replace";n.Delay=12;n.Num=9;n.Max=19;n.Duration=0;});
    Target(g,check,"self","clock");
    var candidates=EnemiesIn(g,"范围内且本次爆发尚未命中的敌人",4);
    candidates.WithoutStatus=MarkCat;
    var touch=ActionHit(g,Title(2),Spell(2,0,"pyro",4,0,0,kind:"none"),"burst","爆发接触",candidates:candidates);
    var mark=g.Cmd("skillMarkEnemy","已命中目标",MarkCat,configure:n=>{n.Duration=182;n.Hitlag=true;});
    Target(g,mark,"current");
    g.Wire(touch,mark,"in","contact");
    g.Wire(check,If(g,Has(g,Parade),"变身尚在持续",touch),"in","pulse");
    g.Chain(HaltStatus(g,Parade,183),check,g.Timer(182,"变身结束",g.Invoke("end"),"independentCharacter"));
    root.Wire(root.Entry("初始化抗打断","init"),StancePoise(root,Parade,100));
    Bind(pkg,"burst",root,321,900);
  }
}
