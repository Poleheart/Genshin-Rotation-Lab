namespace Rotation;

// A signature lives on a reusable value. Its receiver, lifetime, slot,
// remaining uses, and instance number only exist at the binding site.
sealed class ModSignature {
  internal const string Direct="direct.damage",Panel="panel.stat",Attack="hit.stat",Given="heal.given",Received="heal.received",Reaction="reaction.bonus",Shield="shield.strength",Flat="hit.flat",Contributor="reaction.contributor",Stamina="action.stamina",Poise="action.poise",Cooldown="action.cooldown";
  public string Step {get;set;}=Panel;
  public string Side {get;set;}="recipient";
  public string Sample {get;set;}="capture";
  public string Alias {get;set;}="";
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string CostGroup {get;set;}
  internal static readonly Dictionary<string,string> Steps=new(){
    [Panel]="面板属性",[Attack]="命中属性",[Given]="治疗加成",[Received]="受治疗加成",[Reaction]="反应加成",[Direct]="直接伤害",[Shield]="护盾强效",[Flat]="命中基础伤害附加值",[Contributor]="反应参与者属性",[Stamina]="动作体力消耗",[Poise]="受到削韧降低",[Cooldown]="动作冷却时间"
  };
  internal static readonly Dictionary<string,string> Sides=new(){
    ["actor"]="攻击来源",["target"]="命中目标",["recipient"]="接收者",["healer"]="治疗来源"
  };
  internal static readonly Dictionary<string,string> Samples=new(){
    ["capture"]="绑定时捕获",["live"]="请求时实时读取",["launch"]="发射时快照"
  };
  internal static readonly Dictionary<string,string> TagLabels=new(ActorOps.Filters){
    ["bloom"]="绽放",["bountiful"]="丰穰之核",["hyperbloom"]="超绽放",["burgeon"]="烈绽放",["lunarbloom"]="月绽放",
    ["electrocharged"]="感电",["lunarcharged"]="月感电 · 反应",["directlunarcharged"]="月感电 · 直接",
    ["lunarcrystallize"]="月结晶 · 反应",["directlunarcrystallize"]="月结晶 · 直接",
    ["overload"]="超载",["burning"]="燃烧",["superconduct"]="超导",["aggravate"]="超激化",
    ["untyped"]="无特定伤害类型",["slash"]="斩击",["pierce"]="穿刺",["nightsoul"]="夜魂性质",
    ["attackModified"]="可接受攻击属性修正",["amped"]="蒸发或融化",["catalyzed"]="激化伤害",["swirl"]="扩散",["reactionstellarswirl"]="星扩散 · 反应",
    ["swirlcryo"]="冰元素扩散",["swirlpyro"]="火元素扩散",["swirlhydro"]="水元素扩散",["swirlelectro"]="雷元素扩散",
    ["hitphysical"]="物理伤害",["hitpyro"]="火元素伤害",["hithydro"]="水元素伤害",["hitcryo"]="冰元素伤害",
    ["hitelectro"]="雷元素伤害",["hitdendro"]="草元素伤害",["hitanemo"]="风元素伤害",["hitgeo"]="岩元素伤害",["plungeImpact"]="下落坠地",
    ["vaporize"]="蒸发",["melt"]="融化",["noImpulse"]="无冲击"
  };
  internal static readonly Dictionary<string,string> CooldownActions=new(){["skill"]="战技",["burst"]="爆发",["special_skill"]="特殊战技"};
  internal static readonly Dictionary<string,string> CostActions=new(){["charge"]="重击",["dash"]="冲刺"};
  internal static bool KnownTag(string value)=>value!="any"&&(TagLabels.ContainsKey(value)||value=="lunarbploom");
  internal static string Stage(J j)=>string.IsNullOrEmpty(j?["step"].Str())?Direct:j["step"].Str();
  internal static bool IsDirect(J p)=>Stage(p)==Direct;
  internal static bool HasStat(string step)=>step is Panel or Attack or Contributor;
  internal static IEnumerable<string> StatsFor(string step)=>step==Contributor?["em","cr","cd"]:
    step==Attack?Blueprint.Stats.Where(x=>!x.EndsWith("_res")&&!x.EndsWith("_duration_reduction")&&x is not ("movespd%" or "taken%")):Blueprint.Stats;
  internal static bool TakesHit(string step)=>step is Direct or Attack or Flat or Contributor;
  internal static string Participant(string step)=>step switch{Panel or Received or Shield or Stamina or Poise or Cooldown=>"recipient",Given=>"healer",_=>"actor"};
  internal static string SideOf(J j)=>string.IsNullOrEmpty(j?["side"].Str())?Participant(Stage(j)):j["side"].Str();
  internal static string StatUnit(string stat)=>stat is "em" or "hp" or "atk" or "def" or "base_atk" or "base_hp" or "base_def"?"amount":"percent";
  internal static string Unit(BlueprintNode n)=>n.Modifier?.Step switch{
    Direct=>n.Offer?.Unit??"percent",_=>UnitOf(n.Modifier?.Step,n.Stat)
  };
  internal static string UnitOf(string step,string stat)=>step==Flat?"amount":HasStat(step)?StatUnit(stat??"em"):"percent";
  internal static string Kind(string step)=>step switch{Attack or Flat or Contributor=>"attack",Received=>"healBonus",Shield=>"shieldBonus",Stamina=>"stamina",Cooldown=>"cooldown",Poise=>"poiseReduction",Reaction=>"react",Direct=>"port",_=>"stat"};
  internal static string Key(BlueprintNode n)=>n.Modifier?.Step==Direct?n.Offer?.Port:
    !string.IsNullOrWhiteSpace(n.Modifier?.Alias)?n.Modifier.Alias:n.Modifier?.Step+(HasStat(n.Modifier?.Step)?"."+n.Stat:"");
  internal static void Select(BlueprintNode n,string step,string stat=null,J port=null){
    string sample=n.Modifier?.Sample??"capture";
    n.Modifier=new(){Step=step,Side=port==null?Participant(step):SideOf(port),Sample=sample=="launch"&&step!=Direct?"capture":sample};
    n.Stat=HasStat(step)?stat??"em":step==Given?"heal":"";
    n.BuffKind=Kind(step);n.Tags="";n.Offer=null;
    if(step==Direct){
      n.Offer=new();
      if(port!=null){n.Offer.Port=port["id"].Str();n.Offer.Unit=port["unit"].Str();}
    }else if(port!=null)n.Modifier.Alias=port["id"].Str();
  }
  internal static void Declare(J j,string stage,string stat=null){
    var p=j.AsObject();
    p["step"]=stage;p["side"]=Participant(stage);
    p["needs"]=stage switch{Attack or Flat or Contributor or Direct=>"hit",Given or Received=>"heal",Reaction=>"reaction",_=>"none"};
    p.Remove("default");p.Remove("required");p.Remove("stat");
    if(HasStat(stage))p["stat"]=stat??"em";
    p["unit"]=UnitOf(stage,stat);
    p["combine"]=stage==Direct?"sumFactor":"sum";
  }
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
    string unit=Unit(n);
    var ports=new List<PortDef>{new("value",FormulaNames.Unit(unit),FormulaOps.Unit(unit),true),new("gate","适用条件",PortType.Boolean)};
    if(n.Modifier?.Step==Direct){
      ports.Add(new("objects","目标集合",PortType.ObjectSet));
      ports.Add(new("priority","优先级",PortType.Number));
      if(n.Offer?.Limit>0)ports.Add(new("free","免扣条件",PortType.Boolean));
    }
    return (ports.ToArray(),[new("effect","修正定义",PortType.ModDefinition)]);
  }
  internal static void Validate(BlueprintDoc d,BlueprintNode n,List<Issue> issues){
    void Fail(string message)=>issues.Add(new("modifier.signature",IssueLevel.Error,message,n.Id));
    var spec=n.Modifier;
    if(spec==null||!Steps.ContainsKey(spec.Step??"")){Fail("缺少修正步骤，请选择端口。");return;}
    if(spec.Side!=Participant(spec.Step)&&!(spec.Step==Direct&&spec.Side=="target"))Fail("端口作用侧与步骤不一致。");
    if(!Samples.ContainsKey(spec.Sample??"")||spec.Sample=="launch"&&spec.Step!=Direct)Fail("此步骤不能在发射时采样。");
    if(spec.Step==Direct)RuleOffer.Validate(n,Fail);
    else if(n.Offer!=null)Fail("当前端口不能提供直接伤害或扣次。");
    if(HasStat(spec.Step)&&!StatsFor(spec.Step).Contains(n.Stat))Fail("未知的修正属性。");
    if(!string.IsNullOrEmpty(spec.CostGroup)&&(spec.Step!=Stamina||
      !System.Text.RegularExpressions.Regex.IsMatch(spec.CostGroup,@"\A[a-zA-Z_][a-zA-Z0-9_.-]{0,95}\z")))
      Fail("体力互斥组仅用于动作体力消耗。以字母或下划线开头，可用英文字母、数字、下划线、点和短横线，最长 96 字符。");
    if(spec.Step is Attack or Flat or Contributor or Reaction or Stamina or Cooldown)foreach(var tag in (n.Tags??"").Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
      if(spec.Step==Stamina?!CostActions.ContainsKey(tag):spec.Step==Cooldown?!CooldownActions.ContainsKey(tag):!KnownTag(tag))Fail("未知动作或伤害标签「"+tag+"」。");
    var seen=new HashSet<string>();
    void Inputs(BlueprintNode node,string port,string entry=null){
      entry??=port;
      foreach(var link in d.Links.Where(l=>l?.To?.Node==node.Id&&(port==null||l.To.Port==port))){
        var src=d.Nodes.FirstOrDefault(x=>x?.Id==link.From?.Node);
        if(src==null||!seen.Add(src.Id))continue;
        bool readsAttack=src.Type=="eventTag"||src.Type=="eventElement"&&!d.Links.Any(w=>w?.To?.Node==src.Id&&w.To.Port=="elementId");
        if(readsAttack||src.Type is "strikeInfo" or "strikeOutcome"||
           src.Type=="eventData"&&src.Text is "damage" or "crit" or "hit"){
           if(!TakesHit(spec.Step)&&!(spec.Step==Reaction&&readsAttack)||entry=="value"&&spec.Sample!="live")
             issues.Add(new("modifier.context",IssueLevel.Error,$"{Steps[spec.Step]} · {Key(n)} 不能在此时读取命中信息。来源 {src.Name}（{src.Id}）→ {n.Name}（{n.Id}）。",n.Id,entry));
        }
        if(!Blueprint.Ports(src).In.Any(x=>x.Type==PortType.Exec))Inputs(src,null,entry);
      }
    }
    Inputs(n,"value");seen.Clear();Inputs(n,"gate");
  }
}

