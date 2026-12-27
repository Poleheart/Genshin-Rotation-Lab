namespace Rotation;

// Presentation only. A v1 document can contain current primitives and a v2
// document can still contain old instructions. Never infer this from the
// document version or change a serialized node title to display a badge.
static class LegacyNodes {
  const string Strike="在主图预览攻击迁移，核对判定时点、快照和追击，再决定是否转换。";
  const string Mod="可在主图预览修正迁移。";
  internal static string Hint(BlueprintNode n){
    if(n==null||n.Rule!=null||SocketInterfaces.IsPanel(n))return null;
    if(n.Type=="skillSubmit")return ForType(n.Type);
    if(StrikeMigration.Old(n))return "新图使用「发射攻击」。"+Strike;
    if(n.AttackVersion==0&&n.Type is "skillProbe" or "skillAura" or "skillDamage")
      return "旧攻击接口。请与关联的攻击一起检查。"+Strike;
    if(n is {Type:"skillClock",Text:"param"})return "读取排轴参数请改用「动作参数」，可设置说明与取值范围。";
    return ForType(n.Type);
  }
  // Fresh versions of the four attack nodes and the default clock reader
  // share their type ID with older data, so never tag them in Add or F3.
  internal static string ForType(string type)=>type switch{
    "buff"=>"新图用「构造修正」接「创建 Buff」。"+Mod,
    "buffEffect" or "ruleEffect"=>"新图用「构造修正」接「创建 Buff」，保留效果槽位。"+Mod,
    "skillFieldGrant"=>"用「构造修正」或「构造敌方修正」接「绑定领域修正」。"+Mod,
    _ when ModifierMigration.OldType(type)=>"新图用「构造修正」接「绑定修正」。需要实例或叠层时接「创建 Buff」。"+Mod,
    "skillSubmit"=>"新图用「发射攻击」并在发射时锁定目标。"+Strike,
    "skillCount" or "skillFollow"=>"用「读取命中计数」「写入命中计数」控制追击，再接「发射攻击」。"+Strike,
    "skillHit"=>"新图用「判定命中」「伤害请求」和「发射攻击」，需要附着时再接「附着请求」。",
    "skillSpawn"=>"新图用「创建召唤物」节点组。按 Tab 可编辑组内的「登记召唤物」和「创建周期」。",
    "skillField"=>"新图用「创建领域」节点组。按 Tab 可编辑组内的领域成员与周期。",
    "skillObject"=>"按对象类型使用「读取召唤物」「读取领域」「读取独占境界」或「读取周期」。",
    "skillPeriod"=>"改用「创建周期」的「周期触发」出口。请复核首次延迟、间隔和停止条件。",
    "statMod" or "mount"=>"装备的旧属性修正引用。新图用「构造修正」接「绑定修正」，读取和撤销也需一起更换。",
    "unmount" or "mounted"=>"旧属性引用端口。新图用「绑定修正」生成的绑定，接「撤销修正」或「读取修正」。",
    "event"=>"新图用「当事件发生」，再单独筛选行为来源和实际目标。",
    "condition"=>"把读取值和比较结果接到「条件过滤」或「布尔分支」。",
    "skillIf"=>"用「读取变量」接比较节点与「条件过滤」。",
    "skillBranch"=>"把比较结果接到「布尔分支」，分别连接两个出口。",
    "skillAdd"=>"依次读取变量、相加、限制范围并写入变量。",
    "skillCap"=>"用条件过滤、延时执行和写入变量分别控制补满功率的时机与数值。",
    "skillRelease"=>"读取长按条件后按需延时，再接「立即结束施放」。",
    "consPick"=>"读取命之座并比较，接到「按条件取值」。",
    "activePick"=>"用「角色在场」接「按条件取值」。",
    _=>null
  };
  internal static string Prefix(BlueprintNode n)=>Hint(n)==null?"":"[旧版] ";
  internal static string Title(BlueprintNode n){
    var label=Blueprint.Title(n.Type);
    return label.EndsWith("（旧）",StringComparison.Ordinal)?label[..^3]:label;
  }
  internal static Border Badge(string hint){
    var text=T("旧版","#FFDA94",10,true);
    text.Margin=M(4,1);text.TextAlignment=TextAlignment.Center;
    var badge=new Border{CornerRadius=new CornerRadius(3),Background=B("#59432A"),Child=text,
      VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0),ToolTip="旧版节点 · 保留原有行为。\n"+hint};
    System.Windows.Automation.AutomationProperties.SetName(badge,"旧版节点");
    return badge;
  }
}
