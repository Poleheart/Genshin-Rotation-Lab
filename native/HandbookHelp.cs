namespace Rotation;

static partial class Handbook {
  static string RuleHelp(string id,string label,string[] args)=>id switch{
    "param"=>"接收调用方传入的组参数。编号和单位必须与调用端一致。",
    "input"=>"从这一次命中读取所选字段。选择命中记录可核对取样帧与角色。",
    "attr"=>"读取命中结算时对应的属性值。倍率、比例和基础量要按端口单位使用。",
    "const"=>"提供一个固定输入。比例与倍率分别表示增加量和最终乘数。",
    "port"=>"按指定的合并规则收集这个端口收到的修正。将结果接进结算链才会影响组输出。",
    "count"=>"统计命中时这个端口实际接收的贡献数量。",
    "present"=>"判断本次是否有贡献。贡献为零与没有贡献是不同的情况。",
    "call"=>"调用另一张规则图。按组接口传值并取得结果，检查引用层级避免循环。",
    "onePlus"=>"将比例转换为倍率。20% 转为 1.2 倍。",
    "minusOne"=>"从倍率中减 1 得出比例。1.2 倍转为 20%。",
    "scalar"=>"取出当前量的底层数值。例如 20% 的比例对应 0.2。",
    "ratio"=>"将数值按比例解释。原始数值 0.2 对应 20%。",
    "factor"=>"将数值按倍率解释。1.2 表示乘以 1.2。",
    "amount"=>"将原始数值标记为可参与基础量运算的值。",
    _=>Operation(id)??label+"。按接入的值与单位计算。"
  };
  static string Operation(string t)=>t switch{
    "add"=>"输出 A 与 B 的和。相加前检查两项的单位。",
    "sub" or "subtract"=>"输出 A 减去 B 的差。交换端口会改变符号。",
    "mul" or "multiply"=>"输出 A 和 B 的乘积。检查输入是百分比还是最终倍率。",
    "div" or "divide"=>"输出 A 除以 B 的商。应先排除除数为零的情况。",
    "neg" or "negate"=>"求输入的相反数。",
    "abs"=>"取绝对值，保留数值的大小。",
    "min"=>"选择两个输入中较小的值。可用固定值作为上限。",
    "max"=>"选择两个输入中较大的值。可用固定值作为下限。",
    "round"=>"将输入四舍五入到整数。",
    "floor"=>"取不大于输入的最大整数。−1.2 得到 −2。",
    "ceil"=>"取不小于输入的最小整数。−1.2 得到 −1。",
    "clamp"=>"把输入限制在指定的上下限之间。先检查上下限的顺序。",
    "gt"=>"当 A 大于 B 时返回真。",
    "ge"=>"当 A 大于或等于 B 时返回真。",
    "lt"=>"当 A 小于 B 时返回真。",
    "le"=>"当 A 小于或等于 B 时返回真。",
    "eq"=>"比较两个输入是否相等。",
    "ne"=>"比较两个输入是否不相等。",
    "and"=>"两个条件都成立才返回真。",
    "or"=>"两个条件中至少一项成立就返回真。",
    "not"=>"反转输入条件的真假。",
    "select"=>"按条件选择「是」或「否」对应的值。若要控制执行顺序，请使用分支节点。",
    _=>null
  };
  static string PortNote(string type,string id,bool input)=>(type,id,input) switch{
    ("listen","target",false)=>"实际作用对象，某些事件可以没有目标。",
    ("listen","source",false)=>"产生行为的角色。经过转发后可能与发布者不同。",
    ("sampleObject","index",true)=>"从 0 开始取样。索引 0 读集合中第一个对象。",
    ("skillResultItem","index",true)=>"从 1 开始。先检查「该项存在」，再使用该目标的结算值。",
    ("sharedRead","attribute",false)=>"由指定效果槽位的属性决定。用「实例有效」区分实例不存在和编号为 0。",
    ("sharedRead","value",false)=>"当前实例中指定槽位的存储值。读取前核对公开名、槽位编号和版本。",
    ("sharedRead","canRead",false)=>"说明此时能否计算修正。存储值和参与结算的实际值可以不同。",
    ("skillRange","limit",true)=>"填 0 表示不按数量截断。与判定命中的限制数量分开检查。",
    ("skillRange","width",true)=>"圆形使用半径，矩形使用宽度。单位为米。",
    ("skillProbe","objects",true)=>"用集合限定候选，再核对空间范围和判定时点。",
    ("skillLaunch","snapshot",true)=>"决定从何时取得伤害所需的角色面板。",
    ("skillLaunch","flight",true)=>"用于设置发射和判定之间的飞行过程。",
    ("skillLaunch","poise",true)=>"提供此次攻击的削韧设置，和生命值伤害分别处理。",
    ("skillLaunch","blunt",true)=>"提供本次攻击的钝击标记。",
    ("skillLaunch","halt",true)=>"提供命中时的卡肉设置。",
    ("skillLaunch","reaction",true)=>"为攻击指定反应类型。对目标施加元素还需检查附着输入。",
    ("skillLaunch","attacker",true)=>"指定发起攻击的对象。持有者与攻击来源可分别从「读取攻击」核对。",
    ("skillLaunch","payload",true)=>"随这次攻击保存数值。用「读取攻击」的随击数值取回。",
    ("skillLaunch","contact",false)=>"每个目标分别触发。只希望整次攻击执行一次时，请检查「全部结算完成」。",
    ("skillCycle","slot",true)=>"将同一周期槽连到停止、读取或重排节点，区分不同计时任务。",
    ("skillCycle","host",true)=>"将周期依附于指定对象的生命周期。对象引用与周期槽作用不同。",
    ("skillCycle","interval",true)=>"表示相邻两次触发之间的帧数。改变下一次触发可使用「重排下次触发」。",
    ("skillCycle","then",false)=>"登记周期后执行一次。重复执行的操作应当连接「周期触发」。",
    ("skillCycle","pulse",false)=>"每次到达触发帧时执行。从这里接入需要重复的执行流。",
    ("skillCycle","first",true)=>"首次触发相对创建时刻的延迟。填 0 时先执行「继续」。",
    ("skillCycle","count",true)=>"达到次数上限后停止。0 表示不按次数限制。",
    ("skillRetime","duration",true)=>"从现在起计算，替换原定的下一次触发时间。",
    (_, "slot",true)=>"同一对象的操作要使用对应槽位。不要将槽引用当作执行线。",
    (_, "duration",true)=>"单位为帧，60 帧为 1 秒。",
    _=>null
  };
  static string Overview(string type,PortDef[] ins,PortDef[] outs,string op=null){
    if(op!=null)return RuleHelp(op,FormulaNames.Ops.GetValueOrDefault(op,op),FormulaNames.Inputs(op));
    if(Operation(type) is string operation)return operation;
    return Meaning(type)??"当前构建尚未核对该节点的行为。请按实际接口和编译诊断确认。";
  }
}
