namespace Rotation;

// Version zero belongs to pre-05C documents. Only authoring a new node or
// explicitly converting a copy opts a document into the new socket contract.
static class StrikeNodes {
  internal static readonly Dictionary<string,string> Titles=new(){
    ["skillCenter"]="选择中心",["skillSort"]="目标排序",["skillLimit"]="限制数量",["skillRotate"]="轮换选取",
    ["skillCaptureStats"]="保存角色面板",["skillICD"]="附着冷却",["skillSnapshot"]="快照设置",["skillFlight"]="飞行设置",["skillOrbit"]="环绕设置",["skillSweep"]="扫动设置",["skillPoise"]="削韧设置",
    ["skillBlunt"]="钝击标记",["skillHalt"]="卡肉设置",["skillReaction"]="反应类型",["skillLabels"]="设置标签",
    ["skillAttackRead"]="读取攻击",["skillHitRead"]="读取命中",["skillResultRead"]="读取结算结果",["skillResultItem"]="按序读取结算",
    ["skillCounterRead"]="读取命中计数",["skillCounterWrite"]="写入命中计数"
  };
  internal static readonly PortDef[] Options=[
    new("snapshot","快照",PortType.Snapshot),new("flight","飞行",PortType.Flight),
    new("poise","削韧",PortType.Poise),new("blunt","钝击",PortType.Blunt),new("halt","卡肉",PortType.Halt),
    new("reaction","反应",PortType.Reaction),new("attacker","攻击来源",PortType.ObjectRef),new("payload","随击数值",PortType.Number),
    new("finalPulse","自然收招",PortType.Boolean)];
  internal static readonly Dictionary<PortType,string> Types=new(){
    [PortType.Center]="判定中心",[PortType.Sort]="目标排序",[PortType.Limit]="数量限制",[PortType.Rotation]="轮换规则",
    [PortType.Cooldown]="附着冷却",[PortType.Labels]="攻击标签",[PortType.StoredStats]="已保存面板",[PortType.Snapshot]="快照设置",[PortType.Flight]="飞行设置",
    [PortType.Poise]="削韧设置",[PortType.Blunt]="钝击标记",[PortType.Halt]="卡肉设置",[PortType.Reaction]="反应类型",
    [PortType.AttackRef]="攻击引用",[PortType.HitRef]="命中引用",[PortType.ResultRef]="结算引用"
  };
  internal static IEnumerable<PortType> Channels=>Types.Keys.Concat([PortType.Damage,PortType.Aura,PortType.Contact]);
  internal static string Channel(bool output,PortType type)=>Channels.Contains(type)?(output?"strikeOut":"strikeIn")+type:null;
  internal static bool ChannelType(string type,out PortType t){
    t=default;
    return type!=null&&(type.StartsWith("strikeOut")||type.StartsWith("strikeIn"))&&
      Enum.TryParse(type[(type.StartsWith("strikeIn")?8:9)..],out t)&&Channels.Contains(t);
  }
  internal static IEnumerable<string> ChannelNames=>Channels.SelectMany(t=>new[]{Channel(false,t),Channel(true,t)});
  internal static readonly string[] DamageTags=[..SkillImpact.Tags,"weapon","nonStat","untyped","lunarbloom","directlunarcharged","directlunarcrystallize","hold"];
  internal static readonly string[] DamageNames=["重击","普通攻击","元素战技","元素爆发","下落攻击","武器技能","不计角色增伤","无特定伤害类型","直接月绽放","直接月感电","直接月结晶","长按元素战技"];
  internal static readonly string[] Centers=["owner","primary","victim","current","origin","fixed","object","target","impact","towardObject","currentVictim","ownerImpact"];
  internal static readonly string[] Orders=["native","near","far","key","reverse","random","highestHP"];
  internal static readonly string[] Modes=["target","cast","cursor"];
  internal static readonly string[] Timings=["impact","lock"];
  internal static readonly string[] Clocks=["delay","travel"];
  // Keep original menu indices stable. These groups can be shared across
  // attacks without a dependency on the identity of the graph's owner.
  internal static readonly string[] Series=[..ActorOps.Series,"normalExtra","lisa","mona","klee","projection","mirrorCharge","frostCharge","boltCharge","poleCharge","dash","rangedAmber","rangedSigewinne","rangedVenti","breakthrough","cluster","lyneyHat","lyneyFire","rain"];
  internal static readonly string[] SeriesNames=["无","普通攻击","元素战技","元素爆发","扫射","冷凝射线","下落攻击","重击",
    "普通攻击 · 特殊计时","雷元素共享组（丽莎）","水元素共享组（莫娜）","火元素共享组（可莉）","光幕攻击","双剑重击","冰华重击","狐灵重击","长柄武器重击","特殊冲刺","箭雨（安柏）","水泡（希格雯）","瞄准射击（温迪）","破局矢","藏蕴花矢","礼花术弹","礼花术弹 · 引爆","安柏 · 箭雨"];
  internal static bool Current(BlueprintNode n)=>n.AttackVersion==2&&n.Type is "skillLaunch" or "skillProbe" or "skillAura" or "skillDamage";
  internal static bool Handles(BlueprintNode n)=>Current(n)||Titles.ContainsKey(n.Type);
  internal static bool Reader(string t)=>t is "skillAttackRead" or "skillHitRead" or "skillResultRead" or "skillResultItem";
  internal static bool Hidden(string t)=>t is "skillSubmit" or "skillCount" or "skillFollow" or "skillHit";
  internal static void Init(BlueprintNode n,bool fresh=false){
    if(fresh&&n.Type is "skillLaunch" or "skillProbe" or "skillDamage" or "skillAura"){
      n.AttackVersion=2;
      if(n.Type=="skillLaunch"){n.Launch=null;n.Width=330;}
      if(n.Type=="skillProbe"){n.Text="impact";n.Width=292;}
    }
    if(!Titles.ContainsKey(n.Type))return;
    n.Width=258;
    switch(n.Type){
      case "skillCenter":n.Text="owner";break;
      case "skillSort":n.Text="near";break;
      case "skillLimit" or "skillResultItem":n.Num=1;break;
      case "skillRotate":n.Num=0;n.Rotate=true;break;
      case "skillICD":n.Width=302;n.Text="native";n.HitTag="skill";n.ICD=150;n.Max=3;break;
      case "skillSnapshot":n.Delay=0;break;
      case "skillSweep":n.Delay=0;n.Duration=4;n.Num=1;n.Max=1;n.ICD=1;n.Shared=false;n.PerCast=false;n.Width=296;break;
      case "skillOrbit":n.Delay=0;n.BoxW=3;n.Num=75;n.Duration=600;n.Value=-69;n.ICD=36;n.Shared=false;break;
      case "skillFlight":n.Delay=0;n.Text="delay";n.Key="";break;
      case "skillBlunt":n.Shared=true;break;
      case "skillHalt" or "skillPoise":n.Value=0;n.OffsetY=0;break;
      case "skillReaction":n.Num=0;break;
      case "skillCounterRead" or "skillCounterWrite":n.Text="target";n.Key="hits";n.Value=0;break;
    }
  }
  internal static BlueprintNode Make(string type,string id,string label,double x=0,double y=0){
    var n=new BlueprintNode{Id=id,Type=type,Name=label??Blueprint.Title(type),X=x,Y=y};
    SkillImpact.Init(n);Init(n,true);return n;
  }
  internal static bool CanAdd(BlueprintNode n,PortType t)=>n is {Type:"skillLaunch",AttackVersion:2}&&
     // The blank socket extends typed settings. Expose scalar payload explicitly
     // so dragging from + doesn't offer every numeric output in the catalog.
     (Types.ContainsKey(t)||t==PortType.ObjectRef)&&Options.Any(x=>x.Type==t&&n.StrikePorts?.Contains(x.Id)!=true);
  internal static void Show(BlueprintNode n,string id){
    if(!Options.Any(x=>x.Id==id))return;
    n.StrikePorts??=[];if(!n.StrikePorts.Contains(id))n.StrikePorts.Add(id);
  }
  internal static readonly Dictionary<string,string> Outputs=new(){
    ["then"]="继续",["prepare"]="发射前",["ready"]="快照时",["before"]="逐目标结算前",["submitted"]="逐目标提交后",["contact"]="命中时 · 结算后",
    ["applied"]="附着结果",["missed"]="未命中时",["complete"]="全部结算完成",["rejected"]="拒绝"
  };
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
    var exec=new PortDef("in","执行",PortType.Exec);
    var then=new PortDef("then","继续",PortType.Exec);
    var number=PortType.Number;
    PortDef Q(string id,string name,bool flag=false)=>new(id,name,flag?PortType.Boolean:number);
    (PortDef[],PortDef[]) Setting(PortType t)=>([],[new("setting",Types[t],t)]);
    return n.Type switch{
      "skillLaunch"=>([exec,new("probe","判定",PortType.Contact,true),new("damage","伤害",PortType.Damage),new("aura","附着",PortType.Aura),
          ..Options.Where(p=>n.StrikePorts?.Contains(p.Id)==true)],
        [..Outputs.Select(x=>new PortDef(x.Key,x.Value,PortType.Exec)),new("attack","攻击",PortType.AttackRef),new("hit","命中",PortType.HitRef),new("result","结算",PortType.ResultRef)]),
      "skillProbe"=>([new("area","空间范围",PortType.Area),new("objects","候选集合",PortType.ObjectSet),
          new("center","中心",PortType.Center),new("sort","排序",PortType.Sort),new("max","限制数量",PortType.Limit),
          new("pick","轮换",PortType.Rotation),new("view","取景名单",PortType.ViewSpec)],[new("probe","判定",PortType.Contact)]),
      "skillDamage"=>([new("value","倍率",number),new("labels","标签",PortType.Labels)],[new("damage","伤害",PortType.Damage)]),
      "skillAura"=>([new("icd","附着冷却",PortType.Cooldown)],[new("aura","附着",PortType.Aura)]),
      "skillICD"=>Setting(PortType.Cooldown),"skillLabels"=>Setting(PortType.Labels),"skillCenter"=>Setting(PortType.Center),
      "skillSort"=>Setting(PortType.Sort),"skillLimit"=>Setting(PortType.Limit),"skillRotate"=>Setting(PortType.Rotation),
      "skillCaptureStats"=>([exec,new("hit","已结算命中",PortType.HitRef)],[then,new("stored","已保存面板",PortType.StoredStats)]),
      "skillSnapshot"=>([new("stored","已保存面板",PortType.StoredStats),
        new("snapshotElement","快照时覆盖元素",PortType.Menu,false,"attack/element"),Q("snapshotWhen","覆盖条件",true),Q("snapshotScale","快照时倍率系数"),
          Q("snapshotCR","本击额外暴击率"),Q("snapshotCD","本击额外暴击伤害")],[new("setting",Types[PortType.Snapshot],PortType.Snapshot)]),"skillFlight" or "skillOrbit" or "skillSweep"=>Setting(PortType.Flight),"skillPoise"=>Setting(PortType.Poise),
      "skillBlunt"=>Setting(PortType.Blunt),"skillHalt"=>Setting(PortType.Halt),"skillReaction"=>Setting(PortType.Reaction),
      "skillAttackRead"=>([new("ref","攻击",PortType.AttackRef,true)],
        [Q("payload","随击数值"),Q("id","攻击编号"),Q("owner","持有者"),Q("attacker","攻击来源编号"),Q("cast","施放编号"),Q("generation","来源对象代次"),Q("parent","父命中编号"),Q("stage","阶段"),
         Q("frame","发射帧"),Q("due","预计命中帧"),Q("follow","是追击",true),Q("hasDamage","有伤害请求",true),Q("locked","锁定目标数"),Q("rotating","启用轮换",true),
         Q("frozen","已快照",true),Q("snapshot","快照帧"),Q("atk","快照攻击力"),Q("hp","快照生命值上限"),Q("def","快照防御力"),
         Q("elementId","伤害元素编号"),Q("em","快照元素精通"),Q("cr","快照暴击率"),Q("cd","快照暴击伤害"),Q("code","拒绝码")]),
      "skillHitRead"=>([new("ref","命中",PortType.HitRef,true)],
        [Q("hit","命中编号"),Q("ordinal","目标序号"),Q("target","目标编号"),Q("valid","目标存活",true),
         Q("attempted","尝试附着",true),Q("applied","附着成功",true),Q("blocked","冷却拦截",true),Q("reacted","触发反应",true),Q("settled","伤害已结算",true)]),
      "skillResultRead"=>([new("ref","结算",PortType.ResultRef,true)],
        [Q("settled","伤害已结算",true),Q("critical","暴击",true),Q("damage","实际伤害"),Q("absorbed","护盾吸收"),Q("hpKnown","可读扣血",true),
         Q("lost","实际扣血"),Q("count","有效目标数"),Q("applications","成功附着数"),Q("total","本次总伤害")]),
      "skillResultItem"=>([new("ref","结算",PortType.ResultRef,true)],
        [Q("exists","该项存在",true),Q("hit","命中编号"),Q("target","目标编号"),Q("settled","伤害已结算",true),
         Q("critical","暴击",true),Q("damage","实际伤害"),Q("absorbed","护盾吸收"),Q("hpKnown","可读扣血",true),
         Q("lost","实际扣血"),Q("attempted","尝试附着",true),Q("applied","附着成功",true),Q("blocked","冷却拦截",true),Q("reacted","触发反应",true)]),
      "skillCounterRead"=>([],[Q("value","计数")]),
      "skillCounterWrite"=>([exec],[then]),
      _=>([],[])
    };
  }
}

