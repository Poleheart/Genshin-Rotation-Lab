namespace Rotation;

sealed record MenuDefinition(string Id,string Name,string[] Keys,string[] Labels){
  internal string Hint=>Name+" · "+string.Join("　",Labels.Select((s,i)=>i+" "+s));
  internal string Option(int index)=>"option."+Keys[index];
}
static class MenuCatalog {
  internal const string Shape="skillRange/shape", Weapon="object/weapon", Motion="object/animation", ChanceMode="action/chance", SlideDirection="action/slideDirection";
  internal static bool IsNode(string type)=>type is "menuValue" or "menuSelect";
  internal static string Domain(string type,string field,bool expanded=false)=>ParameterFields.Canonical(field) switch{
    "shape" when type==EnemyActions.Geometry=>"enemyGeometry/shape",
    "shape"=>Shape,
    "who" when type=="bindMod"=>"skillStat/who",
    "tag" when type=="bindMod"=>"skillAttackMod/tag",
    "policy" when type is "skillSpawn" or "skillField" or "skillZone" or "skillHost" or "skillCycle"=>"object/repeat",
    "anchor"=>"field/anchor",
    "element" when type is "skillDamage" or "skillHit" or "skillResist"=>"attack/element",
    "cfg.element" when type=="eventElement"=>"attack/element",
    "element" when type=="skillAura"=>"aura/element",
    "tag" when type=="skillDamage"&&expanded=>"attack/tag.v2",
    "tag" when type is "skillHit" or "skillDamage"=>"attack/tag",
    "cfg.stat" when type is "skillHitStat" or "statMod" or "buffEffect" or "skillAttackMod" or "skillStat" or "skillFieldGrant" or "buff"=>"effect/stat",
    "cfg.op1" or "cfg.op2"=>"condition/compare",
    _=>type+"/"+ParameterFields.Canonical(field)
  };
  static readonly Lazy<Dictionary<string,MenuDefinition>> Catalog=new(Build);
  internal static IReadOnlyDictionary<string,MenuDefinition> All=>Catalog.Value;
  internal static MenuDefinition Find(string id)=>id==null?null:All.GetValueOrDefault(id);
  static Dictionary<string,MenuDefinition> Build(){
    Dictionary<string,MenuDefinition> table=new();
    foreach(string type in Blueprint.Types.Concat(EnemyGraph.Parts.Keys).OrderBy(t=>t=="skillRange"?0:1))
    foreach(bool modern in type=="skillDamage"?new[]{false,true}:new[]{type=="skillProbe"}){
      if(IsNode(type)||type is "skillGroup" or "formulaGroup"||StrikeNodes.ChannelType(type,out _))continue;
      var n=new BlueprintNode{Type=type,Area=new(),Timing=new(),Launch=new(),Offer=new(),Binding=new()};
      StrikeNodes.Init(n,modern);
      foreach(var opt in ParameterFields.Options(n).Where(x=>x.Choices!=null&&x.Type!=PortType.Boolean)){
        string id=Domain(type,opt.Id,n.AttackVersion==2);
        string[] keys=opt.Keys??opt.Choices;
        // Every consumer of one menu must share the same stable option order.
        if(table.TryGetValue(id,out var earlier)){
          if(!earlier.Keys.SequenceEqual(keys))throw new InvalidOperationException("菜单选项不一致 "+id+" "+type);
          continue;
        }
        string label=id switch{
          Shape=>"形状", "object/repeat"=>"重施方式","field/anchor"=>"领域锚点","attack/element"=>"伤害元素",
          "aura/element"=>"附着元素","attack/tag"=>"伤害类型（原有五类）","attack/tag.v2"=>"伤害类型","skillDamage/arkhe"=>"始基力","effect/stat"=>"效果属性",
          "condition/compare"=>"条件比较",_=>Blueprint.Title(type)+" · "+opt.Label
        };
        table[id]=new(id,label,keys,opt.Choices);
      }
    }
    // The default skillICD prototype only exposes the preset selector.
    table.Add("skillICD/icdTag",new("skillICD/icdTag","附着标签",StrikePairs.Tags,StrikePairs.TagNames));
    table.Add("skillICD/icdGroup",new("skillICD/icdGroup","冷却规则",StrikePairs.Rules,StrikePairs.RuleNames));
    table.Add(SlideDirection,new(SlideDirection,"移步方向",["back","forward","left","right"],["后退","前进","向左","向右"]));
    table.Add(ChanceMode,new(ChanceMode,"概率判定",["random","guaranteed"],["按原概率","必定触发"]));
    // Same ordinal order as action.AnimationState. Saved choices use stable keys.
    table.Add(Motion,new(Motion,"动作状态",
      ["idle","normal","charge","plunge","skill","burst","aim","dash","jump","walk","swap"],
      ["待机","普通攻击","重击","下落攻击","元素战技","元素爆发","瞄准","冲刺","跳跃","行走","切换角色"]));
    // Same order as info.WeaponClass. Keep the existing numeric socket intact.
    table.Add(Weapon,new(Weapon,"武器类型",[..GearDefinition.Types],["单手剑","双手剑","长柄武器","弓","法器"]));
    return table;
  }
  internal static void Configure(BlueprintNode n,string id,string key=null){
    var spec=Find(string.IsNullOrEmpty(id)?Shape:id);
    if(spec==null){n.Key=id;n.Text=key;n.Name="未知菜单";return;}
    n.Key=spec.Id;
    n.Text=spec.Keys.Contains(key)?key:spec.Keys[0];
    n.Name=spec.Name;n.Width=Math.Max(n.Width,270);
  }
  internal static double? Selected(BlueprintNode n){
    var spec=Find(n.Key);if(spec==null)return null;
    int i=Array.IndexOf(spec.Keys,n.Text);return i<0?null:i;
  }
  internal static void Check(BlueprintNode n,List<Issue> issues){
    if(Selected(n)==null)issues.Add(new("menu.value",IssueLevel.Error,"菜单类型或选项已经失效，请重新选择。",n.Id));
    if(n.Overrides?.Values.Any(x=>!double.IsFinite(x))==true)issues.Add(new("menu.branch",IssueLevel.Error,"菜单分支必须使用有限数值。",n.Id));
  }
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
    var d=Find(n.Key);if(d==null)return ([],[]);
    var menu=new PortDef("menu",d.Name,PortType.Menu,false,d.Id);
    if(n.Type=="menuValue")return ([],[menu,new("value","序号",PortType.Number)]);
    return ([menu,..d.Keys.Select((_,i)=>new PortDef(d.Option(i),d.Labels[i],PortType.Number))],[new("value","结果",PortType.Number)]);
  }
  // Keep saved menu ids stable. Only the migrated receiver and tag inputs
  // may share their old domains, and only with identical ordinal meanings.
  static string Family(string id)=>id switch{
    "skillHealBonus/who" or "skillAttackMod/who" or "skillReact/who"=>"skillStat/who",
    "skillReact/tag"=>"skillAttackMod/tag",
    _=>id
  };
  internal static bool Mismatch(PortDef a,PortDef b){
    if(a.Type!=PortType.Menu||b.Type!=PortType.Menu||a.MenuId==b.MenuId)return false;
    // The original seven-element output remains a valid particle choice.
    // The wider menu must never feed "none" back into elemental application.
    if(a.MenuId=="aura/element"&&b.MenuId=="skillParticle/element")return false;
    if(a.MenuId=="attack/tag"&&b.MenuId=="attack/tag.v2")return false;
    return Family(a.MenuId)!=Family(b.MenuId)||Find(a.MenuId) is not {} left||Find(b.MenuId) is not {} right||
      !left.Keys.SequenceEqual(right.Keys);
  }
  internal static string Conflict(PortDef from,PortDef to)=>"菜单「"+Find(from.MenuId)?.Name+"」不能作为「"+Find(to.MenuId)?.Name+"」。要按编号转换，请使用「序号」输出。";
  internal static bool Valid(string domain,double value)=>domain==null||Find(domain) is {} menu&&value>=0&&value<menu.Keys.Length&&Math.Truncate(value)==value;
  // The two-argument version is used inside a formula. Its reader has
  // already supplied defaults, so a null here is a failed dependency.
  internal static double? Calculate(BlueprintNode n,Func<string,double?> read)=>Calculate(n,read,_=>true);
  internal static double? Calculate(BlueprintNode n,Func<string,double?> read,Func<string,bool> wired){
    var m=Find(n.Key);double? choice=wired("menu")?read("menu"):Selected(n);
    if(n.Type=="menuValue")return Selected(n);
    if(m==null||choice is not double x||x!=Math.Truncate(x)||x<0||x>=m.Keys.Length)return null;
    string port=m.Option((int)x);
    return wired(port)?read(port):n.Overrides.GetValueOrDefault(m.Keys[(int)x],x);
  }
  internal static JsonNode Emit(BlueprintNode n,Dictionary<string,BlueprintLink> wires,Func<string,J> read){
    var m=Find(n.Key);
    J Const(double v)=>new Obj{["const"]=v};
    J Input(string key,double value)=>wires==null||wires.ContainsKey(n.Id+"\u0001"+key)?read(key):Const(value);
    if(n.Type=="menuValue")return Const(Selected(n)??0);
    var args=new Arr(Input("menu",Selected(n)??0));
    for(int i=0;i<m.Keys.Length;i++)args.Add(Input(m.Option(i),n.Overrides.GetValueOrDefault(m.Keys[i],i)));
    return new Obj{["op"]="menu",["key"]=n.Id,["args"]=args};
  }
}