sealed partial class BlueprintPane {
  void ModifierProps(BlueprintNode n){
    if(n.Modifier==null)ModSignature.Select(n,ModSignature.Panel);
    var spec=n.Modifier;
    var step=spec.Step;
    props.Children.Add(Para("可复用的纯定义。连接到「绑定修正」或「创建 Buff」才会生效。",Green));
    props.Children.Add(Labelled("结算步骤",KeyPick(ModSignature.Steps.Select(p=>(p.Key,p.Value)),step,v=>s.Edit(()=>ModSignature.Select(n,v))),77));
    var choices=w.RulePorts().Where(p=>ModSignature.Stage(p)==step).ToArray();
    if(choices.Length>0){
      var labels=choices.Select(p=>p["name"].Str()+" · "+p["id"].Str()+"  "+FormulaNames.Unit(p["unit"].Str()));
      props.Children.Add(Labelled("已知端口",Pick(labels.Prepend(step==ModSignature.Direct?"保留原签名":"内建属性"),
        1+Array.FindIndex(choices,p=>p["id"].Str()==ModSignature.Key(n)&&p["unit"].Str()==ModSignature.Unit(n)&&ModSignature.SideOf(p)==spec.Side),i=>{
          if(i==0){if(step!=ModSignature.Direct)s.Edit(()=>spec.Alias="");return;}
          var p=choices[i-1];
          s.Edit(()=>{
            if(step!=ModSignature.Direct)ModSignature.Select(n,step,p["stat"].Str(),p);
            else{n.Offer.Port=p["id"].Str();n.Offer.Unit=p["unit"].Str();spec.Side=ModSignature.SideOf(p);}
          });
        }),77));
    }
    if(ModSignature.HasStat(step)&&string.IsNullOrEmpty(spec.Alias))
      props.Children.Add(Labelled("属性",KeyPick(ModSignature.StatsFor(step).Select(x=>(x,StatName(x))),n.Stat,k=>s.Edit(()=>n.Stat=k)),77));
    props.Children.Add(Para(ModSignature.Key(n)+"  ·  "+ModSignature.Sides.GetValueOrDefault(spec.Side)+"  ·  "+FormulaNames.Unit(ModSignature.Unit(n)),Blue));
    props.Children.Add(Labelled("取值时点",KeyPick(ModSignature.Samples.Where(p=>p.Key!="launch"||step==ModSignature.Direct)
      .Select(p=>(p.Key,p.Value)),spec.Sample,k=>s.Edit(()=>spec.Sample=k)),77));
    if(spec.Sample!="launch")props.Children.Add(Para("接入「创建 Buff」时，闭包可显式选择实时输入或自定义变化规律。实际取值帧见调试记录。"));
    if(step==ModSignature.Direct)props.Children.Add(Para(spec.Sample switch{
       "launch"=>"发射前执行线完成后，冻结本次攻击的数值。飞行中失效仍按原值，条件和次数逐目标判断。",
       "live"=>"命中时重新计算数值。绑定到期后停止提供。",
       _=>"绑定时保存初始值，可写入存储值。绑定到期后停止提供。"
    },Green));
    if(step==ModSignature.Stamina){
      var group=Box(spec.CostGroup??"");
      group.LostKeyboardFocus+=(_,_)=>{
        string key=group.Text.Trim();
        if((spec.CostGroup??"")!=key)s.Edit(()=>spec.CostGroup=key.Length>0?key:null);
      };
      props.Children.Add(Labelled("互斥组",group,77));
      props.Children.Add(Para("留空时与其他修正相加。同一角色、同一动作只取组内生效的非零最小值。可用 utility-dash 与队伍冲刺天赋互斥。"));
    }
    if(step is ModSignature.Attack or ModSignature.Flat or ModSignature.Contributor or ModSignature.Reaction or ModSignature.Stamina or ModSignature.Cooldown){
      var allowed=step==ModSignature.Stamina?ModSignature.CostActions:step==ModSignature.Cooldown?ModSignature.CooldownActions:ModSignature.TagLabels;
      var tags=Box(n.Tags);
      tags.LostKeyboardFocus+=(_,_)=>{if(n.Tags!=tags.Text.Trim())s.Edit(()=>n.Tags=tags.Text.Trim());};
      props.Children.Add(Labelled("标签",tags,77));
      props.Children.Add(Para("留空匹配全部。多个标签用英文逗号分开。"));
      props.Children.Add(Wrap(allowed.Keys.Where(k=>k!="any").Select(key=>Btn(allowed[key],()=>s.Edit(()=>{
        var list=(n.Tags??"").Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).ToList();
        if(!list.Remove(key))list.Add(key);n.Tags=string.Join(",",list);
      }),n.Tags?.Split(',').Contains(key)==true)).ToArray()));
    }
    if(step==ModSignature.Direct)OfferProps(n,true);
    else props.Children.Add(Para(step==ModSignature.Shield?"队伍护盾吸收伤害时，每条有效绑定结算一次。需要限定持有者在场时，可将「场上角色」属性接到适用条件。":
      step==ModSignature.Poise?"按接收者受击时的状态结算。每个 50% 使所受削韧值减半，多个修正相乘。需要在受击设置中填写削韧值。":
      step==ModSignature.Cooldown?"新冷却进入队列时按百分比调节，已开始的冷却保持原值。−15% 把 600 帧改为 510 帧。标签留空匹配战技、爆发和特殊战技。允许 −100% 至 10000%，叠加后最低为 0 帧。":
      step==ModSignature.Stamina?"在该角色检查、消耗体力时按比例修正。−100% 表示免体力，留空匹配重击与冲刺。":
      step==ModSignature.Received?"治疗到达接收者时参与结算。不会增加给出者的治疗加成。":
      step==ModSignature.Contributor?"月感电、月结晶或星扩散逐人结算时，仅改变本人的元素精通、暴击率或暴击伤害。":
      step==ModSignature.Flat?"在命中时将数值加到基础伤害，之后再结算伤害加成、暴击、防御和抗性。直伤公式读取的基础伤害已包含此值。":
      step==ModSignature.Attack?"只修改匹配的攻击，不改变角色面板。":"绑定到原生属性入口，关闭局部直伤规则仍然生效。"));
  }
}
