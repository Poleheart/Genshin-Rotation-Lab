namespace Rotation;

static partial class Handbook {
  static string MissingDiagnostic(string code)=>code switch{
    "action.param.type"=>"同一动作里的同名参数使用了不同的菜单类型。统一菜单或改用不同参数名。",
    "closure.pool"=>"共享扣次组的次数、扣次条件和免扣条件必须一致。替代原生来源的效果独立计次。",
    "construct.value"=>"造物设置超出当前端口范围。查看限定数值、种类或对象编号。",
    "cycle.data"=>"值之间形成循环依赖，无法确定该先计算哪一项。",
    "formula.invalid"=>"嵌入的公式组未通过校验。打开组内检查输入、输出和引用。",
    "group.output"=>"执行组输出已经失效，或当前组展开超过上限。",
    "group.recursion"=>"节点组通过调用链再次引用自己。检查直接调用和间接调用。",
    "group.unit"=>"节点组实例的参数与接口声明的单位不匹配。",
    "launch.invalid"=>"发射攻击的输入或回调不满足当前条件。按问题列表指出的端口定位。",
    "launch.part"=>"攻击可选设置不能用于当前位置。核对攻击部件的类型与来源。",
    "launch.scope"=>"读取攻击、命中或结算引用时，已经离开有效的执行分支。",
    "literal.unit"=>"输入或常量的单位无效。重新选择有效单位并检查下游端口。",
    "menu.type"=>"两个菜单接口属于不同菜单。即使当前序号相同，也应核对选项含义。",
    "modifier.link"=>"修正定义与接收端的类型或条件不匹配。",
    "motion.length"=>"动作总帧越界。核对衔接、排队和总时长。",
    "object.aura"=>"受击体的附着参数超出范围或需要整数。",
    "object.connection"=>"连接的槽位类型、用途或对象来源不符合接收端的要求。",
    "object.shared"=>"两种对象共用同一槽位，存续重叠时可能错误替换。",
    "parameter.invalid"=>"数值超出参数允许的上下限，或整数参数收到小数。",
    "parameter.wire"=>"连线不是该参数允许的数据来源。请分别检查编译时固定与使用时求值两种情况。",
    "skill.contact"=>"命中判定的范围、附着或伤害请求没有正确提供。",
    "skill.expr.limit"=>"表达式过深或展开后超出预算。复用结果或拆分计算后再校验。",
    "skill.settings"=>"技能设置无法编译。定位问题面板中的具体设置并复核该动作定义。",
    _=>null
  };
  static (string Subject,string Repair,string Target) Diagnosis(string tag)=>tag switch{
    "cycle" or "exec"=>("循环引用","从执行入口或输出反向检查连线，切断回到自身的路径。分帧重复请用有结束条件的周期。","node/skillCycle"),
    "link" or "input" or "node" or "literal"=>("连线与端口","从提示中的节点和端口开始，核对固定编号、输入输出方向、数据单位和允许的连接数量。","faq/noflow"),
    "parameter" or "action" or "menu"=>("动作与参数","核对来源的菜单、单位和取值范围。先断开接线，用面板默认值复测，再逐个接回。","node/skillParam"),
    "actor" or "talent" or "skill" or "night" or "dew" or "stamina" or "resource"=>("角色与技能","查看当前技能入口以及所用变量、资源和角色状态，先用单个动作验证取值，再放入完整循环。","node/skillEntry"),
    "realm" or "field"=>("领域与境界","检查领域槽、依附对象、范围、成员回调与互斥组。用同一时间点的进入和离开记录复核。","faq/field"),
    "timer" or "clock"=>("计时和周期","区分周期槽、依附对象和计时对象。按创建、首次、重复、结束顺序检查每次触发。","faq/time"),
    "motion" or "timeline" or "state"=>("动作与时间轴","检查动作总帧与各状态片段的先后、边界和目标阶段。逐帧查看切换前后。","node/skillMotion"),
    "group" or "formula" or "ir"=>("节点组与编译","打开组内核对输入输出的固定编号、可用值和依赖层级。简化重复展开后校验上层调用方。","node/skillGroup"),
    "modifier" or "statMod" or "closure" or "buff"=>("修正与 Buff","依次检查创建入口、修正定义、接收集合、槽位、单位和实例的有效期。试排时对比生效前后两帧。","faq/mod"),
    "refine" or "stack" or "condition"=>("装备与叠层","检查当前图是否已有正确的叠层组，用组引用连接到目标节点。引用按编号解析，重建同名节点后要重新绑定。","node/stackGroup"),
    "event" or "shared" or "host"=>("事件与挂载","核对对象所能提供的上下文、事件定义、公开版本和读写权限，分别检查行为来源及实际目标。","faq/source"),
    "attack" or "launch" or "strike" or "reaction"=>("攻击与命中","沿执行线从发射攻击检查判定与可选设置。攻击、命中和结算的引用应在对应回调内读取。","node/skillLaunch"),
    "aura" or "touch"=>("受击与附着","先检查接收者是队员、敌人还是召唤物，再检查元素量和本次附着的时点。","node/skillSelfAura"),
    "enemy"=>("怪物工坊","核对首个登场事件、生命值、阶段和退出条件，用单个木桩检查触发帧。","node/enemyProfile"),
    "gate"=>("上场限制","检查目标队员、来源、换人等待和依附对象的存续，分别查看受理与实际到场。","node/skillGate"),
    "object" or "objects" or "pull" or "travel" or "construct"=>("对象与集合","确认对象种类、实际成员和槽位的用途。让依附对象先创建，重叠生效的不同对象使用独立槽。","node/skillSlot"),
    _=>("校验","从问题列表定位节点、端口和关联输入。确认字段的类型、允许范围和作用域。","faq/noflow")
  };
  internal static IEnumerable<GuidePage> Diagnostics(){
    using var raw=typeof(Handbook).Assembly.GetManifestResourceStream("Rotation.ManualIssues.json")!;
    foreach(var entry in J.Parse(raw).AsArray()){
      string code=entry["id"].Str(),stable=new Issue(code,IssueLevel.Error,"").DiagnosticId;
      var (subject,repair,target)=Diagnosis(code.Split('.')[0]);
      var notes=entry["messages"].AsArray().Select(x=>x.Str()).ToArray();
      string intro=MissingDiagnostic(code)??notes.FirstOrDefault()??"查看当前问题列表给出的触发条件。";
      var page=new GuidePage("error/"+stable,stable+"  ·  "+subject,"错误与警告",intro,code+" "+stable,
        "编译器  /  "+string.Join("、",entry["sources"].AsArray().Select(x=>Path.GetFileNameWithoutExtension(x.Str())))){Related=[target]};
      page.Add("定位","在蓝图的问题列表选择对应提示，按 F1 查看当次诊断。省略号代表本次实际参数或名称。");
      foreach(var note in notes.Where(x=>x!=intro))page.Add("其他触发条件",note);
      page.Add("修复建议",repair);
      page.Add("验证","执行校验，确认原编号的提示消失。使用相同的队伍、动作与种子试排，再检查原出错帧。");
      yield return page;
    }
  }
}
