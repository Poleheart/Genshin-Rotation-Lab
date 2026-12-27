namespace Rotation;

// Each recipe produces ordinary workshop nodes, without a runtime lookup
// into the original character. The data table contains no resolved damage.
sealed partial class AtomicActors {
  sealed record CastData(int Length,int Queue,Dictionary<string,int> Frames,int CD,int CDAt,int EnergyAt,int Con,List<HitData> Hits,bool Branch=false);
  static readonly Lazy<Dictionary<string,Dictionary<string,CastData>>> casts=new(()=>{
    using var data=typeof(AtomicActors).Assembly.GetManifestResourceStream("Rotation.AtomicSpells.json");
    return JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,CastData>>>(data);
  });
  static string SpellScope(string key){
    if(!casts.Value.TryGetValue(key,out var list))return "";
    var s=string.Join("、",list.Select(x=>ActorLibrary.SlotName(x.Key)+"「"+AtomicGrowth.Title(key,x.Key=="skill"?1:2)+"」"));
    return s+"的常规施放。"+BranchScope(key);
  }
  // Each custom cast authors the entire move. Suppress the catalogue's
  // fallback shots as a unit so a new recipe cannot accidentally fire twice.
  bool BuildCast(SkillCanvas root,bool burst,CastData p){
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    switch(id){
      case "aetherdendro" or "luminedendro" when burst:LeaLamp(root,p);break;
      case "aino":if(burst)RandomField(root,p);else DuckCatch(root,motion,p);break;
      case "sayu" when !burst:Windwheel(root,motion,p);break;
      case "escoffier":CuisineStart(root,burst,p);break;
      case "xianyun":if(burst)CraneBurst(root,p);else CraneSkill(root,motion,p);break;
      case "nahida":if(burst)WisdomBurst(root);else WisdomSkill(root,motion,p);break;
      case "dori":if(burst)LampBurst(root,p);else LampSkill(root,p);break;
      case "odette":if(burst)SwanBurst(root,p);else SwanSkill(root,motion,p);break;
      case "lanyan" when !burst:PinionSkill(root,motion,p);break;
      case "varka":if(burst)MarchBurst(root,p);else MarchSkill(root,motion,p);break;
      case "navia":if(burst)RosulaBurst(root,p);else RosulaSkill(root,motion,p);break;
      case "mika":if(burst)RimeBurst(root);else RimeSkill(root,motion,p);break;
      case "aratakiitto":if(burst)OniBurst(root);else OniSkill(root,p);break;
      case "cyno":if(burst)PactBurst(root);else PactSkill(root,motion,p);break;
      case "raidenshogun":if(burst)ShogunBurst(root,p);else ShogunSkill(root,p);break;
      case "wriothesley":if(burst)WardenBurst(root,p);else WardenSkill(root);break;
      case "yoimiya":if(burst)FestivalBurst(root,p);else FestivalSkill(root);break;
      case "aloy" when !burst:FreezeBomb(root,p);break;
      case "kaveh":if(burst)ArchitectBurst(root,p);else ArchitectSkill(root,p);break;
      case "beidou":if(burst)ThunderRelay(root,p,true);else Tidecaller(root,p);break;
      case "aetherelectro" or "lumineelectro":if(burst)ThunderRelay(root,p,false);else LightningBlades(root,p);break;
      case "alyosha":if(burst)HuntingField(root,p);else HunterSkill(root,motion,p);break;
      case "vodyanitsa":if(burst)SpringBurst(root,p);else SpringSkill(root,p);break;
      case "varesa":if(burst)FieryBurst(root,motion,p);else FieryRush(root,motion,p);break;
      case "prune":if(burst)Witchlure(root,p);else Chime(root,motion,p);break;
      case "shenhe":if(burst)QuillStormCast(root,p);else QuillSkill(root,p,motion);break;
      case "eula":if(burst)Lightfall(root,p);else Icetide(root,p,motion);break;
      case "nilou" when !burst:Haftkarsvar(root,motion,p);break;
      case "yaoyao":RadishAction(root,p,burst);break;
      case "hutao":if(burst)BlossomBurst(root,p);else ButterflyCast(root,p);break;
      case "ororon" when burst:EchoBurst(root,p);break;
      case "emilie":if(burst)PerfumeBurst(root,p);else PerfumeSkill(root,p);break;
      case "yumemizukimizuki" when !burst:DreamSkill(root,motion,p);break;
      case "arlecchino" when burst:Balemoon(root,p);break;
      case "kinich" when !burst:HuntSkill(root,motion,p);break;
      case "qiqi":if(burst)TalismanBurst(root,p);else HeraldSkill(root,motion,p);break;
      case "mona" when !burst:MirrorDoom(root,motion,p);break;
      case "jahoda" when !burst:FlaskSkill(root,motion,p);break;
      case "zibai" when !burst:MoonPhaseSkill(root,motion,p);break;
      case "skirk":if(burst)Obliteration(root,motion,p);else SevenPhase(root,motion,p);break;
      case "iansan":if(burst)KineticMeter(root,p);else KineticSkill(root,p);break;
      case "flins":if(burst)NightVisitor(root,motion,p);else LanternSkill(root,motion,p);break;
      case "freminet":if(burst)PersBurst(root,p);else PersSkill(root,motion,p);break;
      case "chasca":if(burst)SpiritBurst(root,motion,p);else SpiritSkill(root,motion,p);break;
      case "wanderer":if(burst)SkyBurst(root,motion,p);else SkySkill(root,motion,p);break;
      case "ifa":if(burst){CareBurstMotion(root,motion);Sedation(root,p);}else CareSkill(root,motion,p);break;
      case "chevreuse" when !burst:Interdiction(root,p,motion);break;
      case "kirara":if(burst)Cardamoms(root,p);else ParcelSkill(root,p,motion);break;
      case "kaeya" when !burst:Frostgnaw(root,p);break;
      case "kaedeharakazuha":if(burst)MapleBurst(root,p);else MapleSkill(root,motion,p);break;
      case "shikanoinheizou":if(burst)FistBurst(root,p);else FistSkill(root,motion,p);break;
      case "thoma":GuardCast(root,motion,burst,p);break;
      case "yunjin":if(burst)OperaBurst(root,p);else OperaSkill(root,motion,p);break;
      case "rosaria":NunCast(root,burst,p);break;
      case "xiangling" when !burst:PandaSkill(root,p);break;
      case "clorinde" when !burst:VigilCast(root,motion,p);break;
      case "dehya":if(burst)LionBurst(root);else LionSkill(root,motion,p);break;
      case "fischl":OzCast(root,burst,p,motion);break;
      case "albedo":
        if(burst){SolarBurst(root,p);SpellStart(root,true,motion);}
        else SolarSkill(root,p);
        break;
      case "kujousara":if(burst)TenguBurst(root,p);else TenguSkill(root);break;
      case "chiori" when !burst:SilkSkill(root,motion,p);break;
      case "chongyun" when burst:ChongBurst(root,p);break;
      case "gorou":BannerCast(root,burst,p);break;
      case "kukishinobu":if(burst)GrassBurst(root,p);else GrassSkill(root,p);break;
      case "diona":if(burst)PawBurst(root,p);else Paws(root,motion,p);break;
      case "charlotte":if(burst)CameraBurst(root,p);else CameraSkill(root,motion,p);break;
      case "collei":if(burst)SproutBurst(root,p);else SproutSkill(root,p);break;
      case "layla":if(burst)NightBurst(root,p);else NightSkill(root,p);break;
      case "jean":if(burst)Dandelion(root,p);else BreezeSword(root,motion,p);break;
      case "diluc" when !burst:Onslaught(root,motion,p);break;
      case "lisa":if(burst)LightningRose(root,p);else VioletArc(root,motion,p);break;
      case "venti":if(burst)WindOde(root,p);else Sonnet(root,p);break;
      case "klee":if(burst)SparkWaves(root,p);else Jumpy(root,motion,p);break;
      case "razor":if(burst)FangBurst(root,p);else ClawThunder(root,motion,p);break;
      case "zhongli":if(burst)Befall(root,p);else Lapidis(root,motion,p);break;
      case "candace":if(burst)PrayerBurst(root,p);else PrayerSkill(root,p);break;
      case "aethercryo" or "luminecryo":if(burst)ShardBurst(root,p);else ShardSkill(root,p);break;
      case "aetherpyro" or "luminepyro" when !burst:FlameSkill(root,p);break;
      case "aetheranemo" or "lumineanemo":if(burst)GustBurst(root,p);else PalmSkill(root,p);break;
      case "aethergeo" or "luminegeo":if(burst)StoneBurst(root,p);else StoneSkill(root,p);break;
      case "linnea":
        if(burst){LumiBurst(root);BranchStart(root,true,p);}
        else LumiSkill(root,motion);
        break;
      case "durin":DragonCast(root,burst);break;
      case "ineffa":BirgittaCast(root,burst,p);break;
      case "yaemiko":FoxCast(root,burst,p);break;
      case "illuga":OrioleCast(root,motion,burst,p);break;
      case "mavuika":if(burst)SunBurstAction(root,motion,p);else SunSkill(root,motion,p);break;
      case "anastasya":if(burst)RoyalBurst(root,motion);else RoyalSkill(root,motion);break;
      case "danica" when !burst:AnchorSkill(root,motion);break;
      case "bennett" when !burst:PassionSkill(root,motion,p);break;
      case "keqing" when !burst:WedgeSkill(root,motion,p);break;
      case "lynette" when !burst:CatSkill(root,p);break;
      default:return false;
    }
    return true;
  }
  void SpellMoves(J pkg){
    if(!casts.Value.TryGetValue(id,out var list))return;
    var (extraLevel,_)=MoreUses(id);
    if(extraLevel>0)TraitSwitch(pkg,"c"+extraLevel,AdditionalUse,AdditionalUse);
    CastTraits(pkg);
    FieldTraits(pkg);
    if(id=="dori")LampTalents(pkg);
    if(id=="nahida")ShrineTalents(pkg);
    if(id=="vodyanitsa")SpringTraits(pkg);
    if(id=="nicole")GraceSkills(pkg);
    if(id=="gaming"){OverhealPower(pkg);LionAid(pkg);}
    if(id=="xinyan")RaveTraits(pkg);
    if(id=="xianyun")CraneTalents(pkg);
    if(id=="lanyan")TalentFlags(pkg,("a1",PinionA1),("a4",PinionA4),("c1",PinionC1),("c2",PinionC2));
    if(id=="lanyan")TraitSwitch(pkg,"c4","鹍弦踏月出 · 全队精通","鹍弦踏月出 · 全队精通");
    if(id=="kaedeharakazuha")MapleTraits(pkg);
    if(id=="shikanoinheizou")FistTraits(pkg);
    if(id=="thoma")GuardTraits(pkg);
    if(id=="yunjin")OperaTraits(pkg);
    if(id=="rosaria")NunTraits(pkg);
    if(id=="chongyun")ChongTraits(pkg);
    if(id=="xiangling")PepperTraits(pkg);
    if(id=="gorou")BannerTraits(pkg);
    if(id=="kukishinobu")GrassTraits(pkg);
    if(id=="diona")PawTraits(pkg);
    if(id=="charlotte")CameraTraits(pkg);
    if(id=="collei")SproutTraits(pkg);
    if(id=="layla")NightTraits(pkg);
    if(id=="keqing")WedgeTraits(pkg);
    if(id=="bennett")PassionTraits(pkg);
    if(id=="jean")BreezeSwordTraits(pkg);
    if(id=="diluc")OnslaughtTraits(pkg);
    if(id=="kaeya")WaltzTraits(pkg);
    if(id is "beidou" or "aetherelectro" or "lumineelectro")ThunderTraits(pkg,id=="beidou");
    if(id=="cyno")PactTraits(pkg);
    if(id=="emilie")AromaTalents(pkg);
    if(id=="navia")RosulaTraits(pkg);
    if(id=="mika")RimeTraits(pkg);
    if(id=="wriothesley")WardenTraits(pkg);
    if(id=="yoimiya")FestivalTraits(pkg);
    if(id=="kaveh")ArchitectTraits(pkg);
    if(id=="lisa")VioletTraits(pkg);
    if(id=="venti")OdeTraits(pkg);
    if(id=="klee")FireworkTraits(pkg);
    if(id=="chiori")SilkTalents(pkg);
    if(id=="kujousara")TenguTraits(pkg);
    if(id=="albedo")SolarTalents(pkg);
    if(id=="fischl")OzTalents(pkg);
    if(id=="dehya")LionTalents(pkg);
    if(id=="clorinde")VigilTalents(pkg);
    if(id=="razor")FangTraits(pkg);
    if(id=="noelle")MaidTraits(pkg);
    if(id=="zhongli")SteleTraits(pkg);
    if(id=="candace")PrayerTraits(pkg);
    if(id=="aino"){DuckTraits(pkg);DuckFollowup(pkg);}
    if(FlameTraveler)FlameTraits(pkg);
    if(IceTraveler)ShardTalents(pkg);
    if(id is "aetheranemo" or "lumineanemo")PalmTraits(pkg);
    if(id is "aethergeo" or "luminegeo")StoneTalents(pkg);
    if(id=="lynette")CatTraits(pkg);
    if(id=="xiao")MaskTraits(pkg);
    if(id=="durin")DrakeTraits(pkg);
    if(id=="citlali")OpalTraits(pkg);
    if(id=="linnea")LumiTraits(pkg);
    if(id=="ineffa")BirgittaTraits(pkg);
    if(id=="yaemiko")FoxTraits(pkg);
    if(id=="illuga")OrioleTraits(pkg);
    if(id=="eula")IceSwordTraits(pkg);
    if(id=="escoffier")CuisineTraits(pkg);
    if(id=="yumemizukimizuki")DreamTraits(pkg);
    if(id=="mona")AstrologerTraits(pkg);
    if(id=="qiqi")TalismanTraits(pkg);
    if(id=="jahoda")FlaskTraits(pkg);
    if(id=="zibai")MoonPhaseTraits(pkg);
    if(id=="skirk"){VoidTraits(pkg);SevenPhaseDash(pkg);}
    if(id=="iansan")TrainingTraits(pkg);
    if(id=="freminet")PersTraits(pkg);
    if(id=="wanderer")SkyTraits(pkg);
    if(id=="danica")AnchorTraits(pkg);
    if(id=="anastasya")RoyalTraits(pkg);
    if(id=="mavuika")SunTraits(pkg);
    if(id=="chasca")BurningShadow(pkg);
    if(id=="aloy")Hunt(pkg);
    if(id=="sucrose")BreezeTalents(pkg);
    if(id=="shenhe")QuillListener(pkg);
    if(id=="chevreuse")InterdictionTalents(pkg);
    if(id=="gorou")Banner(pkg);
    if(id=="faruzan")GaleTraits(pkg);
    foreach(var (slot,p) in list){
      bool burst=slot=="burst";
      if(burst&&id=="xilonen"){OcelotBeat(pkg,p);continue;}
      if(burst&&id=="kachina"){TurboField(pkg,p);continue;}
      if(!burst&&id=="dahlia"){Ordinance(pkg,p);continue;}
      string category=ActorLibrary.SlotName(slot);
      var root=new SkillCanvas(Title(burst?2:1));
      if(id=="sucrose")root.Resource(BreezeShare,999999);
      if(!burst&&id=="aloy")root.Resource(CoilRequest,100000).Exposed=false;
      var motion=root.Motion(p.Queue,new(p.Frames)).Timing;
      motion.CooldownDelay=p.CDAt;
      if(!burst&&id=="venti")HoldPlungeMotion(root,p);
      if(burst)motion.EnergyDelay=p.EnergyAt;else AddUseInput(root,id);
      if(id=="arlecchino"&&!burst)DebtSkill(root);
      if(id=="lynette"&&burst)CatBurst(root);
      if(id=="xiao"&&!burst)MaskSkill(root);
      if(id=="lanyan"&&burst)root.Resource("鹍弦踏月出 · 全队精通",1);
      CastPoise(root,slot);
      bool custom=BuildCast(root,burst,p);
      if(!custom){
        if(FlameTraveler)FlameBurst(root);
        else if(id=="xiao"&&burst)MaskBurst(root);
        else if(id=="citlali")OpalCast(root,burst);
        else if(id=="danica")AnchorBurst(root,root.Doc.Nodes.Single(n=>n.Type=="skillMotion"));
        else if(p.Branch)BranchStart(root,burst,p);else SpellStart(root,burst,root.Doc.Nodes.Single(n=>n.Type=="skillMotion"));
      }
      if(burst&&id=="zibai")root.Wire(root.Entry("爆发延长月转时隙","begin"),root.Cmd("skillExtend","月转时隙延长 1.7 秒",MoonPhase,configure:n=>n.Duration=102));
      if(burst&&id=="kinich")HuntExtend(root);
      if(burst&&id=="kaeya")IcicleContacts(root,p);
      if(burst&&id=="chiori")SilkBurst(root,p);
      if(burst&&id=="yumemizukimizuki")DreamSnacks(root,p.Hits[1]);
      if(burst&&id=="citlali")SkullShots(root,p.Hits[1]);
      if(burst&&id=="nefer")VeilBurst(root,root.Doc.Nodes.Single(n=>n.Type=="skillMotion"));
      if(id=="danica"&&burst)root.WorldCues=true;
      bool personal=burst&&id is "noelle" or "xiangling" or "xinyan";
      int count=custom||burst&&id=="kaeya"?0:burst&&id is "citlali" or "yumemizukimizuki"?1:p.Hits.Count;
      var order=Enumerable.Range(0,count);
      if(burst&&id=="xinyan")order=order.OrderBy(x=>x==1?999:x);
      foreach(int i in order){
        var h=p.Hits[i];
        if(!burst&&id=="ororon"){Bolt(root,h);continue;}
        if(burst&&id is "aetherhydro" or "luminehydro"){
          if(i==0)RisingWaters(root,h);
          continue;
        }
        if(burst&&id=="neuvillette"){Waterfall(root,h,i);continue;}
        if(burst&&id=="kinich"&&i>0){
          if(i==1)Ajaw(root,h);
          continue;
        }
        if(burst&&id=="xiangling"&&i!=3&&i>=2){
          if(i==2)Pyronado(root,p);
          continue;
        }
        if(burst&&id=="xinyan"&&i>=2){
          int after=h.At-p.Hits[1].At;
          h=h with{At=p.Hits[1].At,Delay=h.Delay+after,Snapshot=h.Snapshot+after};
        }
        int number=burst&&id=="xiangling"&&i==3?3:i+1;
        string note=root.Doc.Name+(p.Hits.Count==1?"":" · 第 "+number+" 击");
        bool delayed=h.At>=p.Length||h.At>p.Queue;
        bool ownerClock=personal||root.WorldCues;
        var g=root.Cue("shot"+i,note,delayed?0:h.At,ownerClock,"attacks",category+" · 发射");
        BlueprintNode flat=null;
        if(h.ExtraRate!=null){
          var ratio=g.N("talent",ActorOps.Queries[h.ExtraScale]+"倍率",n=>n.Table=[..h.ExtraRate]);
          flat=g.Op("multiply",g.Query(h.ExtraScale),ratio,"基础伤害附加值");
        }
        flat??=SpellFlat(g,burst,i);
        var hit=p.Branch?BranchHit(g,note,h,burst,i):
          !burst&&id=="xiao"?ActionHit(g,note,h,slot,category,flat:flat,boxLength:SweepReach(g)):
          ActionHit(g,note,h,slot,category,flat:flat);
        if(id=="lanyan"&&burst&&i==p.Hits.Count-1){
          const string key="鹍弦踏月出 · 全队精通";
          g.Chain(hit,g.Test(Is(g,key),"四命"),GiveStat(g,key,"em",g.Const(60),720,"team"));
        }
        if(id=="xinyan"&&burst&&i==0)g.Respond(hit,"before",If(g,ConsAt(g,2),"二命 · 物理伤害暴击率",g.Cmd("skillHitStat","暴击率提升 100%",fallback:1,configure:n=>n.Stat="cr")));
        if(id=="noelle")MaidHeal(g,hit,false);
        if(!burst&&!p.Branch)SpellParticle(g,hit,i,pkg["actor"]["el"].Str());
        if(!p.Branch)SpellCallback(g,hit,burst,i);
        if(delayed){
          var command=hit;
          if(!burst&&id=="neuvillette"&&i==1){
            const string gate="灵息之刺 · 触发间隔";
            command=If(g,g.Op("not",Has(g,gate)),"芒性攻击就绪",Steps(g,HaltStatus(g,gate,600),hit));
          }
          bool affected=ownerClock||!burst&&id is "neuvillette" or "noelle";
          g.Timer(h.At,"施放后第 "+h.At+" 帧发射",command,affected?"independentCharacter":"independent");
        }
      }
      if(id=="sucrose"){
        WindRite(root,burst);BreezePull(root,burst);
        if(burst)WindSprite(root,p.Hits[0]);
      }
      if(!burst&&id=="sucrose")root.Data(root.Choose(ConsAt(root,1),root.Const(2),root.Const(1),"一命额外次数"),root.Doc.Nodes.Single(n=>n.Type=="skillMotion"),"initialCharges");
      if(burst&&id=="sangonomiyakokomi")Garment(root);
      if(burst&&id=="yelan")ExquisiteThrow(root);
      if(burst&&id=="columbina")MoonDomain(root);
      if(burst&&id=="sayu")Daruma(root);
      if(!burst&&id=="chongyun")LayeredFrost(root,p.Hits[0]);
      if(!burst&&id=="xinyan")Rave(root);
      if(burst&&id=="xinyan")RockBurst(root);
      if(burst&&id=="gaming")ManChai(root);
      if(burst&&id=="chevreuse")VolleyReload(root);
      if(!p.Branch)SpellFields(root,burst);
      Bind(pkg,slot,root,p.Length,p.CD);
      if(p.Con>0){
        if(pkg["sources"]["c"+p.Con]!=null)throw new InvalidOperationException(id+" 天赋提升与已有命座重复");
        ActorLayout.AddCons(pkg,p.Con);Plus(pkg,p.Con,slot);
      }
    }
  }

