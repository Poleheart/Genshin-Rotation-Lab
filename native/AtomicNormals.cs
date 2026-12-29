namespace Rotation;

// The catalog data is consumed only in the authoring UI. Each slot has its
// own graph, copied tables, target geometry, motion and timestamped requests.
sealed partial class AtomicActors {
  sealed record HitData(string Element,string Kind,string ICD,string Shape,string Center,int At,int Snapshot,int Delay,int Windup,
    int Callbacks,double X,double Y,double Width,double Length,double Angle,double Factor,double Halt,double Poise,double Units,
    List<double> Rate,bool Defense,bool NoInfusion,bool Deployable,bool Travel,string Scaling=null,
    bool AsNormal=false,bool TravelSnapshot=false,string Polarity=null,bool HeadshotOnly=false,string IcdTag=null,string IcdGroup=null,bool Nightsoul=false,List<double> ExtraRate=null,string ExtraScale=null,double Rotation=0,double IgnoreDefense=0,
    string Attack=null,bool Single=false,bool OtherRank=false,int Row=0,bool PlungeImpact=false,bool NoImpulse=false);
  sealed record StepData(int Length,int Queue,Dictionary<string,int> Frames,bool Speed,List<HitData> Hits,
    int Cost=0,string Gate=null,Dictionary<string,Dictionary<string,int>> Shifts=null,List<string> Normalized=null,bool Preferred=false,string Origin=null);
  sealed record Combo(List<StepData> Steps,int Con,List<int> Support,int Charges);
  static readonly Lazy<Dictionary<string,Combo>> combos=new(()=>{
    using var data=typeof(AtomicActors).Assembly.GetManifestResourceStream("Rotation.AtomicNormals.json");
    return JsonSerializer.Deserialize<Dictionary<string,Combo>>(data);
  });
  internal static void AddNormals(Action<AtomicCatalog.Recipe> add){
    foreach(var (key,combo) in combos.Value){
      int count=combo.Steps.Count,hits=combo.Steps.Sum(p=>p.Hits.Count);
      string scope=$"常规普攻 · {AtomicGrowth.Title(key,0)}，{count} 段 {hits} 击。";
      scope+=AdditionalScope(key)+SpellScope(key);
      if(TeamFeature(key) is string feature)scope+=FeatureTitle(feature)+"。";
      scope+=TraitScope(key);
      if(combo.Con>0)scope+="含 "+combo.Con+" 命普通攻击等级提升。";
      scope+=ContactScope(key,combo);
      if(key=="aloy")scope+="线圈、冰驰、战斗覆盖与强力攻击。六个「异界之星」均未解锁，无命座加成。";
      if(key=="nefer")scope+="蛇行、幻戏、闪避衔接、影舞、诳言之核、伪秘之帷与草露。";
      if(key is "aetherhydro" or "luminehydro")scope+="水纹剑的点按、长按和持续耗血，四命护盾、冲刺拾取源水之滴、扬水制流按施放方向每 30 帧检查一次，接触半径可用 bubble_radius 指定，单位厘米。";
      if(key=="kachina")scope+="冲天转转、搭乘冲击、夜魂消耗、超级钻钻领域、结晶晶片拾取和护盾反击。";
      if(key=="mualani")scope+="踏鲨破浪、夜魂加持、浪势充能与猎物标记、鲨鲨飞弹、豚豚球和爆瀑飞弹。";
      if(key=="dahlia")scope+="点按与长按定位雾雨秘迹，敌人接触引爆，队员在范围内用 J 触发弹起。含水元素护盾、祝颂、攻速和复苏。";
      if(key=="kamisatoayato")scope+="镜花水影、浪闪、三段瞬水剑、水囿的目标标记和随机落点。";
      if(key=="sigewinne")scope+="弹跳水疗法、两级蓄力、拾取源水之滴、生命之契、静养和过饱和心意注射。";
      if(key=="sangonomiyakokomi")scope+="化海月的周期治疗与续期、仪来羽衣、真珠御呗、一命游鱼、二命增疗、四命回能与六命水伤。";
      if(key=="baizhu")scope+="游丝徵灵的弹射与治疗、无郤气护盾、气脉、木运之岁、二命追击与六命护盾。";
      if(key=="yelan")scope+="络命丝长按疾走、抗打断、标记与破局、玄掷玲珑协同、妙转随心、二命水箭、四命生命值提升和六命特殊破局矢。";
      if(key=="xingqiu")scope+="近身水附着、剑雨连携、逐轮水剑数量、减抗与回能。雨帘剑的减伤快照、抗打断、破碎间隔、重帘留香和生水要诀。";
      if(key=="sucrose")scope+="扩散精通、风灵牵引与定点转化、魔导秘仪与第四命冷却缩短。";
      if(key=="columbina")scope+="引力涟漪、引力干涉、月之领域、月露涤荡与山月草露。";
      if(key=="lauma")scope+="灵使形态、霜林圣域、月咏与苍色祷歌。";
      if(key=="neuvillette")scope+="源水之滴、普通重击、衡平推裁、提前结束、旋转扫射、遗龙之荣和六命洪流。旋转以周围 15 米圆形近似。可跨角色吸收源水之滴。指定段数提前结束后先接战技、爆发、冲刺或跳跃。";
      if(key=="barbara")scope+="旋律之环的治疗、近身与自身水附着，重击回能、全队治疗和六命复苏。";
      if(key is "barbara" or "sucrose" or "tartaglia")scope+="专属冲刺衔接。";
      if(key=="ningguang")scope+="左右手与转身动作、星璇、璇玑屏、天权崩玉和屏内宝石快照。穿屏按冲刺近似。四命随璇玑屏创建和碎裂生效，附近前台角色七种元素抗性提高 10%，半径暂按 5 米。";
      if(!AtomicCatalog.Reviewed(key))scope+="战斗条款与特殊手法仍在逐项复核。";
      add(new("actor",key,scope,true,[],()=>new AtomicActors(key).Normals(combo)));
    }
  }
  // A normal sprint keeps the engine's stamina debit and consecutive-dash
  // cooldown. Only the action's cancel table and label belong in the graph.
  internal static SkillCanvas WalkMotion(int beforeSkill=1){
    var g=new SkillCanvas("行走");
    var f=Param(g,"f","行走帧数","行走持续帧数。未填时行走 1 帧。",1);
    var frames=g.Op("max",f,g.Const(1),"至少行走一帧");
    var skill=beforeSkill==1?frames:g.Op("max",frames,g.Const(beforeSkill),"行走后接战技");
    var after=ActorOps.ActionNames.Keys.ToDictionary(k=>k,k=>k=="skill"?beforeSkill:1);
    var motion=g.Motion(1,after);
    g.Data(frames,motion,"queue");
    g.Data(g.Op("max",skill,g.Const(2),"动作总帧"),motion,"length");
    foreach(var key in after.Keys)g.Data(key=="skill"?skill:frames,motion,"after_"+key);
    var start=g.Cue("start","开始行走",0,false,"movement","移动");
    PhaseMark(start,"行走");
    return g;
  }
  void SprintCancels(J pkg){
    void Set(int length,int queue,Dictionary<string,int> after){
      var g=new SkillCanvas("冲刺");
      g.Motion(queue,after);
      var step=g.Cue("start","开始冲刺",0,false,"movement","移动");
      PhaseMark(step,"冲刺");
      Bind(pkg,"dash",g,length);
    }
    switch(id){
      case "barbara":Set(21,1,new(){["swap"]=20,["skill"]=2,["burst"]=1,["charge"]=20});break;
      case "sucrose":Set(24,1,new(){["skill"]=1,["burst"]=1});break;
      case "tartaglia":Set(19,3,new(){["skill"]=3});break;
    }
  }
  // These attacks can return to idle before the normal counter expires.
  // The table includes a five-frame windup on N1 only. Recompute it from
  // the current animation on every input, outside attack-speed scaling.
  static void NormalWindup(SkillCanvas g,BlueprintNode motion,StepData p,BlueprintNode lead,int included){
    motion.Timing.Speed=false;
    BlueprintNode WithLead(BlueprintNode frames)=>g.Op("add",frames,lead,"加上本次前摇");
    g.Data(WithLead(g.Const(p.Length-included)),motion,"length");
    g.Data(WithLead(g.Const(p.Queue-included)),motion,"queue");
    var timings=new Dictionary<int,BlueprintNode>();
    foreach(var key in ActorOps.ActionNames.Keys){
      int frame=p.Frames.GetValueOrDefault(key,p.Length);
      motion.Timing.Cancel.TryAdd(key,frame);
      if(!timings.TryGetValue(frame,out var adjusted))
        timings[frame]=adjusted=WithLead(AdjustNormalTime(g,g.Const(frame-included)));
      g.Data(adjusted,motion,"after_"+key);
    }
  }
  async Task<J> Normals(Combo combo){
    var pkg=await AtomicGrowth.Create(id);
    pkg["actor"]["name"]=pkg["actor"]["name"].Str().Replace(" · 仅成长",id=="alhaitham"?" · 琢光镜":additions.Value.ContainsKey(id)?" · 常规动作":" · 常规普攻");
    ActorLayout.Resize(pkg,id=="xilonen"?4:id is "mavuika" or "cyno"?5:combo.Steps.Count);
    pkg["actor"]["charges"]=combo.Charges;
    for(int i=0;i<combo.Steps.Count;i++){
      var p=combo.Steps[i];string key="attack"+(i+1);
      var title=Title(0)+" · 第 "+(i+1)+" 段";
      var root=new SkillCanvas(title);
      if(id=="arlecchino")FlagInputs(root,"红死之宴",DebtC1);
      if(id=="chiori"){SilkInputs(root);root.Wire(root.Entry("普攻起手触发裁锦","begin"),Tailor(root));}
      if(id=="sangonomiyakokomi")PearlVars(root);
      if(id=="zhongli")FlagInputs(root,SteleGold);
      if(id=="emilie")AromaVars(root);
      if(id=="wriothesley")WardenInputs(root);
      if(id=="yoimiya")FestivalInputs(root);
      if(id=="yelan")DiceNormal(root);
      if(FlameTraveler)root.Resource(FlameC6,1);
      if(IceTraveler)ShardVars(root);
      if(id=="alhaitham")MirrorInputs(root,false);
      var first=i==0?additions.Value.GetValueOrDefault(id)?.GetValueOrDefault("first"):null;
      if(first!=null)p=p with{Frames=first.Frames,Shifts=first.Shifts};
      bool shun=id=="kamisatoayato"&&i<3;
      var motion=id=="skirk"?VoidBladeMotion(root,p,i):id=="chasca"&&i==0?SpiritNormal(root,p):id=="wanderer"?SkyMotion(root,p,i):id=="ifa"?TonicMotion(root,p,false):id=="linnea"?LumiNormal(root,p):id=="lanyan"?PinionNormal(root,p):id=="cyno"?PactMotion(root,p,i):id=="raidenshogun"?ShogunMotion(root,p,"normal",i):id=="clorinde"&&i<3?VigilMotion(root,p,i):id=="mavuika"?RideMotion(root,p,i):id=="xilonen"?RollerMotion(root,p,i):id=="kachina"?DrillMotion(root,p,i):id=="mualani"?SharkMotion(root,p,i):shun?ShunsuikenMotion(root,p,i):id=="tartaglia"?TideNormalMotion(root,p,i):root.Motion(p.Queue,new(p.Frames),p.Speed);
      if(id=="varka"){
        MarchValues(root);
        NormalWindup(root,motion,p,MarchWindup(root),i==0?5:0);
      }
      if(id=="chasca"&&i>0)NormalWindup(root,motion,p,SpiritWindup(root),0);
      if(id=="lauma"){HymnVars(root);root.Resource(SnowC6,1);}
      if(id=="venti"){FlagInputs(root,OdeExtra,OdeShred);root.Resource(OdeLong,2);}
      if(id=="sucrose")root.Resource(BreezeCount,999999);
      if(id=="alyosha"&&i==combo.Steps.Count-1)root.Resource(HunterStacks,2);
      if(id=="nahida")root.Resource(KarmaRequest,999999);
      if(id=="sethos")root.Resource(DuskContact,99999);
      if(id=="kamisatoayaka")FrostDeclarations(root,false);
      if(id=="durin")DragonInput(root,motion,p);
      if(id=="iansan"&&i==0)TrainingMotion(root,motion,p,true);
      if(id=="zibai")MoonPhaseInput(root,motion,i);
      if(id=="mona")AstralInputs(root);
      if(id=="qiqi")HeraldInputs(root);
      if(id=="flins")LanternInput(root);
      if(id=="freminet")PressureTiming(root,motion,p.Length,p.Queue,p.Frames,true);
      if(id=="danica")AnchorMotion(root,motion,p,i);
      if(id=="aratakiitto")OniNormal(root,motion,p,i);
      if(id=="hutao")ButterflyMotion(root,motion,i);
      if(id=="xiao")MaskMeleeStart(root);
      if(id=="diluc"&&i==0)root.Data(Has(root,SearingCombo),motion,"keepNormal");
      if(id=="varesa")FieryMotion(root,motion,p,i);
      if(id=="dehya")LionNormal(root,motion,p);
      if(id=="anastasya"){RoyalValues(root);RoyalMotion(root,motion,p,i);}
      if(i==0)motion.Timing.Support=[..combo.Support];
      if(id=="nilou")LotusTiming(root,motion,i,p);
      if(id=="kinich")HuntMotion(root,motion,p,i);
      if(i==0)NormalHints(root,motion);
      if(first!=null&&id is not ("wanderer" or "chasca" or "skirk" or "varka")){ConnectFrames(root,motion,p);motion.Timing.Normalized=first.Normalized?.ToList();}
      if(id=="ningguang")JadeMotion(root,motion,false);
      if(id=="yanfei")SealDeclarations(root);
      for(int j=0;j<p.Hits.Count;j++){
        var h=p.Hits[j];
        string note=p.Hits.Count==1?title:title+" · 第 "+(j+1)+" 击";
        if(id=="skirk"){VoidBlade(root,h,i,j,note);continue;}
        if(id=="wanderer"){SkyShot(root,h,i,j,note);continue;}
        if(id=="ifa"){TonicShot(root,h,note,false);continue;}
        if(id=="varka"){MarchNormal(root,h,i,j,note);continue;}
        if(id=="raidenshogun"){ShogunNormal(root,h,i,j,note);continue;}
        if(id=="hutao"){ButterflyNormal(root,h,i,j,note);continue;}
        if(id=="klee"){FireworkNormal(root,p,h,note,i,motion);continue;}
        var timed=p.Shifts?.ContainsKey("at"+j)==true;
        var g=root.Cue("hit"+(j+1),note,timed||shun?0:h.At,true,"hits","普攻 · 发射");
        if(id=="arlecchino"){MasqueStrike(g,h,i,note);continue;}
        if(id=="wriothesley"){WardenNormal(g,h,i,note);continue;}
        if(id=="noelle"){MaidBlow(root,g,h,i);continue;}
        var offsets=first==null?null:new TimingOffsets(g,p);
        var radius=id=="kaveh"?g.Choose(Has(g,Dome),g.Const(i==2?3.2:3.1),g.Const(h.Width),"天穹扩大普通攻击范围"):null;
        var snapshot=id=="chasca"&&i>0?g.Op("add",g.Const(h.Snapshot),SpiritWindup(g),"按本次前摇取样"):null;
        var launch=ActionHit(g,note,h,"normal","普通攻击",offsets,j,radius:radius,snapshotFrames:snapshot,coefficient:id=="anastasya"?RoyalPower(g):null);
        if(id=="venti")OdeArrows(g,h,launch);
        if(id=="alyosha"&&i==combo.Steps.Count-1)HunterContact(g,launch,true);
        if(id=="chasca"&&i==0)SpiritTap(g,h,launch);
        if(id=="linnea")g.Wire(g.Test(g.Op("not",Is(g,LumiFed)),"未投喂时射出箭矢"),launch);
        if(id=="lanyan")g.Wire(g.Test(g.Op("not",Is(g,PinionCast)),"常态普攻"),launch);
        if(id=="aratakiitto")OniBlow(g,launch,h,note,i);
        if(id=="cyno")PactNormal(g,i,j,launch);
        if(id=="emilie")launch=AromaMelee(g,launch,h,"normal");
        if(id=="yoimiya")FestivalShot(g,launch,p,j);
        if(id=="razor")WolfFollow(root,g,launch,h,i);
        if(id=="dehya")g.Wire(g.Test(g.Op("not",LionBoxing(g)),"常态普通攻击"),launch);
        if(id=="fischl")OzGaze(root,g,launch,h,offsets,j);
        if(id=="xiangling"&&i==4)PepperExplode(root,g,launch);
        if(IceTraveler)ShardMelee(g,launch,h,"normal");
        if(id=="durin")g.Wire(g.Test(g.Op("not",Is(g,DrakeRecast)),"不在战技接续中"),launch);
        if(id=="anastasya")RoyalNormal(g,i,j,launch);
        if(id=="mavuika")RideHit(g,i,j,launch);
        if(id=="iansan"&&i==0)SwiftFlight(g,launch,true);
        if(id=="zibai")MoonPhaseNormal(g,h,i,j,launch);
        if(id=="flins")LanternNormal(g,h,i,j,launch);
        if(id=="freminet")PersNormal(g,launch,h,i);
        if(id=="danica")AnchorNormal(g,i,j,launch,h);
        if(id=="varesa")FieryHit(g,i,h,launch);
        if(id=="xilonen")RollerOrNormal(g,i,j,launch);
        if(id=="kachina")DrillOrNormal(g,i,j,launch);
        if(id=="mualani")SharkBite(g,launch);
        if(id=="nilou")LotusDance(g,launch,true);
        if(id=="kinich")LoopShot(g,launch,i);
        if(shun)Shunsuiken(g,i,launch,h);
        if(id=="clorinde"&&i<3)VigilNormal(g,i,j,launch);
        if(id=="tartaglia")launch=TideNormal(g,i,launch);
        if(id=="sangonomiyakokomi"&&i==2)PearlFish(g,launch,h);
        if(id=="yelan")launch=Mastermind(g,launch,h);
        if(id=="lauma")launch=HymnNormal(g,launch,h);
        if(id=="sethos")launch=DuskNormal(g,launch,note,h);
        if(timed){
          var timer=g.Timer(h.At,"按前一动作调整出手帧",launch,"independentCharacter");
          offsets.Connect("at"+j,timer,"delay",h.At);
        }
      }
      if(i==combo.Steps.Count-1)Finisher(root);
      var move=pkg["actor"]["moves"][key];
      move["growth"]=0;move["ratio"]=0;move["units"]=0;move["pending"]=true;
      Bind(pkg,key,root,p.Length,elemental:p.Hits[0].Element!="physical");
    }
    if(id=="cyno")PactFinisher(pkg);
    if(id=="mavuika"){RideFinisher(pkg);RideMovement(pkg);}
    if(combo.Con>0){
      ActorLayout.AddCons(pkg,combo.Con);
      Plus(pkg,combo.Con,"attack");
    }
    Inherent(pkg);
    AdditionalMoves(pkg);
    SpellMoves(pkg);
    SprintCancels(pkg);
    if(id=="klee")TraitSwitch(pkg,"a4",SparkEnergy,SparkEnergy);
    if(id=="yanfei"){SealTraits(pkg);SealSpells(pkg);}
    if(id=="ningguang"){
      TraitSwitch(pkg,"a1",JadeCost,JadeCost);
      TraitSwitch(pkg,"c1",JadeArea,JadeArea);
      JadeTalents(pkg);JadeSkill(pkg);JadeBurst(pkg);
    }
    if(id=="kamisatoayaka")FrostMoves(pkg);
    if(id=="neuvillette")Judgement(pkg);
    if(id is "aetherhydro" or "luminehydro")TorrentSurge(pkg);
    if(id=="xilonen")RollerSkates(pkg);
    if(id=="kachina")GoGoTwirly(pkg);
    if(id=="mualani")Surfshark(pkg);
    if(id=="kamisatoayato")MirrorFlowers(pkg);
    if(id=="sigewinne")BubbleTreatment(pkg);
    if(id=="sangonomiyakokomi"){Kurage(pkg);PearlSix(pkg);}
    if(id=="tartaglia")FoulLegacy(pkg);
    if(id=="baizhu")Diagnosis(pkg);
    if(id=="barbara")Melody(pkg);
    if(id=="xingqiu")Rainscreen(pkg);
    if(id=="yelan")Lifeline(pkg);
    if(id=="columbina"){Ripple(pkg);MoonJump(pkg);}
    if(id=="lauma")FrostGleam(pkg);
    if(id=="nefer"){Senet(pkg);Phantasm(pkg);}
    if(id=="alhaitham"){
      MirrorTraits(pkg);MirrorCons(pkg);MirrorSkill(pkg);MirrorBurst(pkg);
    }
    if(TeamFeature(id) is string feature){
      var doc=pkg["sources"]["innate"];
      var grants=doc?["nodes"]?.AsArray().Where(n=>n["type"].Str()=="skillEnable"&&n["key"].Str()==feature).ToArray();
      if(grants?.Length!=1||!doc["links"].AsArray().Any(l=>l["to"]["node"].Str()==grants[0]["id"].Str()))
        throw new InvalidOperationException(id+" 的固有栏位需要一条有效的"+FeatureTitle(feature)+"开启路径。");
    }
    return pkg;
  }
  BlueprintNode ActionHit(SkillCanvas g,string title,HitData h,string tag,string category,TimingOffsets offsets=null,int index=0,BlueprintNode stored=null,
    BlueprintNode flightFrames=null,BlueprintNode coefficient=null,BlueprintNode weak=null,BlueprintNode flat=null,BlueprintNode snapshotFrames=null,BlueprintNode rate=null,bool keepCallbacks=false,BlueprintNode candidates=null,BlueprintNode offset=null,BlueprintNode radius=null,double shiftX=0,BlueprintNode offsetY=null,BlueprintNode offsetX=null,bool skipStats=false,BlueprintNode boxLength=null,double gadgetUnits=0,BlueprintNode elementChoice=null,BlueprintNode rotation=null,int targetLimit=0,BlueprintNode view=null,BlueprintNode fanAngle=null){
    if(h.Single)candidates??=Members(g,"primary");
    var range=g.N("skillRange",h.Shape switch{"box"=>"矩形范围","fan"=>"扇形范围",_=>"圆形范围"},n=>{
      n.Text=h.Shape;n.BoxW=h.Width;n.BoxL=h.Length>0?h.Length:1;n.Value=h.Angle>0?h.Angle:360;
      n.OffsetX=h.X;n.OffsetY=h.Y;n.Num=targetLimit;n.RotationDegrees=h.Rotation;
    });
    if(offset!=null){
      if(offset.Type=="skillSummonRead"&&shiftX==0)g.Wire(offset,range,"offsetX","x");
      else g.Data(shiftX==0?offset:g.Op("add",offset,g.Const(shiftX),"落点横偏移"),range,"offsetX");
      g.Wire(offset,range,"offsetY","y");
    }
    if(id=="xiao"&&tag is "normal" or "charge")MaskMeleeRange(g,range,h,tag=="charge");
    if(radius!=null)g.Data(radius,range,"width");
    if(fanAngle!=null)g.Data(fanAngle,range,"angle");
    if(boxLength!=null)g.Data(boxLength,range,"length");
    if(offsetY!=null)g.Data(offsetY,range,"offsetY");
    if(offsetX!=null)g.Data(offsetX,range,"offsetX");
    if(rotation!=null)g.Data(rotation,range,"rotation");
    if(id=="ningguang"&&tag=="normal"){
      var area=g.Choose(Is(g,JadeArea),g.Const(3.5),g.Const(.5),"一命 · 普攻范围");
      g.Data(area,range,"width");
    }
    var probe=Part(g,"skillProbe","判定命中");
    g.Wire(range,probe,"area","area");
    if(candidates!=null)g.Wire(candidates,probe,"objects","objects");
    if(view!=null)g.Wire(view,probe,"view","view");
    if(h.Center=="ownerImpact")g.Wire(Part(g,"skillCenter","命中时的前台角色",n=>n.Text="ownerImpact"),probe,"center","setting");
    if(h.Center=="target")g.Wire(Part(g,"skillCenter","以事件目标为中心",n=>n.Text="target"),probe,"center","setting");
    if(h.Center=="currentVictim")g.Wire(Part(g,"skillCenter","锁定当前遍历的单体目标",n=>n.Text="currentVictim"),probe,"center","setting");
    if(h.Center=="victim")g.Wire(Part(g,"skillCenter","只命中本次目标",n=>n.Text="victim"),probe,"center","setting");
    if(h.Center=="primary")g.Wire(Part(g,"skillCenter","主目标",n=>n.Text="primary"),probe,"center","setting");
    if(h.Center=="towardObject")g.Wire(Part(g,"skillCenter","以角色为起点，朝向来源实例",n=>n.Text="towardObject"),probe,"center","setting");
    if(h.Center=="object")g.Wire(Part(g,"skillCenter","来源实例位置",n=>n.Text="object"),probe,"center","setting");
    if(h.Center=="origin")g.Wire(Part(g,"skillCenter","锁定落点或事件位置",n=>n.Text="origin"),probe,"center","setting");
    if(h.Center=="fixed")g.Wire(Part(g,"skillCenter","场景原点",n=>n.Text="fixed"),probe,"center","setting");
    if(h.Center=="current")g.Wire(Part(g,"skillCenter","以当前命中或遍历对象为中心",n=>n.Text="current"),probe,"center","setting");
    var damage=Part(g,"skillDamage",title,n=>{
      n.HitTag=tag;n.Text=title;n.Arkhe=h.Polarity;n.Element=h.Element;n.Value=0;n.Scaling=h.Scaling;
      n.StrikeKind=h.Kind is "none" or "blunt"?null:h.Kind;
      n.IgnoreInfusion=h.NoInfusion;n.Deployable=h.Deployable;n.IgnoreDefense=h.IgnoreDefense;
    });
    if(FlameTraveler&&h.Element=="physical"&&(tag is "normal" or "charge" or "plunge"))FlameMelee(g,Part(g,"skillLabels","夜魂性质"),damage);
    else if(h.Nightsoul||h.PlungeImpact)g.Wire(Part(g,"skillLabels",h.PlungeImpact?"下落坠地":"夜魂性质",n=>{n.Nightsoul=h.Nightsoul;n.PlungeImpact=h.PlungeImpact;}),damage,"labels","setting");
    if(elementChoice!=null)g.Data(elementChoice,damage,"element");
    if(weak!=null)g.Data(weak,damage,"weakPoint");
    if(flat!=null)g.Data(flat,damage,"flat");
    if(id=="yanfei"&&tag=="charge")SealScaling(g,range,damage);
    else if(rate!=null)g.Data(rate,damage);
    else if(h.Rate.Count!=0){
      var talent=g.N("talent",category+"倍率",n=>n.Table=[..h.Rate]);
      if(IceTraveler&&tag is "normal" or "charge" or "plunge")talent=ShardConvert(g,damage,talent);
      g.Data(coefficient==null?talent:g.Op("multiply",talent,coefficient,"本次伤害倍率"),damage);
    }
    if(id=="chiori"&&tag=="normal"){
      var extra=Scale(g,g.Query("def"),2.35,"防御力的 235%");
      g.Data(g.Choose(AllTrue(g,HasAsc(g,1),Is(g,SilkC6)),extra,g.Const(0),"六命 · 普攻基础伤害附加值"),damage,"flat");
    }
    if(id=="zhongli"&&tag is "normal" or "charge" or "plunge"){
      var unlocked=Is(g,SteleGold);
      var extra=Scale(g,g.Query("hp"),.0139,"生命值上限的 1.39%");
      g.Data(g.Choose(unlocked,extra,g.Const(0),"炊金馔玉 · 普通攻击附加值"),damage,"flat");
    }
    var launch=Part(g,"skillLaunch","发射"+category);
    if(id=="nahida"&&tag is "normal" or "charge")g.Respond(launch,"contact",Steps(g,g.Test(TargetMark(g,KarmaMark)),g.Add(KarmaRequest,1)));
    if(id=="mona"&&tag is "normal" or "charge")AstralContact(g,launch,tag=="charge");
    if(id=="qiqi"&&tag is "normal" or "charge")HeraldContact(g,launch);
    if(id=="dori"&&tag=="normal")LampNormal(g,launch);
    if(tag=="normal")RollOnHit(g,launch);
    if(id=="kamisatoayaka"&&tag is "normal" or "charge")FrostOnHit(g,launch,tag=="charge");
    if(id=="beidou"&&tag is "normal" or "charge")TideExtra(g,launch);
    if(id=="sucrose"&&tag is "normal" or "charge")BreezeCountHit(g,launch);
    if(id=="sangonomiyakokomi"&&tag is "normal" or "charge")PearlHit(g,launch,range,damage,tag=="normal");
    if(id=="barbara"&&tag is "normal" or "charge")MelodyOnHit(g,launch,tag=="charge");
    if(id=="yanfei"&&tag=="normal")SealNormal(g,launch);
    if(id=="yanfei"&&tag=="charge")SealCritical(g,launch);
    if(id=="klee"&&tag=="charge")SparkHit(g,launch,damage);
    g.Wire(damage,launch,"damage","damage");g.Wire(probe,launch,"probe","probe");
    if(h.Units>0||h.ICD!="none"){
      var aura=Part(g,"skillAura","按伤害元素附着",n=>{n.Shared=true;n.Value=h.Units;});
      aura.GadgetUnits=tag=="skill"&&id=="sucrose"?2:gadgetUnits;
      if(tag=="charge"&&id=="xiao"){
        var icd=Part(g,"skillICD","傩面期间共用普通攻击冷却",n=>n.HitTag="charge");
        BlueprintNode Mode(string key)=>g.N("menuValue",ActorOps.Filters[key],n=>MenuCatalog.Configure(n,"skillICD/icd",key));
        g.Data(g.Choose(Has(g,Mask),Mode("normal"),Mode("charge")),icd,"icd");
        g.Wire(icd,aura,"icd","setting");
      }else if(tag=="normal"&&id is "aloy" or "yoimiya"){
        var stance=id=="aloy"?IceRush:EmberDance;
        var icd=Part(g,"skillICD",stance+" · 普攻附着",n=>n.HitTag="none");
        BlueprintNode Mode(string key,string name)=>g.N("menuValue",name,n=>MenuCatalog.Configure(n,"skillICD/icd",key));
        var mode=g.Choose(Has(g,stance),Mode("normal","普通攻击"),Mode("none","无附着冷却"),"强化期间共用普攻冷却");
        g.Data(mode,icd,"icd");g.Wire(icd,aura,"icd","setting");
      }else if(h.ICD!="none")g.Wire(Part(g,"skillICD","附着冷却",n=>{
        if(h.ICD=="pair"){n.Text="pair";n.IcdTag=h.IcdTag;n.IcdGroup=h.IcdGroup;}
        else n.HitTag=h.ICD;
      }),aura,"icd","setting");
      g.Wire(aura,launch,"aura","aura");
    }
    void Option(string port,BlueprintNode value){
      StrikeNodes.Show(launch,port);g.Wire(value,launch,port,"setting");
    }
    if(h.Kind=="blunt")Option("blunt",Part(g,"skillBlunt","钝击"));
    if(id=="xiao"&&(tag=="charge"||tag=="normal"&&h.At==4)){
      var config=Part(g,"skillHalt","傩面期间的命中停顿",n=>{n.Value=h.Halt;n.OffsetY=h.Factor;n.Shared=h.Defense;});
      g.Data(g.Choose(Has(g,Mask),g.Const(tag=="charge"?2.4:.6),g.Const(h.Halt)),config,"hitlag");
      Option("halt",config);
    }else if(h.Halt!=0||h.Factor!=0||h.Defense||h.HeadshotOnly)
      Option("halt",Part(g,"skillHalt","命中停顿",n=>{n.Value=h.Halt;n.OffsetY=h.Factor;n.Shared=h.Defense;n.HitWeakPoint=h.HeadshotOnly;}));
    if(h.Poise!=0||h.NoImpulse)
      Option("poise",Part(g,"skillPoise",h.NoImpulse?"无冲击":"削韧",n=>{n.Value=h.Poise;n.NoImpulse=h.NoImpulse;}));
    if(skipStats||snapshotFrames!=null||stored!=null||h.Snapshot>0||id is "alhaitham" or "xiao" or "hutao" or "kaveh" or "navia" or "aratakiitto"||h.TravelSnapshot||offsets?.Changes("snap"+index)==true){
      var snapshot=Part(g,"skillSnapshot","快照帧",n=>{n.Delay=h.Snapshot;n.SkipStats=skipStats;});
      if(id=="hutao"&&tag=="plunge")snapshotFrames=g.Choose(ButterflyActive(g),g.Const(h.Snapshot+1),g.Const(h.Snapshot),"彼岸蝶舞 · 下落攻击命中帧");
      if(stored!=null)g.Wire(stored,snapshot,"stored","stored");
      if(snapshotFrames!=null)g.Data(snapshotFrames,snapshot,"snapshot");
      else if(h.TravelSnapshot){
        var travel=Param(g,"travel","飞行帧数","在前摇结束后计入本次命中帧",h.Snapshot-h.Windup);
        var windup=offsets?.Changes("snap"+index)==true?offsets.Frame("snap"+index,h.Windup):g.Const(h.Windup,"前摇");
        g.Data(g.Op("add",windup,travel,"命中时取样"),snapshot,"snapshot");
      }else offsets?.Connect("snap"+index,snapshot,"snapshot",h.Snapshot);
      Option("snapshot",snapshot);
      if(id=="yoimiya"&&tag=="normal")FestivalSnapshot(g,snapshot);
      if(id=="aratakiitto"&&tag is "normal" or "charge" or "plunge")OniSnapshot(g,snapshot);
      if(id=="navia"&&tag is "normal" or "charge" or "plunge")RosulaSnapshot(g,snapshot);
      if(id=="kaveh"&&tag is "normal" or "charge" or "plunge")DomeSnapshot(g,snapshot);
      if(id=="hutao"&&tag is "normal" or "charge" or "plunge")ButterflySnapshot(g,snapshot);
      if(id=="xiao"&&tag is "normal" or "charge" or "plunge")MaskSnapshot(g,snapshot);
      if(id=="alhaitham")MirrorHit(g,snapshot,launch,tag);
      if(id=="ningguang")JadeMark(g,launch,snapshot,tag,index);
    }
    if(h.Delay>0||h.Travel||flightFrames!=null||snapshotFrames!=null||keepCallbacks){
      var flight=Part(g,"skillFlight","快照后延迟",n=>{n.Text="travel";n.Delay=h.Delay-h.Snapshot;n.KeepCallbacks=keepCallbacks;});
      if(flightFrames!=null)g.Data(flightFrames,flight,"delay");
      else if(h.Travel){
        var value=Param(g,"travel","飞行帧数","从攻击发出到命中的飞行帧数",h.Delay-h.Snapshot-h.Windup);
        if(h.Windup!=0)value=g.Op("add",g.Const(h.Windup,"前摇帧数"),value,"前摇与飞行时间");
        g.Data(value,flight,"delay");
      }else offsets?.Connect("flight"+index,flight,"delay",h.Delay-h.Snapshot);
      Option("flight",flight);
    }
    return launch;
  }
}
