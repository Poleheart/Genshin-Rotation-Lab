namespace Rotation;

// Id is the stable wire name. Labels, units and the inspector share one
// declaration. Values in a connected input stay untouched in the saved node.
sealed record ParameterField(string Id,string Label,Func<double> Get,Action<double> Set,
    double Min,double Max,bool Integer=false,string[] Choices=null,bool Flag=false,string[] Keys=null){
  internal bool Accepts(double v)=>double.IsFinite(v)&&v>=Min&&v<=Max&&(!Integer||v==Math.Truncate(v))&&
    (Choices==null||v==Math.Truncate(v)&&v>=0&&v<Choices.Length);
  internal PortType Type=>Flag?PortType.Boolean:PortType.Number;
  internal string Options=>Choices==null?"":string.Join("　",Choices.Select((label,i)=>i+" "+label));
  internal string Display=>Choices!=null&&Get()>=0&&Get()<Choices.Length?Choices[(int)Get()]:Blueprint.Fmt(Get());
}
static partial class ParameterFields {
  // An old effect may legitimately be named "extra", "policy" or "duration".
  // Keep public slot keys stable and isolate only the colliding setting.
  const string Separate="setting.";
  internal static string Canonical(string id)=>id?.StartsWith(Separate,StringComparison.Ordinal)==true?id[Separate.Length..]:id;
  internal static string Input(BlueprintNode n,string id)=>
    n.Type is "createBuff" or "bindMod" && !id.Contains('.') &&
    (n.SeparatedInputs?.Contains(id)==true||BuffClosure.Slots(n).Contains(id))?Separate+id:id;
  internal static void PreserveInputNames(BlueprintNode n){
    foreach(var field in For(n)){
      string id=Canonical(field.Id);
      if(id!=field.Id&&n.SeparatedInputs?.Contains(id)!=true)(n.SeparatedInputs??=[]).Add(id);
    }
  }
  internal static List<ParameterField> For(BlueprintNode n){
    if(EnemyGraph.Parts.ContainsKey(n.Type))return EnemyGraph.Parameters(n);
    var list=new List<ParameterField>();
    void N(string id,string label,Func<double> get,Action<double> set,double min,double max)=>
      list.Add(new(id,label,get,set,min,max));
    void I(string id,string label,Func<int> get,Action<int> set,int min=0,int max=36000)=>
      list.Add(new(id,label,()=>get(),v=>set((int)v),min,max,true));
    void B(string id,string label,Func<bool> get,Action<bool> set)=>
      list.Add(new(id,label,()=>get()?1:0,v=>set(v!=0),0,1,true,["关闭","开启"],true));
    void E(string id,string label,Func<string> get,Action<string> set,IEnumerable<string> values,IEnumerable<string> names){
      var keys=values.ToArray();var choices=names.ToArray();
      list.Add(new(id,label,()=>Array.IndexOf(keys,get()),v=>set(keys[(int)v]),0,keys.Length-1,true,choices,Keys:keys));
    }
    void Mode()=>E("policy","重施方式",()=>n.Text,v=>n.Text=v,ObjectNodes.Modes.Keys,ObjectNodes.Modes.Values);
    void Duration(int min=1)=>I("duration","持续帧",()=>n.Duration,v=>n.Duration=v,min);
    void Field(){
      var f=n.Area;if(f==null)return;
      E("anchor","领域锚点",()=>f.Anchor,v=>f.Anchor=v,ObjectNodes.Anchors.Keys,ObjectNodes.Anchors.Values);
      I("scan","检查间隔帧",()=>f.Scan,v=>f.Scan=v,1);
      I("grace","离开宽限帧",()=>f.Grace,v=>f.Grace=v);
      B("restore","驱散后补发",()=>f.Restore,v=>f.Restore=v);
      B("bind","跟随父对象",()=>f.Bind,v=>f.Bind=v);
    }
    switch(n.Type){
      case "menuSelect" when MenuCatalog.Find(n.Key) is {} spec:
        for(int i=0;i<spec.Keys.Length;i++){
          int k=i;N(spec.Option(i),spec.Labels[i],()=>n.Overrides.GetValueOrDefault(spec.Keys[k],k),v=>n.Overrides[spec.Keys[k]]=v,-1e9,1e9);
        }
        break;
      case "startListener":
        I("frames","持续帧",()=>n.Duration,v=>n.Duration=v);
        B("cast","随动作结束",()=>n.RequireExec,v=>n.RequireExec=v);break;
      case "sampleFacing":I("ago","回看帧数",()=>n.Delay,v=>n.Delay=v,0,600);break;
      case "recordHit":I("frames","再次命中间隔",()=>n.ICD,v=>n.ICD=v,1,36000);B("contact","按接触帧起算",()=>n.Shared,v=>n.Shared=v);break;
      case "readScan":
        I("frames","取景帧数",()=>n.Duration,v=>n.Duration=v,n.Text=="mark"?0:1,600);
        I("ago","截止偏移帧",()=>n.Delay,v=>n.Delay=v,0,600);
        I("cap","数量上限",()=>n.Num,v=>n.Num=v,0,64);
        if(string.IsNullOrEmpty(n.Text)){
          N("radius","半径（米）",()=>n.BoxW,v=>n.BoxW=v,.1,120);
          N("angle","视角（度）",()=>n.BoxL,v=>n.BoxL=v,.1,360);
          B("swept","连续扫过",()=>n.Shared,v=>n.Shared=v);
        }
        break;
      case "snapshotSet":B("shuffle","随机排列",()=>n.Rotate,v=>n.Rotate=v);break;
      case "publish":B("each","逐人发布",()=>n.Rotate,v=>n.Rotate=v);break;
      case "draw" when n.Text=="combatDisk":
        list.Add(new("min","内半径",()=>n.BoxW,v=>n.BoxW=v,0,120,false));
        list.Add(new("max","外半径",()=>n.BoxL,v=>n.BoxL=v,0,120,false));break;
      case "draw" when n.Text is "real" or "int" or "combatReal" or "combatInt" or "combatShuffle":
        list.Add(new("min","下限",()=>n.BoxW,v=>n.BoxW=v,-1e9,1e9,n.Text is "int" or "combatInt" or "combatShuffle"));
        list.Add(new("max","上限",()=>n.BoxL,v=>n.BoxL=v,-1e9,1e9,n.Text is "int" or "combatInt" or "combatShuffle"));break;
      case "sampleObject":I("index","默认序号",()=>(int)n.Value,v=>n.Value=v,0,127);break;
      case "values" when n.Text=="index":I("index","默认序号",()=>(int)n.Value,v=>n.Value=v,0,255);break;
      case "values" when n.Text=="curve":N("index","默认进度",()=>n.Value,v=>n.Value=v,0,1);break;
      case "skillFieldGrant":N("value","数值",()=>n.Value,v=>n.Value=v,-1000000,1000000);break;
      case "timer":I("delay","延迟帧",()=>n.Delay,v=>n.Delay=v);break;
      case "condition" when n.Check is "setCount" or "stacksAtLeast" or "stacksBelow":
        I("threshold",n.Check=="setCount"?"件数":n.Check=="stacksBelow"?"少于":"至少",()=>n.Num,v=>n.Num=v,0,n.Check=="setCount"?5:64);break;
      case "stackGroup":
        I("max","层数上限",()=>n.Max,v=>n.Max=v,1,64);Duration(0);
        I("icd","间隔帧",()=>n.ICD,v=>n.ICD=v);
        B("hitlag","命中停顿延长",()=>n.Hitlag,v=>n.Hitlag=v);
        list.Add(new("policy","满层策略",()=>n.RefreshAll?2:n.Rotate?1:0,v=>{n.Rotate=v==1;n.RefreshAll=v==2;},0,2,true,StackOptions.Policies,Keys:["reject","rotate","refresh"]));break;
      case "refine":I("bonus","精炼加成",()=>n.Num,v=>n.Num=v,0,10);break;
      case "bindMod":
        if(n.Text=="timer")Duration(0);
        if(n.ProviderScope){
          E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);
          if(!string.IsNullOrEmpty(n.HitTag))E("tag","伤害筛选",()=>n.HitTag,v=>n.HitTag=v,ModSignature.TagLabels.Keys,ModSignature.TagLabels.Values);
          B("extra","二次转化属性",()=>n.Shared,v=>n.Shared=v);
          if(n.Text=="timer")B("hitlag","受卡肉影响",()=>n.Hitlag,v=>n.Hitlag=v);
        }
        break;
      case "readMod" or "writeMod" or "revokeMod":I("index","接收序号",()=>Math.Max(1,n.Num),v=>n.Num=v,1,128);break;
      case "constructMod" when n.Offer is {} opt:I("priority","优先级",()=>opt.Priority,v=>opt.Priority=v,-10000,10000);break;
      case "createBuff":
        Duration(0);I("span","变化时长",()=>n.Delay,v=>n.Delay=v);
        I("limit","实例上限",()=>n.Max,v=>n.Max=v,1,64);
        list.Add(new("policy","满额策略",()=>n.Num,v=>n.Num=(int)v,0,2,true,["替换最早","忽略","仅刷新全部"],Keys:["replace","ignore","refresh"]));
        I("minPieces","套装件数",()=>n.SetCount,v=>n.SetCount=v,0,5);
        B("refreshOnAdd","新增时刷新已有层",()=>n.RefreshOnAdd,v=>n.RefreshOnAdd=v);
        B("includeEnd","包含到期帧",()=>n.IncludeEnd,v=>n.IncludeEnd=v);
        B("frameAligned","对齐角色帧末",()=>n.FrameAligned,v=>n.FrameAligned=v);
        B("replaceClaim","同名替换",()=>n.ReplaceClaim,v=>n.ReplaceClaim=v);
        B("refreshClaim","同名仅续时",()=>n.RefreshClaim,v=>n.RefreshClaim=v);
        B("hitlag","命中停顿延长",()=>n.Hitlag,v=>n.Hitlag=v);
        B("bindLayer","随触发层移除",()=>n.BindLayer,v=>n.BindLayer=v);
        B("extra","二次转化属性",()=>n.Shared,v=>n.Shared=v);break;
      case "buffQuery":
        list.Add(new("pick","选择实例",()=>n.Num,v=>n.Num=(int)v,0,3,true,["最新创建","最早创建","最先到期","按序号"],Keys:["newest","oldest","soonest","index"]));
        I("index","序号从 0 起",()=>n.Delay,v=>n.Delay=v,0,63);break;
      case "refreshBuff" or "extendBuff":
        I("frames","帧数",()=>n.Duration,v=>n.Duration=v,1);
        if(n.Type=="refreshBuff")B("restart","重置变化起点",()=>n.RefreshAll,v=>n.RefreshAll=v);
        break;
      case "skillMotion" when n.Timing is {Channel:false} timing:
        B("speed","普攻攻速修正",()=>timing.Speed,v=>timing.Speed=v);
        B("liveCancel","实时衔接",()=>timing.LiveCancel,v=>timing.LiveCancel=v);
        I("length","动作总帧",()=>n.Duration,v=>n.Duration=v,0,ActorTiming.FrameLimit);
        I("queue","排队帧",()=>timing.Queue,v=>timing.Queue=v,0,timing.MaxRecovery);
        if(timing.Support.Count==2){
          I("supportA","行秋协同延迟",()=>timing.Support[0],v=>timing.Support[0]=v,0,600);
          I("supportB","夜兰协同延迟",()=>timing.Support[1],v=>timing.Support[1]=v,0,600);
        }
        I("cooldownDelay","冷却起算延迟",()=>timing.CooldownDelay,v=>timing.CooldownDelay=v,0,3600);
        foreach(var (key,name) in ActorOps.ActionNames)
          if(timing.Cancel.ContainsKey(key)){
            I("after_"+key,"接"+name,()=>timing.Cancel[key],v=>timing.Cancel[key]=v,0,timing.MaxRecovery);
            B("normalized_"+key,"接"+name+"计入停顿",()=>timing.Normalized?.Contains(key)==true,v=>timing.CountHitlag(key,v));
          }
        break;
      case "skillDelay":I("delay","延迟帧",()=>n.Num,v=>n.Num=v,n.Text=="recast"?0:1);break;
      case "skillCap" or "skillRelease":I("delay","延迟帧",()=>n.Num,v=>n.Num=v);break;
      case "skillRepeat":I("count","次数",()=>n.Num,v=>n.Num=v,0,256);break;
      case "skillHitStat":N("value","属性增量",()=>n.Value,v=>n.Value=v,-1e12,1e12);break;
      case "skillHitTaken":N("value","受到伤害变化",()=>n.Value,v=>n.Value=v,-1e6,1e6);break;
      case "skillHitIgnore":N("value","无视防御比例",()=>n.Value,v=>n.Value=v,0,1);break;
      case "skillHitRate":N("value","倍率增量",()=>n.Value,v=>n.Value=v,-1e12,1e12);break;
      case "skillHitFlat":N("value","基础伤害附加值",()=>n.Value,v=>n.Value=v,-1e12,1e12);break;
      case "skillMitigate":N("value","减免比例",()=>n.Value,v=>n.Value=v,0,1);break;
      case "skillSurvive":N("value","保护后生命值",()=>n.Value,v=>n.Value=v,.000001,1e9);I("grace","救援期限帧",()=>n.Duration,v=>n.Duration=v);break;
      case "skillConsume":I("cost","消耗量",()=>n.Num,v=>n.Num=v,1,100000000);I("wait","等待帧",()=>n.Delay,v=>n.Delay=v);break;
      case "skillAdd":N("value","数值",()=>n.Value,v=>n.Value=v,-100000000,100000000);break;
      case "skillSet":I("value","赋值",()=>(int)Math.Round(n.Value),v=>n.Value=v,-100000000,100000000);break;
      case "skillState":I("state","状态",()=>n.Num,v=>n.Num=v,0,10);break;
      case "skillTimeline":I("value","跳转目标帧",()=>(int)Math.Round(n.Value),v=>n.Value=v,0,3600);break;
      case "skillWindow":
        E("window","窗口类型",()=>n.Text,v=>n.Text=v,SkillImpact.Windows,["允许取消","抗打断","受伤打断"]);Duration();break;
      case "skillProbe" when n.AttackVersion==2:
        E("timing","判定时点",()=>n.Text,v=>n.Text=v,StrikeNodes.Timings,["命中时检查范围","发射时锁定目标"]);break;
      case "skillCenter":E("center","中心",()=>n.Text,v=>n.Text=v,StrikeNodes.Centers,["角色","主目标","事件单体目标","当前对象位置","事件位置","世界原点","召唤物或领域","目标位置","攻击范围中心","角色朝向来源实例","当前遍历的单体目标","命中时的前台角色"]);break;
      case "skillSort":E("order","排序",()=>n.Text,v=>n.Text=v,StrikeNodes.Orders,["原生顺序","距离从近到远","距离从远到近","编号升序","编号降序","随机（随种子）","当前生命值从高到低"]);break;
      case "skillResultItem":I("index","目标序号",()=>n.Num,v=>n.Num=v,1,1000000);break;
      case "skillLimit":I("limit","上限",()=>n.Num,v=>n.Num=v,0,64);break;
      case "skillRotate":I("index","轮换序号",()=>n.Num,v=>n.Num=v,0,1000000000);B("rotate","启用轮换",()=>n.Rotate,v=>n.Rotate=v);break;
      case "skillICD":
        if(n.Text=="custom"){
          I("frames","冷却帧",()=>n.ICD,v=>n.ICD=v);
          I("every","每几击",()=>n.Max,v=>n.Max=v,1,1000);
          B("timerOnly","仅按时间冷却",()=>n.TimerOnly,v=>n.TimerOnly=v);
        }else if(n.Text=="pair"){
          E("icdTag","附着标签",()=>StrikePairs.Tag(n),v=>n.IcdTag=v,StrikePairs.Tags,StrikePairs.TagNames);
          E("icdGroup","冷却规则",()=>StrikePairs.Rule(n),v=>n.IcdGroup=v,StrikePairs.Rules,StrikePairs.RuleNames);
        }else E("icd","附着组",()=>n.HitTag,v=>n.HitTag=v,StrikeNodes.Series,StrikeNodes.SeriesNames);
        break;
      case "skillSnapshot":
        I("snapshot","快照延迟",()=>n.Delay,v=>n.Delay=v,0,3600);
        B("skipStats","跳过角色面板",()=>n.SkipStats,v=>n.SkipStats=v);
        B("inheritStats","继承上次攻击快照",()=>n.InheritStats,v=>n.InheritStats=v);break;
      case "skillSweep":
        I("delay","开始延迟",()=>n.Delay,v=>n.Delay=v,0,3600);
        I("windowDuration","持续帧",()=>n.Duration,v=>n.Duration=v,1,3600);
        I("windowStep","采样步长",()=>n.Num,v=>n.Num=v,1,3600);
        I("windowCap","单目标次数上限",()=>n.Max,v=>n.Max=v,0,3600);
        I("windowLock","同目标间隔帧",()=>n.ICD,v=>n.ICD=v,1,36000);
        B("windowSweep","连续扫过",()=>n.Shared,v=>n.Shared=v);
        B("windowCast","随动作结束",()=>n.PerCast,v=>n.PerCast=v);
        break;
      case "skillOrbit":
        I("delay","开始延迟",()=>n.Delay,v=>n.Delay=v,0,3600);
        I("orbitDuration","持续帧",()=>n.Duration,v=>n.Duration=v,1,3600);
        N("orbitRadius","轨道半径 / 米",()=>n.BoxW,v=>n.BoxW=v,0,120);
        I("orbitPeriod","每圈帧数",()=>n.Num,v=>n.Num=v,1,3600);
        N("orbitPhase","起始角 / °",()=>n.Value,v=>n.Value=v,-360,360);
        B("orbitReverse","逆时针",()=>n.Shared,v=>n.Shared=v);
        I("orbitLock","同目标间隔帧",()=>n.ICD,v=>n.ICD=v,1,3600);break;
      case "skillFlight":
        B("boundFlight","随实例取消",()=>n.BoundFlight,v=>n.BoundFlight=v);
        B("keepCallbacks","退场后继续回调",()=>n.KeepCallbacks,v=>n.KeepCallbacks=v);
        E("clock","计时起点",()=>n.Text,v=>n.Text=v,StrikeNodes.Clocks,["发射帧","快照帧"]);
        I("delay",n.Text=="travel"?"飞行帧数":"命中延迟",()=>n.Delay,v=>n.Delay=v,0,3600);break;
      case "skillPoise":
        N("poise","常规削韧",()=>n.Value,v=>n.Value=v,0,9999);
        N("alternatePoise","反应削韧",()=>n.OffsetY,v=>n.OffsetY=v,0,9999);
        B("noImpulse","无冲击",()=>n.NoImpulse,v=>n.NoImpulse=v);break;
      case "skillHalt":
        N("hitlag","卡肉帧",()=>n.Value,v=>n.Value=v,0,360);
        N("factor","卡肉系数",()=>n.OffsetY,v=>n.OffsetY=v,0,1);
        B("defenseHalt","允许防御停顿",()=>n.Shared,v=>n.Shared=v);
        B("headshotOnly","仅命中弱点停顿",()=>n.HitWeakPoint,v=>n.HitWeakPoint=v);break;
      case "skillBlunt":B("blunt","钝击",()=>n.Shared,v=>n.Shared=v);break;
      case "skillReaction":
        E("reaction","反应",()=>n.Num.ToString(),v=>n.Num=int.Parse(v),["0","1","2"],["常规","直接星超导","直接星扩散"]);break;
      case "skillLabels":
        B("beam","冷凝射线",()=>n.Beam,v=>n.Beam=v);
        B("nightsoul","夜魂性质",()=>n.Nightsoul,v=>n.Nightsoul=v);
        B("plungeImpact","下落坠地",()=>n.PlungeImpact,v=>n.PlungeImpact=v);break;
      case "skillCounterWrite":I("value","新计数",()=>(int)n.Value,v=>n.Value=v,0,1000000000);break;
      case "skillProbe":B("rotate","轮换目标",()=>n.Rotate,v=>n.Rotate=v);break;
      case "skillDamage" or "skillHit" or "skillAura":{
        bool aura=n.Type=="skillAura";
        string[] names=["冰","火","水","雷","风","岩","草","物理"];
        if(!aura||!n.Shared||n.AttackVersion!=2)E("element","元素",()=>n.Element,v=>n.Element=v,aura?SkillImpact.Elements[..7]:SkillImpact.Elements,aura?names[..7]:names);
        if(aura){
          N("units","元素量 U",()=>n.Value,v=>n.Value=v,n.AttackVersion==2&&n.Shared?0:.01,4);
          if(n.AttackVersion==2){N("gadgetUnits","扩散受击体的风元素量 U",()=>n.GadgetUnits,v=>n.GadgetUnits=v,0,4);break;}
          I("frames","冷却帧",()=>n.ICD,v=>n.ICD=v);
          I("every","每几击",()=>n.Max,v=>n.Max=v,1,1000);
          B("timerOnly","仅按时间冷却",()=>n.TimerOnly,v=>n.TimerOnly=v);
        }else{
          E("tag","伤害类型",()=>n.HitTag,v=>n.HitTag=v,n.AttackVersion==2?StrikeNodes.DamageTags:SkillImpact.Tags,
            n.AttackVersion==2?StrikeNodes.DamageNames:StrikeNodes.DamageNames[..5]);
          N("value","倍率",()=>n.Value,v=>n.Value=v,n.Type=="skillHit"?0:-9999,9999);
          if(n.AttackVersion==2){
             N("flat","基础伤害附加值",()=>n.Flat,v=>n.Flat=v,-1e12,1e12);
             N("ignoreDefense","忽略防御比例",()=>n.IgnoreDefense,v=>n.IgnoreDefense=v,0,1);
             N("bonus","快照伤害加成",()=>n.Bonus,v=>n.Bonus=v,-1e6,1e6);
             B("ignoreInfusion","不可被附魔覆盖",()=>n.IgnoreInfusion,v=>n.IgnoreInfusion=v);
             B("weakPoint","命中弱点",()=>n.HitWeakPoint,v=>n.HitWeakPoint=v);
             E("scaling","倍率属性",()=>n.Scaling??"atk",v=>n.Scaling=v=="atk"?null:v,["atk","hp","def","em"],["攻击力","生命值上限","防御力","元素精通"]);
             E("arkhe","始基力",()=>n.Arkhe??"none",v=>n.Arkhe=v=="none"?null:v,["none","pneuma","ousia"],["无","芒性","荒性"]);
             B("deployable","独立于角色卡肉",()=>n.Deployable,v=>n.Deployable=v);
             B("split","按目标分摊",()=>n.SplitDamage,v=>n.SplitDamage=v);
             E("strikeKind","打击类型",()=>n.StrikeKind??"none",v=>n.StrikeKind=v=="none"?null:v,["none","slash","spear","pierce"],["默认","斩击","突刺","穿刺"]);
             break;
          }
          B("beam","冷凝射线",()=>n.Beam,v=>n.Beam=v);
          if(n.Type=="skillHit"){
            N("width","盒宽",()=>n.BoxW,v=>n.BoxW=v,0,60);
            N("length","盒长",()=>n.BoxL,v=>n.BoxL=v,0,60);
            N("offsetY","偏移",()=>n.OffsetY,v=>n.OffsetY=v,-30,30);
          }else I("delay","命中延迟",()=>n.Delay,v=>n.Delay=v,0,3600);
        }
        break;
      }
      case "skillCount":I("every","每几击",()=>n.Max,v=>n.Max=v,1,1000);B("shared","共享计数",()=>n.PerCast,v=>n.PerCast=v);break;
      case "skillLaunch" when n.Launch is {} p:
        E("center","中心",()=>p.Center,v=>p.Center=v,["owner","primary","victim"],["角色","主目标","事件单体目标"]);
        E("icd","附着组",()=>p.ICD,v=>p.ICD=v,ActorOps.Series,["无","普通攻击","元素战技","元素爆发","扫射","冷凝射线","下落攻击","重击"]);
        N("units","元素量 U",()=>p.Units,v=>p.Units=v,0,4);
        I("snapshot","快照帧",()=>p.Snapshot,v=>p.Snapshot=v,0,3600);
        N("poise","削韧",()=>p.Poise,v=>p.Poise=v,0,9999);
        N("alternatePoise","反应削韧",()=>p.AlternatePoise,v=>p.AlternatePoise=v,0,9999);
        B("blunt","钝击",()=>p.Blunt,v=>p.Blunt=v);
        N("hitlag","卡肉帧",()=>p.Hitlag,v=>p.Hitlag=v,0,360);
        N("factor","卡肉系数",()=>p.Factor,v=>p.Factor=v,0,1);
        B("defenseHalt","允许防御停顿",()=>p.DefenseHalt,v=>p.DefenseHalt=v);break;
      case "skillObjects":
        E("kind","种类",()=>n.Text,v=>n.Text=v,ObjectNodes.Kinds.Keys,ObjectNodes.Kinds.Values);
        I("objectClass","分类编号",()=>n.ObjectClass,v=>n.ObjectClass=v,0,1000000000);
        B("shareClass","含队伍公开对象",()=>n.ShareClass,v=>n.ShareClass=v);
        B("scenePickup","含场景拾取物",()=>n.ScenePickup,v=>n.ScenePickup=v);
        E("pickOrder","顺序",()=>n.PickOrder??"born",v=>n.PickOrder=v,ObjectNodes.Orders.Keys,ObjectNodes.Orders.Values);
        I("take","数量上限",()=>n.Num,v=>n.Num=v,0,256);break;
      case "objects" when n.Text=="member":I("index","队伍位置",()=>n.Num+1,v=>n.Num=v-1,1,4);break;
      case "filterSet":
        I("limit","数量上限",()=>n.Num,v=>n.Num=v,0,128);
        B("overlap","按碰撞体",()=>n.Overlap,v=>n.Overlap=v);break;
      case "skillNightLimit" or "skillNightBegin" or "skillNightGive" or "skillNightSpend":
        N("value",n.Type=="skillNightLimit"?"夜魂值上限":n.Type=="skillNightBegin"?"初始夜魂值":"夜魂值",()=>n.Value,v=>n.Value=v,0,100000000);break;
      case "skillSwapWait":I("value","换人剩余帧",()=>(int)n.Value,v=>n.Value=v,0,3600);B("extra","覆盖现有等待",()=>n.Shared,v=>n.Shared=v);break;
      case "skillResizeAction":
        I("value","本次动作总帧",()=>(int)n.Value,v=>n.Value=v,1,ActorTiming.FrameLimit);
        I("icd","本次排队帧",()=>n.ICD,v=>n.ICD=v,0,ActorTiming.FrameLimit);break;
      case "skillExtraHitChance":
        E("reaction","反应",()=>n.Key,v=>n.Key=v,["lunarcharged","lunarcrystallize"],["月感电","月结晶"]);
        N("value","概率",()=>n.Value,v=>n.Value=v,0,1);break;
      case "skillActionLock":
        B("waitRecovery","等待恢复",()=>n.WaitRecovery,v=>n.WaitRecovery=v);
        E("tag","限制动作",()=>n.HitTag,v=>n.HitTag=v,ActorOps.ActionNames.Keys,ActorOps.ActionNames.Values);
        Duration(0);B("hitlag","命中停顿延长",()=>n.Hitlag,v=>n.Hitlag=v);break;
      case "skillActionLabel" or "skillHarmony" or "skillConvertVortex" or "skillTakeShard" or "skillTakeCore" or "skillDetonateCore":break;
      case "skillRadianceTime":N("value","额外帧数",()=>n.Value,v=>n.Value=v,0,36000);Duration();break;
      case "skillSetCoreLife" or "skillSetShieldLife":I("duration","剩余帧",()=>n.Duration,v=>n.Duration=v,1,36000);break;
      case "skillBountifulCore":N("value","迸发半径",()=>n.Value,v=>n.Value=v,0,120);Duration();break;
      case "skillConvertCore":N("value","碰撞半径",()=>n.Value,v=>n.Value=v,0,120);Duration();break;
      case "skillDewRate":N("value","效率加成",()=>n.Value,v=>n.Value=v,0,10);Duration(0);break;
      case "skillAddDew" or "skillAddMoonDew" or "skillSetMoonDew" or "skillConsumeDew":
        I("value","数量",()=>(int)n.Value,v=>n.Value=v,0,n.Type=="skillConsumeDew"?6:3);break;
      case "skillSetNormal":I("value","下次普攻段",()=>(int)n.Value,v=>n.Value=v,1,6);break;
      case "skillSpendStamina":B("hitlag","计作持续消耗",()=>n.Hitlag,v=>n.Hitlag=v);B("extra","计作冲刺消耗",()=>n.Shared,v=>n.Shared=v);goto case "skillStamina";
      case "skillStamina":N("value","体力点数",()=>n.Value,v=>n.Value=v,0,240);break;
      case "skillEndHealToDebt":
        E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);break;
      case "skillHealToDebt":
        N("value","转化比例",()=>n.Value,v=>n.Value=v,.000001,1);
        E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);
        B("extra","只转化队友治疗",()=>n.Shared,v=>n.Shared=v);
        B("hitlag","受卡肉影响",()=>n.Hitlag,v=>n.Hitlag=v);
        Duration();break;
      case "skillInfuse":
        E("element","附魔元素",()=>n.Element,v=>n.Element=v,SkillImpact.Elements[..7],["冰","火","水","雷","风","岩","草"]);
        E("tag","适用攻击",()=>n.HitTag,v=>n.HitTag=v,ActorOps.InfusionFilters.Keys,ActorOps.InfusionFilters.Values);
        B("extra","不可覆盖",()=>n.Shared,v=>n.Shared=v);
        E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);
        Duration();break;
      case "skillSelfSwirl":N("value","风元素量 U",()=>n.Value,v=>n.Value=v,.01,4);break;
      case "skillTouch":
        E("element","受击元素",()=>n.Element,v=>n.Element=v,SkillImpact.Elements,["冰","火","水","雷","风","岩","草","物理"]);
        E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);break;
      case "skillSelfReact":
        E("element","触发元素",()=>n.Element,v=>n.Element=v,ActorOps.SelfElements.Keys,ActorOps.SelfElements.Values);
        N("value","元素量 U",()=>n.Value,v=>n.Value=v,.01,4);break;
      case "skillSelfAura":
        E("element","附着元素",()=>n.Element,v=>n.Element=v,ActorOps.SelfElements.Keys,ActorOps.SelfElements.Values);
        N("value","元素量 U",()=>n.Value,v=>n.Value=v,.01,4);
        E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);
        Duration();break;
      case "skillPolestar":
        N("value","半径（米）",()=>n.Value,v=>n.Value=v,.01,100);
        I("duration","持续帧",()=>n.Duration,v=>n.Duration=v,1,36000);
        B("followActive","跟随前台",()=>n.FollowActive,v=>n.FollowActive=v);break;
      case var command when ActorOps.Commands.TryGetValue(command??"",out var op):
        if(op=="boostShield")N("value","增加的吸收量",()=>n.Value,v=>n.Value=v,0,1e12);
        else if(ActorOps.HasValue(op))N("value","数值",()=>n.Value,v=>n.Value=v,-1000000,1000000);
        if(ActorOps.Recipient(op))E("who","默认接收者",()=>n.Who,v=>n.Who=v,["self","team","active"],["本人","全队","场上角色"]);
        if(op is "react" or "attack" or "base" or "elevation")
          E("tag","伤害筛选",()=>n.HitTag,v=>n.HitTag=v,ModSignature.TagLabels.Keys,ModSignature.TagLabels.Values);
        if(op is "resist" or "defense" or "enemyAtk" or "removeEnemy")B("publicKey","共用修正键",()=>n.PublicKey,v=>n.PublicKey=v);
        if(op=="drain")B("extra","固定物理受击",()=>n.Shared,v=>n.Shared=v);
        if(op is "heal" or "healScaled" or "healPercent")B("extra","豁免治疗转契",()=>n.Shared,v=>n.Shared=v);
        if(op=="stat")B("extra","二次转化属性",()=>n.Shared,v=>n.Shared=v);
        if(op=="shield"){
          E("shieldElement","护盾元素",()=>n.ShieldElement??"none",v=>n.ShieldElement=v,["none",..SkillImpact.Elements[..7]],["无元素","冰","火","水","雷","风","岩","草"]);
          B("followActive","跟随前台",()=>n.FollowActive,v=>n.FollowActive=v);
          B("castShield","随动作结束",()=>n.PerCast,v=>n.PerCast=v);
        }
        if(op=="particle")I("icd","产球冷却",()=>n.ICD,v=>n.ICD=v);
        if(op is "particle" or "resist"){
          string[] elements=op=="resist"?SkillImpact.Elements:[..SkillImpact.Elements[..7],"none"];
          E("element","元素",()=>n.Element,v=>n.Element=v,elements,["冰","火","水","雷","风","岩","草",op=="resist"?"物理":"无元素"]);
        }
        if(op is "restrictHeal" or "shield" or "stat" or "attack" or "react" or "base" or "elevation" or "particle" or "phase" or "memberMark" or "jumpAssist" or "status" or "extend" or "healBonus" or "resist" or "defense" or "enemyAtk" or "petrify" or "markEnemy")
          I("duration",op=="particle"?"飞行帧":op=="phase"?"延迟帧":"持续帧",()=>n.Duration,v=>n.Duration=v,op=="shield"?1:0);
        if(op is "restrictHeal" or "particle" or "memberMark" or "jumpAssist" or "status" or "healBonus" or "attack" or "stat" or "react" or "resist" or "defense" or "enemyAtk" or "petrify" or "markEnemy" or "shield")B("hitlag","受卡肉影响",()=>n.Hitlag,v=>n.Hitlag=v);
        break;
      case "skillRange":
        E("shape","形状",()=>n.Text,v=>n.Text=v,SkillImpact.Shapes,["圆形","矩形","扇形"]);
        N("width","半径 / 宽度",()=>n.BoxW,v=>n.BoxW=v,n.Text=="box"?0:.01,120);
        N("length","矩形长度",()=>n.BoxL,v=>n.BoxL=v,.01,120);
        N("angle","扇形角度",()=>n.Value,v=>n.Value=v,1,360);
        N("rotation","朝向旋转角度",()=>n.RotationDegrees,v=>n.RotationDegrees=v,-360,360);
        N("offsetX","横偏移",()=>n.OffsetX,v=>n.OffsetX=v,-120,120);
        N("offsetY","纵偏移",()=>n.OffsetY,v=>n.OffsetY=v,-120,120);
        I("limit","目标上限",()=>n.Num,v=>n.Num=v,0,64);break;
      case "skillCycle":
        Duration(0);I("first","首次延迟",()=>n.Delay,v=>n.Delay=v);
        I("count","次数上限",()=>n.Max,v=>n.Max=v);Mode();B("cast","随动作结束",()=>n.PerCast,v=>n.PerCast=v);
        B("parallel","并行计时",()=>n.ParallelCycle,v=>n.ParallelCycle=v);
        B("keepOrder","保留创建顺序",()=>n.KeepOrder,v=>n.KeepOrder=v);
        B("beforePlayer","角色行动前触发",()=>n.BeforePlayer,v=>n.BeforePlayer=v);
        I("interval",n.Table.Count==0?"间隔帧":"间隔 1",()=>n.Num,v=>n.Num=v,1);
        for(int i=0;i<n.Table.Count;i++){
          int k=i;I("step"+k,"间隔 "+(k+2),()=>(int)n.Table[k],v=>n.Table[k]=v,1);
        }
        break;
      case "skillGate":Duration();break;
      case "skillSwap":
        I("delay","触发延迟帧",()=>n.Delay,v=>n.Delay=v);
        I("wait","等待上限帧",()=>n.Max,v=>n.Max=v);
        B("force","技能强制",()=>n.Shared,v=>n.Shared=v);break;
      case "skillRelocate":
        B("absolute","使用场景坐标",()=>n.Shared,v=>n.Shared=v);
        N("offsetX","横坐标或横偏移",()=>n.OffsetX,v=>n.OffsetX=v,-120,120);
        N("offsetY","纵坐标或纵偏移",()=>n.OffsetY,v=>n.OffsetY=v,-120,120);
        break;
      case "skillConstruct":
        E("kind","岩造物种类",()=>n.Text,v=>n.Text=v,SharedNodes.Constructs.Keys,SharedNodes.Constructs.Values);
        B("limited","受三座上限限制",()=>n.Shared,v=>n.Shared=v);
        B("refresh","替换同类造物",()=>n.RefreshAll,v=>n.RefreshAll=v);
        I("count","计入数量",()=>n.Max,v=>n.Max=v,1,32);
        N("offsetX","横偏移",()=>n.OffsetX,v=>n.OffsetX=v,-120,120);
        N("offsetY","纵偏移",()=>n.OffsetY,v=>n.OffsetY=v,-120,120);
        break;
      case "skillHost":Duration();Mode();
        B("parallel","并行实例",()=>n.ParallelCycle,v=>n.ParallelCycle=v);
        B("shareClass","向队伍公开",()=>n.ShareClass,v=>n.ShareClass=v);
        B("scenePickup","登记为场景拾取物",()=>n.ScenePickup,v=>n.ScenePickup=v);
        N("elementRadius","元素受击半径",()=>n.ElementRadius,v=>n.ElementRadius=v,0,120);
        B("abilityTarget","可被技能选取",()=>n.AbilityTarget,v=>n.AbilityTarget=v);
        I("pullWeight","牵引重量",()=>n.PullWeight,v=>n.PullWeight=v,0,10000);
        B("vortexImmune","免疫风眼牵引",()=>n.VortexImmune,v=>n.VortexImmune=v);
        I("objectClass","分类编号",()=>n.ObjectClass,v=>n.ObjectClass=v,0,1000000000);
        N("maxHP","生命值上限",()=>n.Flat,v=>n.Flat=v,0,1e12);N("hp","初始生命值",()=>n.Bonus,v=>n.Bonus=v,0,1e12);
        B("memory","计作忆灵",()=>n.Shared,v=>n.Shared=v);
        B("worldPosition","使用世界坐标",()=>n.SpawnWorld,v=>n.SpawnWorld=v);
        N("offsetX",n.SpawnWorld?"世界 X":"生成横偏移",()=>n.SpawnX,v=>n.SpawnX=v,n.SpawnWorld?-10000:-120,n.SpawnWorld?10000:120);
        N("offsetY",n.SpawnWorld?"世界 Y":"生成纵偏移",()=>n.SpawnY,v=>n.SpawnY=v,n.SpawnWorld?-10000:-120,n.SpawnWorld?10000:120);
        N("searchRadius","战场探测半径",()=>n.SpawnSearchRadius,v=>n.SpawnSearchRadius=v,0,120);
        N("payload","创建时存值",()=>n.Value,v=>n.Value=v,-1e12,1e12);break;
      case "skillBodyAura":
        E("element","附着元素",()=>n.Element,v=>n.Element=v,[..SkillImpact.Elements[..4],"dendro"],["冰","火","水","雷","草"]);
        N("units","受击体附着量 U",()=>n.Value,v=>n.Value=v,0,4);
        B("retainElement","受击保留所选元素",()=>n.RetainElement,v=>n.RetainElement=v);
        Duration(0);break;
      case "skillVitality":N("value","变化量",()=>n.Value,v=>n.Value=v,-1e12,1e12);break;
      case "skillZone":Duration();Mode();Field();break;
      case "skillRealm":Duration();I("cost","专属消耗量",()=>n.Num,v=>n.Num=v,0,100000000);break;
      case "skillSpawn" or "skillField":
        Duration();I("first","首次触发帧",()=>n.Delay,v=>n.Delay=v);I("interval","间隔帧",()=>n.Num,v=>n.Num=v,1);
        Mode();if(n.Type=="skillField")Field();break;
      case "skillRetime":I("duration","距下次触发帧数",()=>n.Duration,v=>n.Duration=v,1);break;
      case "skillRenew":I("duration","新剩余帧",()=>n.Duration,v=>n.Duration=v,1);break;
      case "skillPull":
        N("x","中心 X",()=>n.OffsetX,v=>n.OffsetX=v,-10000,10000);N("y","中心 Y",()=>n.OffsetY,v=>n.OffsetY=v,-10000,10000);
        N("value","最大位移（米）",()=>n.Value,v=>n.Value=v,0,10000);break;
      case "skillTravel":
        N("x","基础位移 X",()=>n.OffsetX,v=>n.OffsetX=v,-10000,10000);N("y","基础位移 Y",()=>n.OffsetY,v=>n.OffsetY=v,-10000,10000);
        I("travelDelay","起步延迟帧",()=>n.TravelDelay,v=>n.TravelDelay=v);
        I("travelFrames","移动帧数",()=>n.TravelFrames,v=>n.TravelFrames=v);
        N("travelAngle","偏转角（度）",()=>n.TravelAngle,v=>n.TravelAngle=v,-180,180);
        N("travelRadius","接触半径",()=>n.TravelRadius,v=>n.TravelRadius=v,0,120);
        B("stopOnContact","触敌停止",()=>n.StopOnContact,v=>n.StopOnContact=v);
        B("traceOnly","仅检测路径",()=>n.TraceOnly,v=>n.TraceOnly=v);break;
      case "skillMove":
        B("facePrimary","落地后转向主目标",()=>n.FacePrimary,v=>n.FacePrimary=v);
        N("x","坐标 X",()=>n.OffsetX,v=>n.OffsetX=v,-10000,10000);N("y","坐标 Y",()=>n.OffsetY,v=>n.OffsetY=v,-10000,10000);break;
    }
    if(n.Type is "createBuff" or "bindMod"){
      for(int j=0;j<list.Count;j++){
        var field=list[j];string socket=Input(n,field.Id);
        if(field.Id!=socket)list[j]=field with{Id=socket};
      }
    }
    return list;
  }
}