  static BlueprintNode HeldCast(SkillCanvas g)=>
    g.Op("not",g.Op("eq",Param(g,"hold","长按战技","0 点按，1 长按。"),g.Const(0)),null,"长按战技");
  void HoldPlungeMotion(SkillCanvas root,CastData p){
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var hold=HeldCast(root);
    motion.Timing.Cancel.TryAdd("high_plunge",p.Length);
    void Choice(string port,int tap,int pressed)=>root.Data(root.Choose(hold,root.Const(pressed),root.Const(tap),"长按或点按"),motion,port);
    Choice("length",p.Length,289);Choice("queue",p.Queue,116);
    Choice("cooldownDelay",p.CDAt,34);Choice("cooldown",p.CD,900);
    foreach(var (key,baseTime) in motion.Timing.Cancel)Choice("after_"+key,baseTime,key=="high_plunge"?116:289);
  }

  const string TailoringWindow="量体裁衣 · 裁锦窗口";
  static BlueprintNode Tailor(SkillCanvas g){
    var geo=g.Cmd("skillInfuse","裁锦 · 岩元素附魔","裁锦",configure:n=>{n.Element="geo";n.HitTag="any";n.Duration=300;n.Hitlag=true;});
    return If(g,Has(g,TailoringWindow),"裁锦窗口内",SilkChoice(g,geo));
  }
  void Pyronado(SkillCanvas root,CastData p){
    var first=p.Hits[2];
    var g=root.Cue("wheel","旋火轮 · 留存面板与环绕",first.At-10,true,"attacks","元素爆发 · 发射");
    FlagInputs(root,PepperC4,PepperC6);
    var snap=Part(g,"skillCaptureStats","旋火轮 · 生成前保存面板");
    var hit=ActionHit(g,"旋火轮",first with{Delay=0,Snapshot=0},"burst","旋火轮",stored:snap);
    var motion=Part(g,"skillOrbit","旋火轮 · 跟随前台",n=>{
      n.BoxW=3;n.Num=75;n.Value=-69;n.ICD=36;n.Duration=600;n.Shared=false;
    });
    var duration=g.Choose(Is(g,PepperC4),g.Const(840),g.Const(600),"四命 · 文火慢煨");
    g.Data(duration,motion,"orbitDuration");
    StrikeNodes.Show(hit,"flight");g.Wire(motion,hit,"flight","setting");
    var buff=GiveStat(g,PepperC6,"pyro%",g.Const(.15),840,"team");
    g.Data(duration,buff,"duration");
    g.Chain(snap,g.Timer(10,"生成旋火轮",Steps(g,hit,
      If(g,Is(g,PepperC6),"六命 · 记录面板之后提高全队火伤",buff)),"independentCharacter"));
  }

