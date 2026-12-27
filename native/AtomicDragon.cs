namespace Rotation;

sealed partial class AtomicActors {
  const string DrakeWindow="本质嬗变 · 接续窗口",DrakeCharge="本质嬗变 · 回能间隔",DrakeDark="否定之黑",DrakeLight="肯定之白",
    DrakeRecast="本次输入接续战技",DrakeSky="白龙在场",DrakeAbyss="黑龙在场",
    DrakeFire="龙焰强化次数",DrakeReset="龙焰赋予次数",DrakeC4="龙焰消耗减免",DrakeC6="龙焰无视防御",DrakeA4="强化龙焰";
  static void DrakeVars(SkillCanvas g){
    foreach(var key in new[]{DrakeA4,DrakeC4,DrakeC6})g.Resource(key,1);
    g.Resource(DrakeFire,10);g.Resource(DrakeReset,999999);
  }
  static BlueprintNode DragonDeployed(SkillCanvas g)=>g.Op("or",Has(g,DrakeSky),Has(g,DrakeAbyss));
  static BlueprintNode DragonPower(SkillCanvas g,double baseAmount){
    var m=new AtomicEffects(g);
    var magic=AllTrue(g,m.Actor("hexerei"),g.Op("ge",m.Team("sum","hexerei","魔导角色数"),g.Const(2)));
    return g.Choose(magic,g.Const(baseAmount*1.75),g.Const(baseAmount),"魔导秘仪");
  }
  static void DragonReactions(J pkg,bool asc){
    var g=new SkillCanvas(asc?"龙焰反应减抗与增幅":"龙焰反应提高全队元素伤害");
    if(asc){
      var boost=g.Choose(Has(g,DrakeAbyss),DragonPower(g,.4),g.Const(0));
      g.Chain(g.Entry("增幅反应强化","init"),g.Cmd("skillReact","黑龙 · 蒸发与融化","黑龙 · 增幅",value:boost,
        configure:n=>{n.HitTag="amped";n.Who="self";}));
    }
    var rx=Watch(g,"reaction","队伍触发反应");
    var p=new AtomicEffects(g);
    // Different reactions refresh the same element. Keep one writer per
    // element, with the reaction branch supplying only the execution order.
    var buffs=new Dictionary<string,BlueprintNode>();
    BlueprintNode Effect(string el){
      if(buffs.TryGetValue(el,out var node))return node;
      var name=ActorOps.AuraName(el);
      return buffs[el]=asc?Shred(g,"白龙 · "+name+"抗性",el,DragonPower(g,-.2),360):GiveStat(g,"龙焰 · "+name+"伤害",el+"%",g.Const(.5),360,"team");
    }
    BlueprintNode Both(string el)=>Seq(g,Effect("pyro"),Effect(el),"刷新火元素与"+ActorOps.AuraName(el));
    BlueprintNode Enabled()=>asc?Has(g,DrakeSky):DragonDeployed(g);
    BlueprintNode branch=null;
    foreach(var (key,el,title) in new[]{("overload","electro","超载"),("swirl","anemo","扩散"),("crystallize","geo","结晶"),
        ("burning","dendro","燃烧"),("vaporize","hydro","蒸发"),("melt","cryo","融化")}){
      if(asc&&key is "melt" or "vaporize")continue;
      var cond=g.N("eventKey",title,n=>n.Key=key);
      if(key is "swirl" or "crystallize")cond=AllTrue(g,cond,p.MatchElement(rx,"reactedElement","pyro"));
      branch=If(g,cond,title+"涉及火元素",Both(el),branch);
    }
    g.Chain(rx,g.Test(Enabled()),branch);
    var on=Watch(g,"damage","燃烧中的敌人受到伤害");
    var element=g.Op("or",g.N("eventElement","草元素",n=>n.Element="dendro"),g.N("eventElement","火元素",n=>n.Element="pyro"));
    g.Chain(on,g.Test(Enabled()),g.Test(element),g.Test(Property(g,on,"burning","target")),Both("dendro"));
    AddTalent(pkg,asc?"a1":"c2",g);
  }
  static void DrakeTraits(J pkg){
    DragonReactions(pkg,true);DragonReactions(pkg,false);
    TraitSwitch(pkg,"a4",DrakeA4,DrakeA4);
    var g=new SkillCanvas("龙焰 · 逐队员记录附加伤害次数");
    DrakeVars(g);
    var give=g.Entry("龙焰生效","change",variable:DrakeReset);
    var hit=Watch(g,"beforeHit","攻击命中前消费龙焰");
    var source=Property(g,hit,"id","source");
    var white=AllTrue(g,Has(g,DrakeSky),g.Op("not",OwnSource(g,hit)),Property(g,hit,"isActive","source"),
      TypeIs(g,"normal","charge","skill","hold","burst","plunge"));
    var black=AllTrue(g,Has(g,DrakeAbyss),OwnSource(g,hit),TypeIs(g,"burst"));
    var arms=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      string name="龙焰次数 · 队员 "+i;
      g.Resource(name,20);
      var reset=g.Set(name,20);
      g.Wire(give,reset);give=reset;
      var choose=AllTrue(g,g.Op("eq",source,g.Const(i)),Is(g,name));
      var amount=g.Choose(black,g.Const(1.5),g.Const(.6),"黑龙与白龙倍率");
      var add=g.Cmd("skillHitFlat","龙焰 · 增加基础伤害",value:g.Op("multiply",g.Query("atk"),amount));
      var roll=DrawReal(g,"四命独立抽取");
      var consume=g.Choose(black,g.Const(-2),g.Const(-1));
      var deduction=If(g,Is(g,DrakeC4),"四命有 30% 概率免消耗",
        Steps(g,roll,g.Test(g.Op("ge",roll,g.Const(.3))),g.Change(name,consume)),g.Change(name,consume));
      arms.Add(If(g,choose,"队员 "+i,Steps(g,add,deduction)));
    }
    g.Chain(hit,g.Test(g.Op("or",white,black),"对应形态与来源"),ChainParts(g,[..arms]));
    AddTalent(pkg,"c1",g);
    var four=new SkillCanvas("元素爆发伤害与龙焰次数");
    DrakeVars(four);
    four.Chain(four.Entry("四命","init"),four.Set(DrakeC4,1),AttackBuff(four,"龙焰增伤","dmg%","burst",four.Const(.4)));
    AddTalent(pkg,"c4",four);
    TraitSwitch(pkg,"c6",DrakeC6,DrakeC6);
  }
  void DragonInput(SkillCanvas g,BlueprintNode motion,StepData normal=null){
    bool black=normal!=null;
    g.Resource(DrakeRecast,1,0,false,true);
    var window=Has(g,DrakeWindow);
    if(black){
      g.Data(window,motion,"normalAsSkill");
      motion.Timing.Speed=false;
    }else{
      g.Data(window,motion,"followup");
      g.Data(window,motion,"keepCooldown");
      g.Data(g.Choose(window,g.Const(0),g.Const(720)),motion,"cooldown");
    }
    var frames=black?new Dictionary<string,int>{{"attack",64},{"skill",48},{"burst",45},{"dash",42},{"jump",41},{"swap",43}}:
      new(){{"attack",62},{"skill",53},{"burst",50},{"dash",46},{"jump",47},{"swap",48}};
    int length=black?67:83;
    void Frame(string key,int old,int now){
      var time=black?AdjustNormalTime(g,g.Const(old)):g.Const(old);
      g.Data(g.Choose(window,g.Const(now),time,"战技接续帧"),motion,key);
    }
    Frame("length",normal?.Length??49,length);
    Frame("queue",normal?.Queue??4,black?41:46);
    foreach(var key in frames.Keys)motion.Timing.Cancel.TryAdd(key,normal?.Length??49);
    foreach(var (k,time) in motion.Timing.Cancel)Frame("after_"+k,time,frames.GetValueOrDefault(k,length));
    var ready=g.Op("not",Has(g,DrakeCharge));
    var refund=If(g,ready,"六秒内只回能一次",Steps(g,HaltStatus(g,DrakeCharge,360),
      g.Cmd("skillEnergy","恢复元素能量",DrakeCharge,value:TalentBy(g,1,4,"战技回能"))));
    var change=Steps(g,Status(g,DrakeWindow,0),Status(g,black?DrakeLight:DrakeDark,0),
      HaltStatus(g,black?DrakeDark:DrakeLight,1800),refund);
    g.Chain(g.Entry("检查战技接续窗口","begin"),g.Write(DrakeRecast,g.Choose(window,g.Const(1),g.Const(0))),
      If(g,Is(g,DrakeRecast),black?"切换黑龙":"切换白龙",change,black?null:HaltStatus(g,DrakeWindow,360)));
    for(int i=0;i<(black?3:1);i++){
      string title=black?"否定之黑 · 第 "+(i+1)+" 击":"肯定之白";
      var cast=g.Cue("drake"+i,title,black?32+5*i:35,true,"drake","战技接续");
      int row=black?i+1:0;
      var h=Spell(1,row,"pyro",black?3:4.5,0,0,kind:"none",icd:"pair") with{
        Y=black?-3:1.2,Shape=black?"box":"circle",Length=black?7:0,IcdTag="ElementalArt",IcdGroup=black?"DurinSkill":"Default"
      };
      var hit=ActionHit(cast,title,h,"skill","战技接续",rate:TalentBy(cast,1,row,"战技倍率"),keepCallbacks:true);
      var particle=cast.Cmd("skillParticle","战技产球","本质嬗变",4,configure:n=>{n.Element="pyro";n.ICD=18;n.Hitlag=true;});
      FirstResponse(cast,hit,particle);
      cast.Wire(cast.Test(Is(cast,DrakeRecast),"处于接续动作"),hit);
    }
  }
  void DragonForm(SkillCanvas root,bool white){
    var prefix=white?"white":"black";
    string name=white?"白龙":"黑龙";
    var g=root.Group(prefix,name+" · 爆发与龙焰");
    int row=white?0:4;
    BlueprintNode Fire(string label,HitData h,BlueprintNode rate,BlueprintNode travel=null){
      var hit=ActionHit(g,label,h,"burst","龙焰",rate:rate,flightFrames:travel,keepCallbacks:true);
      var spec=g.Doc.Groups.First(x=>x.Id==prefix).Nodes.Last(n=>n.Type=="skillDamage");
      g.Data(Scale(g,g.Get(DrakeC6),white?.3:.7),spec,"ignoreDefense");
      if(white){
        var mod=g.Cmd("skillDefense","白龙命中后降低防御力","龙焰降防",-.3,configure:n=>{n.Duration=360;n.Hitlag=true;});
        Target(g,mod,"target");
        g.Respond(hit,"contact",If(g,Is(g,DrakeC6),"六命 · 白龙降低防御力",mod));
      }
      return hit;
    }
    var initial=new List<BlueprintNode>();
    for(int i=0;i<3;i++){
      var h=casts.Value[id]["burst"].Hits[i];
      initial.Add(Fire(name+" · 龙卷 "+(i+1),h,TalentBy(g,2,row+i,"初始伤害倍率")));
    }
    var active=white?DrakeSky:DrakeAbyss;
    var switchOn=Steps(g,Status(g,active,1230),g.Write(DrakeFire,g.Choose(Is(g,DrakeA4),g.Const(10),g.Const(0))),g.Add(DrakeReset,1));
    initial.Add(Status(g,white?DrakeAbyss:DrakeSky,0));
    initial.Add(g.Timer(97,"激活"+name+"状态",switchOn,"independentCharacter"));
    var chance=AllTrue(g,DragonDeployed(g),Is(g,DrakeFire));
    var scale=g.Op("min",Scale(g,g.Query("atk"),.0003),g.Const(.75));
    var boost=g.Choose(chance,g.Op("add",scale,g.Const(1)),g.Const(1));
    var rate=g.Op("multiply",TalentBy(g,2,row+3,"龙焰倍率"),boost);
    var fire=casts.Value[id]["burst"].Hits[3] with{
      Width=white?3.5:1.5,IcdTag=white?"DurinBurstWhite":"DurinBurstBlack",IcdGroup=white?"DurinBurstWhite":"DurinBurstBlack"
    };
    var tick=Fire(name+" · 龙焰",fire,rate,white?null:Param(g,"travel","龙弹飞行帧","发射到命中的帧数",9));
    var use=If(g,chance,"消耗一次龙焰强化",g.Add(DrakeFire,-1));
    // Reserve all ticks on cast. If a later cast also lands on the same
    // frame, scheduling one tick ahead would invert their queue order.
    var loop=g.N("skillRepeat",name+" · 安排所有龙焰",n=>n.Num=white?20:16);
    var raw=g.Op("add",g.Const(white?1552:1754,"首次出手 · 十分之一帧"),
      Scale(g,g.Op("subtract",loop,g.Const(1),"已完成次数"),white?588:736,"出手间隔 · 十分之一帧"),"从爆发开始的绝对偏移");
    var at=g.Op("ceil",g.Op("divide",raw,g.Const(10)),null,"各次出手帧向上取整");
    var timer=g.Timer(white?156:176,name+" · 等待本次龙焰",Steps(g,tick,use),"recast");
    g.Data(at,timer,"delay");g.Wire(loop,timer,"in","each");
    initial.Add(loop);
    Steps(g,[..initial]);
  }
  void DragonCast(SkillCanvas root,bool burst){
    if(!burst){DragonInput(root,root.Doc.Nodes.Single(n=>n.Type=="skillMotion"));return;}
    DrakeVars(root);
    DragonForm(root,true);DragonForm(root,false);
    root.Wire(root.Entry("根据本质嬗变选择形态","begin"),
      If(root,Has(root,DrakeDark),"持有否定之黑",root.Invoke("black"),root.Invoke("white")));
    root.Observe(DrakeFire,root.Get(DrakeFire));
  }
}
