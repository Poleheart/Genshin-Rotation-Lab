namespace Rotation;

// These traits are independent sources in the workshop, with no inherited
// prototype. All inputs remain editable on each copy.
sealed partial class AtomicActors {
  static BlueprintNode RevelationEnabled(SkillCanvas g,bool expose=true){
    var supplied=g.Op("gt",g.Query("hasStartArg","revelation"),g.Const(0));
    var setting=g.Choose(supplied,g.Query("startArg","revelation","角色参数 · 启示强化"),
      expose?Expose(g,"启示强化（0 关闭，1 开启）",1):g.Const(1),"优先采用角色参数");
    return g.Op("gt",setting,g.Const(0),"启示强化已启用");
  }
  static bool IsTraveler(string id)=>id.StartsWith("aether",StringComparison.Ordinal)||id.StartsWith("lumine",StringComparison.Ordinal);
  static string TeamFeature(string id)=>id switch{
    "charlotte" or "chevreuse" or "clorinde" or "escoffier" or "emilie" or "freminet" or "navia" or "lyney" or "neuvillette" or "lynette" or "wriothesley" or "sigewinne"=>"arkhe",
    "aino" or "columbina" or "flins" or "illuga" or "ineffa" or "jahoda" or "lauma" or "zibai" or "linnea" or "nefer"=>"moonsign",
    "albedo" or "klee" or "venti" or "sucrose" or "durin" or "fischl" or "mona" or "nicole" or "prune" or "razor" or "varka"=>"hexerei",
    _=>null
  };
  static string FeatureTitle(string key)=>ActorOps.FeatureLabels[Array.IndexOf(ActorOps.Features,key)];
  static string TraitScope(string id)=>id switch{
    "sangonomiyakokomi"=>"含庙算无遗。",
    "tartaglia"=>"含诸武精通。",
    "diluc"=>"含第一命按目标生命值增伤。",
    "razor"=>"第二命按目标生命值分别修正直接命中与月、星反应的个人贡献暴击率。",
    "yelan"=>"含队伍元素种类对生命值的加成。",
    "baizhu"=>"含按场上角色生命值切换的治疗及草伤加成。",
    "jean"=>"含顺风而行的命中抽样与全队治疗。",
    "kamisatoayaka"=>"特殊冲刺、附魔、重击追踪、冰华、霜灭、两项战斗天赋与六层命座。重击以首个敌人为中心，敌人优先，场上战斗物件补位，共至多五个目标。",
    "klee"=>"含爆裂火花抽样、重击体力与快照消耗、暴击全队回能。",
    "yanfei"=>"含丹火印、重击范围与体力、元素战技与爆发、两项战斗天赋和六命座。退场或倒下时清除丹火印与灼灼，已创建的护盾仍可保护下一名角色。",
    "kinich"=>"环绕射击、死角转向与夜魂恢复、加持期间抗打断、回猎贯鳞炮、阿乔龙息、猎人心得与弹射。",
    "qiqi"=>"寒病鬼差按施放时属性回复生命、追击与产球，度厄真符逐敌人治疗与降攻，六命复苏与冷却独立于魔女的谕示和星反应增益。",
    "zhongli"=>"含炊金馔玉的普通攻击附加值。",
    "dehya"=>"含净焰剑狱协同和分担、熔金铸躯、赤鬃之血分十次结算、崇诚之真低血量恢复、炽鬃拳与连打加速、跳跃取消及命座延长。",
    "clorinde"=>"含夜巡、驰猎、贯夜、始基力、生命之契增益与夜巡期间的治疗转契。",
    "fischl"=>"含奥兹召唤、重新定位与快照、爆发提前换人、噬星魔鸦、断罪雷影与命座协同。瞄准填 oz=1 射向奥兹，圣裁之雷范围暂用断罪雷影半径。",
    "linnea"=>"含前台月兆队员与自身的防御力转精通。",
    "flins"=>"含攻击力转精通与第四命攻击力、转化上限。",
    "alhaitham"=>"含点按与长按战技、直接下落、爆发、琢光镜与光幕攻击、产球、固有天赋和六级命之座。殊境的两项倍率均按元素爆发等级读取。",
    "charlotte"=>"含按其他队员所属地区计算的治疗与冰伤加成。",
    "mavuika"=>"含夜魂迸发后的攻击力提升。",
    "xilonen"=>"含刃轮巡猎、源音采样、夜魂迸发与豹烈律动。",
    "freminet"=>"佩伊刻计逐阶压力、普通攻击与元素战技共用碎冰加压、潜猎重置、霜寒、灵息之刺、反应强化与命座。",
    "wanderer"=>"优风倾姿、空居力、元素转化、空中普通攻击与重击、倾落、霞幕倾松风、式乐五番及落地。第三段逐击检查优风倾姿，贴身同帧可设 point_blank=1。",
    "ifa"=>"空天疾护、点按和长按秘药弹、全队治疗与反应加成、六命连射、空中冲刺与定向抬升、退出后下落和复合镇静域逐目标转化。固缚风场牵引可移动目标，四命延长到三秒。",
    "varesa"=>"含夜魂迸发后的两层独立攻击力提升，飞踢后夜魂加持下的普通攻击和重击、冲撞与追击。含两种下落起手、夜魂消耗与获取、极限驱动、追加飞踢和命之座。长按战技支持指定突驰烈进帧数、一命减耗与逐击抗打断。平地持续消耗按估算。",
    "wriothesley"=>"含寒烈的惩裁、检偿之敕、斥逐·凌跃拳、冲刺续段、启示强化与命之座。",
    "varka"=>"含狂飙突进、队伍元素转化、每秒攻击力采样、风帜、四风将起和强化重击共用独立次数、六命交替免消耗。",
    "mona"=>"泡影、逐目标星异、魔导秘仪、自动重击、水中幻愿点按和长按、虚实流动、每秒充能转水伤。",
    "aetheranemo" or "lumineanemo"=>"含默认剧情属性、裂空之风。",
    "aethergeo" or "luminegeo"=>"含默认剧情属性、狂乱的崩岩。",
    "aethercryo" or "luminecryo"=>"含默认剧情属性、攻击力转精通。",
    _ when IsTraveler(id)=>"含本地默认开启的三项剧情属性加成。",
    _=>""
  };
  static void TeamSprint(SkillCanvas g,BlueprintNode entry){
    var p=new AtomicEffects(g);
    var live=g.Op("gt",p.Actor("hpRatio"),g.Const(0),"天赋持有者仍存活");
    var cost=g.N("constructMod","冲刺体力消耗降低",n=>{
      ModSignature.Select(n,ModSignature.Stamina);
      n.Modifier.CostGroup="utility-dash";n.Modifier.Sample="live";n.Tags="dash";
    });
    g.Data(p.Percent(-20,"冲刺消耗降低 20%"),cost);
    g.Data(live,cost,"gate");
    var bind=g.N("bindMod","全队共享 · 同类天赋不叠加",n=>{
      n.Text="mount";n.Who="team";n.ProviderScope=true;n.Key="冲刺消耗降低";n.Allowed=[];
    });
    g.Wire(cost,bind,ModifierNodes.AddSlot(bind,"冲刺体力消耗"),"effect");
    g.Wire(entry,bind);
  }
  void Inherent(J pkg){
    void Attach(string slot,BlueprintDoc doc){
      ActorLayout.Definition(pkg,slot)["name"]=doc.Name;
      BindSource(pkg,slot,doc);
    }
    void Passive(string slot,string title,Action<AtomicEffects> build){
      var p=new AtomicEffects(title,true);
      build(p);Attach(slot,p.Graph());
    }
    if(id is not ("nefer" or "lauma" or "columbina" or "albedo")&&TeamFeature(id) is string feature){
      var title=FeatureTitle(feature);
      var g=new SkillCanvas(title);
      var init=g.Entry("角色初始化","init");
      var enable=g.Cmd("skillEnable",title,feature);
      if(id=="razor"){
        // The sprint passive remains available without the witch's homework.
        var both=g.N("skillSequence","魔导身份与奔狼体力天赋分别生效");
        g.Wire(init,both);g.Wire(both,If(g,AstralWitch(g),"完成魔女的课业",enable),"in","first");
        TeamSprint(g,both);
      }else if(id is "sucrose" or "durin" or "prune" or "fischl" or "varka"){
        g.Wire(init,If(g,AstralWitch(g),"完成魔女的课业",enable));
      }else if(id=="nicole"){
        var done=g.Op("or",g.Op("eq",g.Query("hasStartArg","hexerei"),g.Const(0)),g.Op("gt",g.Query("startArg","hexerei"),g.Const(0)));
        g.Wire(init,If(g,done,"完成魔女的课业",enable));
      }
      else if(id=="klee")BoomRite(g,init,enable);
      else if(id=="venti")OdeMagic(g,init,enable);
      else if(id=="mona")AstrologerInnate(g,init,enable);
      else if(id is "flins" or "zibai" or "ineffa" or "linnea"){
        bool crystal=id is "zibai" or "linnea";
        string key=crystal?"lunarcrystallize":"lunarcharged";
        string label=crystal?"月结晶":"月感电";
        var value=id=="zibai"?g.Query("def"):crystal?new AtomicEffects(g).NonExtraTotal("def"):g.Query("atk");
        var bonus=g.Op("min",Scale(g,value,.00007,"每 100 点提高 0.7%"),g.Const(.14),"上限 14%");
        BlueprintNode Boost(string tag)=>g.Cmd("skillBaseBonus",ActorOps.Filters[tag]+"基础伤害",label+" · "+tag,value:bonus,
          configure:n=>{n.Who="team";n.HitTag=tag;n.Duration=0;});
        g.Chain(init,enable,g.Cmd("skillEnable","启用"+label,key),Boost(key),Boost("direct"+key));
      }else g.Chain(init,enable);
      if(id=="chevreuse")TeamSprint(g,enable);
      if(id=="sigewinne")BubbleInnate(g);
      if(id=="chevreuse")LoadMusket(g);
      if(id=="linnea")LumiListener(g);
      if(id=="navia")RosulaInnate(g);
      if(id=="wriothesley")WardenInnate(g,enable);
      if(id=="fischl")OzMagic(g,enable);
      if(id=="ineffa")BirgittaListener(g);
      if(id=="illuga")SongListener(g);
      Attach("innate",g.Layout());
    }
    if(id is "kaedeharakazuha" or "kaeya" or "shikanoinheizou"){
      var g=new SkillCanvas("队伍冲刺体力消耗降低");
      TeamSprint(g,g.Entry("角色初始化","init"));
      Attach("innate",g.Layout());
    }
    if(IsTraveler(id))Journey(pkg);
    if(id=="hutao"){
      ButterflyTraits(pkg);
      Passive("a4","血之灶火",p=>{
        var low=p.Op("le",p.Actor("hpRatio"),p.Percent(50,"生命值门槛"),"生命值不高于一半");
        p.Define(ModSignature.Panel,"pyro%",p.Percent(33,"火元素伤害加成"),low);
      });
    }
    if(id=="xingqiu")Passive("a4","虚实工笔",p=>p.Panel("hydro%",20));
    if(id=="kukishinobu")Passive("a1","破笼之志",p=>{
      var low=p.Op("le",p.Actor("hpRatio"),p.Percent(50,"生命值门槛"),"生命值不高于一半");
      p.Define(ModSignature.Panel,"heal",p.Percent(15,"治疗加成"),low);
    });
    if(id=="razor")Passive("a4","饥饿",p=>{
      var threshold=p.Op("multiply",p.Actor("maxEnergy"),p.Percent(50,"能量门槛"),"一半元素能量");
      p.Define(ModSignature.Panel,"er",p.Percent(30,"元素充能效率提升"),p.Op("lt",p.Actor("energy"),threshold,"处于低能量"));
    });
    if(id=="neuvillette")Passive("a4","至高仲裁的纪律",p=>{
      p.ConvertedAttribute();
      var above=p.Op("subtract",p.Actor("hpRatio"),p.Percent(30,"起点"),"超出部分");
      var gain=p.Op("multiply",above,p.Percent(60,"转化率"),"水元素伤害加成");
      var bonus=p.Op("min",p.Op("max",gain,p.Number(0,"下限"),"不低于零"),p.Percent(30,"上限"),"限制增伤");
      p.Define(ModSignature.Panel,"hydro%",p.AsPercent(bonus),null,true);
    });
    if(id=="alyosha")Passive("a4","元素充能效率转战技与爆发伤害",p=>{
      var factor=p.Op("multiply",p.Actor("stat","er"),p.Percent(35,"转化率"),"伤害加成");
      var gain=p.AsPercent(p.Op("min",factor,p.Percent(70,"加成上限"),"限幅"));
      p.Define(ModSignature.Attack,"dmg%",gain,p.Tag("skill","hold","burst"),true);
    });
    if(id is "kirara" or "aetherdendro" or "luminedendro"){
      bool hp=id=="kirara";
      Passive("a4",hp?"应时惑目之灵":"繁庑的丛草",p=>{
        var basis=p.Actor(hp?"maxHP":"em");
        foreach(bool skill in new[]{true,false}){
          var mul=hp?(skill?.0004:.0003):(skill?.15:.1);
          var val=p.AsPercent(p.Op("multiply",basis,p.Percent(mul,"转化率"),"伤害加成"));
          p.Define(ModSignature.Attack,"dmg%",val,skill?p.Tag("skill","hold"):p.Tag("burst"),true);
        }
      });
    }
    if(id=="lyney")Passive("a4","完场喝彩",p=>p.PyroOvation());
    if(id=="sangonomiyakokomi")Passive("innate","庙算无遗",p=>{p.Panel("heal",25);p.Panel("cr",-100);});
    if(id is "diluc" or "razor"){
      var high=id=="diluc";
      var slot=ActorLayout.AddCons(pkg,high?1:2);
      Passive(slot,high?"第一命 · 高生命值增伤":"第二命 · 低生命值暴击率",p=>{
        var threshold=p.Percent(high?50:30,"目标生命值比例门槛");
        var met=p.Op(high?"gt":"lt",p.Enemy("hpRatio"),threshold,high?"生命值高于门槛":"生命值低于门槛");
        var gate=p.All(p.Enemy("healthPool"),met);
        p.Attack(high?"dmg%":"cr",high?15:10,0,gate);
        if(!high)p.Define(ModSignature.Contributor,"cr",p.Percent(10,"第二命 · 反应贡献暴击率"),gate);
      });
    }
    if(id=="yanfei")Passive(ActorLayout.AddCons(pkg,2),"最终解释权",p=>{
      var low=p.Op("lt",p.Enemy("hpRatio"),p.Percent(50,"目标生命值比例门槛"),"低于一半");
      p.Attack("cr",20,0,p.All(p.Tag("charge"),p.All(p.Enemy("healthPool"),low)));
    });
    if(id=="yelan")Passive("a1","猜先有方",p=>{
      var types=p.Team("distinct","element","队伍中不同元素的数量");
      var all=p.Op("ge",types,p.Number(4,"四种元素"),"达到四种元素");
      var scale=p.Op("multiply",types,p.Percent(6,"每种元素的提升"),"按种类提高生命值");
      p.Define(ModSignature.Panel,"hp%",p.AsPercent(p.When(all,p.Percent(30,"四种元素时"),scale,"生命值加成")),null,true);
    });
    if(id=="baizhu")Passive("a1","五运终天",p=>{
      var hp=p.ActiveStat("hpRatio","场上角色的生命值比例");
      var threshold=p.Percent(50,"生命值分界");
      p.Define(ModSignature.Panel,"heal",p.Percent(20,"治疗加成"),p.Op("lt",hp,threshold,"低于一半"));
      p.Define(ModSignature.Panel,"dendro%",p.Percent(25,"草元素伤害加成"),p.Op("ge",hp,threshold,"不低于一半"));
    });
    if(id=="ifa"){
      var pulse=new AtomicEffects("夜魂迸发 · 元素精通提升",false);
      pulse.Timed(pulse.Listen("nightsoulBurst"),"元素精通提升",600,ModSignature.Panel,"em",pulse.AsAmount(pulse.Number(80,"元素精通")));
      Attach("a4",pulse.Graph());
    }
    if(id=="varesa"){
      var pulse=new AtomicEffects("英雄，二度归来！",false);
      pulse.Timed(pulse.Listen("nightsoulBurst"),"攻击力提升",720,ModSignature.Panel,"atk%",pulse.Percent(35,"每层攻击力提升"),count:2);
      Attach("a4",pulse.Graph());
      FieryTraits(pkg);
    }
    if(id=="mavuika"){
      const string title="夜魂迸发 · 攻击力提升";
      var pulse=new AtomicEffects(title,false);
      pulse.Timed(pulse.Listen("nightsoulBurst"),title,600,ModSignature.Panel,"atk%",pulse.Percent(30,"提升比例"));
      Attach("a1",pulse.Graph());
    }
    if(id=="charlotte")Passive("a4","多样性调查",p=>{
      var country=p.Team("sum","region","枫丹角色人数");country.Stat="fontaine";
      var allies=p.Op("subtract",country,p.Number(1,"自身"),"其他枫丹角色人数");
      var rest=p.Op("subtract",p.Team("count","element","队伍人数"),country,"非枫丹角色人数");
      p.Define(ModSignature.Panel,"heal",p.AsPercent(p.Op("multiply",allies,p.Percent(5,"每位队友的治疗加成"),"治疗加成")),null,true);
      p.Define(ModSignature.Panel,"cryo%",p.AsPercent(p.Op("multiply",rest,p.Percent(5,"每位队友的冰伤加成"),"冰元素伤害加成")),null,true);
    });
    if(id=="varka")MarchTraits(pkg);
    if(id=="nilou")Passive(ActorLayout.AddCons(pkg,6),"生命值上限提高暴击与暴击伤害",p=>{
      p.ConvertedAttribute();
      var part=p.Op("divide",p.NonExtraTotal("hp"),p.Number(1000,"每档生命值"),"每千点生命值");
      void Convert(string field,double step,double cap){
        var amount=p.Op("multiply",part,p.Percent(step,"每档增益"),"按生命值换算");
        p.Define(ModSignature.Panel,field,p.AsPercent(p.Op("min",amount,p.Percent(cap,"增益上限"),"限制增益")),null,true);
      }
      Convert("cr",.6,30);Convert("cd",1.2,60);
    });
    if(id is "flins" or "aethercryo" or "luminecryo")Passive("a4",id=="flins"?"幽焰的呢喃":"通明的冽冰",p=>{
      p.ConvertedAttribute();
      var scale=p.Percent(8,"转化比例");var cap=p.Number(160,"转化上限");
      if(id=="flins"){
        var upgraded=p.Op("ge",p.Actor("cons"),p.Number(4,"命之座门槛"),"已解锁第四命");
        scale=p.When(upgraded,p.Percent(10,"四命比例"),scale,"当前转化比例");
        cap=p.When(upgraded,p.Number(220,"四命上限"),cap,"当前转化上限");
      }
      var gain=p.Op("multiply",p.NonExtraTotal("atk"),scale,"攻击力转化元素精通");
      p.Define(ModSignature.Panel,"em",p.AsAmount(p.Op("min",gain,cap,"限制转化上限")),null,true);
    });
    if(id=="flins"){
      var slot=ActorLayout.AddCons(pkg,4);
      Passive(slot,"第四命 · 攻击力提升",p=>p.Panel("atk%",20));
      var g=new SkillCanvas("月感电伤害擢升");
      BlueprintNode Rise(string tag,string recipient,BlueprintNode amount)=>g.Cmd("skillElevation",ActorOps.Filters[tag]+"擢升","月感电擢升",value:amount,
        configure:n=>{n.Who=recipient;n.HitTag=tag;n.Duration=0;});
      var own=g.Const(.35,"自身月感电擢升");
      var moon=g.Choose(MoonsignFull(g),g.Const(.1),g.Const(0),"满辉 · 额外擢升");
      g.Chain(g.Entry("队伍初始化","init"),Rise("directlunarcharged","self",own),Rise("lunarcharged","self",own),
        Rise("directlunarcharged","team",moon),Rise("lunarcharged","team",moon));
      AddTalent(pkg,"c6",g);
    }
    if(id=="skirk"){
      var g=new SkillCanvas("诸武相授");
      var water=g.Op("gt",new AtomicEffects(g).Population("hydro"),g.Const(0));
      var only=g.Op("eq",ColdTeam(g),Count(g,"team"),"全队仅有冰、水元素");
      g.Chain(g.Entry("队伍初始化","init"),g.Test(g.Op("and",water,only),"队伍中同时拥有冰、水元素"),Upgrade(g,"team.skill",1));
      Attach("innate",g.Layout());
    }
    if(id=="tartaglia"){
      var g=new SkillCanvas("诸武精通");
      g.Chain(g.Entry("队伍初始化","init"),Upgrade(g,"team.attack",1));
      Attach("innate",g.Layout());
    }
  }
  void Finisher(SkillCanvas root){
    if(id=="chongyun"){ChongFinish(root);return;}
    bool wind=id is "aetheranemo" or "lumineanemo";
    if(!wind&&id is not ("aethergeo" or "luminegeo"))return;
    string title=wind?"裂空之风":"狂乱的崩岩";
    var frame=(wind?19:18)+(id.StartsWith("lumine",StringComparison.Ordinal)?2:0);
    var sub=root.Cue("finisher",title,frame,true,"asc","固有天赋");
    var hit=Shot(sub,title,wind?"anemo":"geo","normal",sub.Const(.6,"攻击力倍率"),radius:wind?1:2.4,primary:wind);
    if(wind)sub.Doc.Groups.Single(x=>x.Id=="finisher").Nodes.Single(n=>n.Type=="skillDamage").StrikeKind="slash";
    else{
      sub.Doc.Groups.Single(x=>x.Id=="finisher").Nodes.Single(n=>n.Type=="skillRange").OffsetY=1.2;
      StrikeNodes.Show(hit,"blunt");sub.Wire(Part(sub,"skillBlunt","钝击"),hit,"blunt","setting");
      StrikeNodes.Show(hit,"poise");sub.Wire(Part(sub,"skillPoise","削韧",n=>n.Value=13.5),hit,"poise","setting");
    }
    root.Resource(wind?PalmBlade:RockEnd,1);
    var ready=Is(sub,wind?PalmBlade:RockEnd);
    If(sub,ready,"普攻末段触发",hit);
  }
}

sealed partial class AtomicEffects {
  internal BlueprintNode ActiveStat(string key,string title){
    var active=g.N("objects","场上角色",n=>n.Text="active");
    var value=g.N("summarize",title,n=>{n.Text="max";n.Key=key;});
    g.Wire(active,value,"objects","objects");
    return value;
  }
  internal BlueprintNode NonExtraTotal(string stat){
    var factor=Op("add",Number(1,"基础比例"),Actor("nonExtra",stat+"%"),"属性倍率");
    var total=Op("multiply",Actor("nonExtra","base_"+stat),factor,"基础属性乘倍率");
    return Op("add",total,Actor("nonExtra",stat),BlueprintPane.StatName(stat)+"（排除二次转化）");
  }
}