  // Frame zero uses the actor's normal pickup delay. Count and probability
  // are separate nodes, and the activation guard runs once per hit group.
  void SpellParticle(SkillCanvas g,BlueprintNode hit,int j,string element){
    void Make(int count,int icd=0,double chance=0,bool halt=true){
      if(chance!=0){DrawParticles(g,hit,element,count,chance,icd,halt);return;}
      var item=g.Cmd("skillParticle","生成"+ActorOps.AuraName(element)+"微粒","战技产球",
        value:g.Const(count,"微粒数量"),configure:n=>{n.Element=element;n.ICD=icd;n.Hitlag=halt;});
      g.Respond(hit,"contact",Steps(g,g.Test(FirstContact(g,hit),"首次命中"),item));
    }
    switch(id){
      case "aetherpyro" or "luminepyro":Make(1,174);return;
      case "aino":Make(3,36);return;
      case "arlecchino":if(j==1)Make(5,18,halt:false);return;
      case "mona":if(j==4)Make(3,60,.33,false);return;
      case "rosaria":if(j==1)Make(3,36);return;
      case "vodyanitsa":Make(1,12);return;
      case "xiangling":Make(1,60,halt:false);return;
    }
    if(j!=0)return;
    switch(id){
      case "aetheranemo" or "lumineanemo":Make(2);break;
      case "aethergeo" or "luminegeo":Make(3,0,.33);break;
      case "aetherdendro" or "luminedendro":Make(2,18,.5);break;
      case "aloy":Make(5);break;
      case "alyosha" or "mavuika" or "nicole":Make(5,30);break;
      case "chongyun" or "xinyan":Make(4,12);break;
      case "citlali" or "prune":Make(5,18,halt:false);break;
      case "ororon":Make(3);break;
      case "xiao":
        FirstResponse(g,hit,Steps(g,g.Test(Is(g,MaskHarvest)),g.Cmd("skillParticle","生成风元素微粒","风轮两立",3,configure:n=>n.Element="anemo")));
        break;
      case "gorou":Make(2,12);break;
      case "mika":Make(4);break;
      case "kaveh":Make(2,12,halt:false);break;
      case "lynette":Make(4,36);break;
      case "neuvillette":Make(4,18);break;
      case "sucrose":Make(4,24,halt:false);break;
      case "thoma":Make(3,18,.5);break;
      case "varesa":Make(2,0,.5);break;
      case "varka":Make(6,18);break;
    }
  }
}