sealed partial class BlueprintPane {
  void StrikeProperties(BlueprintNode n){
    void Note(string t)=>props.Children.Add(Para(t,Dim));
    void Field(string label,string v,Action<string> set){
      var box=Box(v);box.FontSize=12;
      box.LostKeyboardFocus+=(_,_)=>{var value=box.Text.Trim();if(s.Doc.Nodes.Contains(n)&&value!=v)s.Edit(()=>set(value),false);};
      props.Children.Add(Labelled(label,box,82));
    }
    void Flag(string label,bool v,Action<bool> set)=>props.Children.Add(Check(label,v,x=>s.Edit(()=>set(x))));
    void Choice(string label,string[] names,int i,Action<int> set)=>props.Children.Add(Labelled(label,Pick(names,Math.Max(i,0),j=>{if(j>=0)s.Edit(()=>set(j));},140),78));
    if(n.Type=="skillICD"){
      Choice("类型",StrikePairs.Names,Array.IndexOf(StrikePairs.Modes,n.Text),k=>n.Text=StrikePairs.Modes[k]);
      if(n.Text=="custom")Field("冷却组",n.Key,v=>n.Key=v);
    }
    if(n.Type=="skillAura")Flag("使用伤害元素",n.Shared,v=>n.Shared=v);
    ParameterRows(n);
    switch(n.Type){
      case "skillLaunch":
        Note("判定必接。伤害和附着可单独使用，也可用相同元素合并为一击。");
        Note("攻击来源默认是持有者。接入队员后，发射时确定伤害归属与取样角色，切人不会更改在途攻击。对象无效时走拒绝。");
        Note("随击数值在发射时读取一次。命中、未命中或完成时，用「读取攻击」取得这一击留下的值。");
        foreach(var p in StrikeNodes.Options){
          bool on=n.StrikePorts?.Contains(p.Id)==true;
          bool linked=s.Doc.Links.Any(x=>x.To.Node==n.Id&&x.To.Port==p.Id);
          var button=Btn((on?"－ ":"＋ ")+(p.Id is "payload" or "attacker" or "finalPulse"?p.Label:Blueprint.PortLabel(p.Type)),()=>s.Edit(()=>{
            if(on)n.StrikePorts.Remove(p.Id);else StrikeNodes.Show(n,p.Id);
          }),on,linked?"断开连线后可以隐藏此端口":"显示或隐藏设置插口");
          button.IsEnabled=!linked;props.Children.Add(button);
        }
        Note("继续每次发射执行一次。逐目标提交后可安排追击。命中时已结算当前目标。全部结算完成只执行一次，落空也会触发。拒绝时只走拒绝出口。");break;
      case "skillCaptureStats":Note("未接线时保存持有者当前面板。接入「已结算命中」时，从该攻击的「命中时」执行，保留本目标结算时的攻击方快照，含当时已计入的攻击修正。连接到后续攻击的「快照设置 → 已保存面板」，每次执行独立保存。后续命中仍会结算其自身的修正。");break;
      case "skillSnapshot":Note("接入已保存面板时使用保存时的数值，不能同时跳过面板或继承快照。跳过角色面板时，攻击力、暴击等初始值为 0，仍在指定时刻通知快照就绪。忽略防御比例在伤害请求中设置。继承快照须由上一次攻击的快照就绪或后续命中出口触发，保留此前的面板。快照时倍率系数只乘伤害请求的倍率，未接线按 1，1.5 表示原倍率的 150%。覆盖条件只控制元素。");break;
      case "skillDamage":Note("武器技能独立于角色的普攻和战技。「不计角色增伤」按剧变反应处理增伤，仍可独立配置快照与忽略防御比例。");
        Note("基础伤害附加值在发射时读取，和攻击力乘倍率相加。伤害加成在快照时读取，0.2 表示 20%。分摊只将倍率和本节点附加值均分给判定时存活的目标。每个目标分别计算加成、反应和抗性。");Field("伤害来源",n.Text,v=>n.Text=v);
        Note("倍率 1 表示攻击力的 100%。未接附着请求时不施加元素。");break;
      case "skillAura":Note("不接冷却时每次尝试附着。纯附着可触发反应，不计算直伤或暴击。风元素攻击的受击体扩散量默认 0，单独指定时不改变对敌元素量。");break;
      case "skillProbe":Note("只对敌人判定命中。发射时固定范围和候选集合。两者同时连接时取交集。仅连接集合时按其成员锁定。");break;
      case "skillCenter":Note("「事件单体目标」只命中本次目标，忽略范围。「目标位置」以事件目标为中心判定周围对象。「当前对象位置」在命中回调或遍历中读取当前对象的坐标，适合逐个目标产生范围伤害。召唤物或领域取创建位置或当前领域中心。");break;
      case "skillPoise":Note("无冲击会保留伤害和元素附着，并将本次命中标为无冲击。例如可莉的轰轰火花不会据此击破泡影。削韧数值可独立设置。");break;
      case "skillSweep":
        Note("接「发射攻击」的飞行口。范围查询使用前台中心的矩形。每次发射保留一份快照，逐目标计算次数和间隔，最后一帧汇总结算。");
        Note("上限 0 为不限次数。步长 1 每帧检查，步长大于 1 会跳过部分帧。连续扫过包含采样帧内转向，不补算跳过的帧。");
        Note("随动作结束会在本次动作被打断、结束或切人时提前停止。关闭时跟随当前前台继续判定。");break;
      case "skillOrbit":Note("接到发射攻击的「飞行」。用无偏移圆形指定碰撞半径，逐帧绕前台移动。起始角 0° 指向生成时的正前方，正角顺时针。每个目标分别计时，命中间隔与元素附着冷却分开计算。发射一次，命中逐个回调，最后一帧汇总。");break;
      case "skillFlight":Note("「随实例取消」用于召唤物、领域或周期。来源实例到期或替换后，尚未命中的飞行任务同时取消。「退场后继续回调」让已射出的攻击保留命中、结算等执行流，沿用原实例上下文，两项不能同时开启。");Field("飞行参数",n.Key,v=>n.Key=v);
        Note("计时从发射帧或快照帧开始。排轴传入的飞行参数按快照帧加飞行帧数计算。");break;
      case "skillICD":
        if(n.Text=="pair")Note("同一角色对同一目标的附着计数由标签与规则共同决定。规则还决定重置帧和逐击附着量，部分规则也限制连击伤害。标签为「无」时每击均可附着。");
        else if(n.Text=="native")Note("选择常用组合，或切换「标签与规则」分别设置。");
        else Note("自定义冷却按持有者、本图和每个目标计数。冷却组留空时使用节点编号。");break;
      case "skillLabels":Flag("追击",n.Shared,v=>n.Shared=v);Flag("原生重击处理",n.PerCast,v=>n.PerCast=v);
        Note("追击会记下父命中编号。原生重击处理用于兼容有专属射线回调的角色。下落坠地可触发落地联动，伤害类型保持原设定，空中碰撞请勿勾选。");break;
      case "skillCounterRead" or "skillCounterWrite":
        Field("计数编号",n.Key,v=>n.Key=v);
        Choice("作用域",["施放与目标","本次施放","轮换游标"],Array.IndexOf(StrikeNodes.Modes,n.Text),k=>n.Text=StrikeNodes.Modes[k]);
        Note("同一计数编号与作用域共享。每次施放重新计数，只有写入节点会改变值。");break;
      case "skillRotate":Note("从 0 开始，按目标数量取余。使用读取与写入命中计数的轮换游标控制下一次选取。");break;
      case "skillAttackRead":Note("接发射攻击的攻击引用。快照属性在快照时取得。拒绝码 1 为参数越界，2 为时序错误，3 为元素冲突，4 为位置不可用。");break;
      case "skillHitRead":Note("接发射攻击的命中引用。在逐目标提交后、附着结果或命中时使用。");break;
      case "skillResultItem":Note("接发射攻击的结算引用。从「全部结算完成」按提交顺序读取，第一项的序号为 1。可先检查该项存在、伤害已结算、可读扣血或尝试附着。");break;
      case "skillResultRead":Note("命中时读取单目标实际伤害。全部结算完成时读取数量和总伤害。无限生命木桩没有扣血记录。");break;
    }
  }
}
