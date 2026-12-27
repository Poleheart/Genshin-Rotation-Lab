namespace Rotation;
static class FormulaNames{
 internal static readonly Dictionary<string,string> Units=new(){
   ["number"]="数值",["amount"]="基础量",["factor"]="倍率",["percent"]="比例",["boolean"]="布尔"};
 internal static readonly Dictionary<string,string> Ops=new(){
   ["param"]="组输入",["input"]="读取命中",["attr"]="读取属性",["const"]="常量",["port"]="收集修正",["count"]="贡献数",["present"]="是否有贡献",["call"]="调用节点组",
   ["add"]="加法",["sub"]="减法",["mul"]="乘法",["div"]="除法",["min"]="最小值",["max"]="最大值",
   ["neg"]="相反数",["abs"]="绝对值",["round"]="四舍五入",["ceil"]="向上取整",["floor"]="向下取整",["clamp"]="限制范围",
   ["select"]="选择值",["gt"]="大于",["ge"]="大于等于",["lt"]="小于",["le"]="小于等于",["eq"]="等于",["and"]="与",["or"]="或",["not"]="非",
   ["onePlus"]="1 ＋ 比例",["minusOne"]="倍率 − 1",["scalar"]="取原始数值",["ratio"]="数值转比例",["factor"]="数值转倍率",["amount"]="数值转基础量"};
 internal static int Arity(string op)=>op switch{
   "const" or "param" or "input" or "call" or "port" or "attr" or "present" or "count"=>0,
   "scalar" or "factor" or "ratio" or "amount" or "not" or "neg" or "abs" or "floor" or "ceil" or "round" or "onePlus" or "minusOne"=>1,
   "clamp" or "select"=>3,_=>2};
 internal static string[] Inputs(string op)=>op switch{
   "clamp"=>["值","下限","上限"],"select"=>["条件","是","否"],_=>Arity(op) switch {0=>[],1=>["输入"],_=>["A","B"]}};
 internal static readonly Dictionary<string,string> Combine=new(){
   ["sum"]="求和",["sumFactor"]="同区相加",["product"]="逐份相乘",["maxFactor"]="只取最高比例",
   ["highest"]="最大值",["lowest"]="最小值",["any"]="任一成立",["all"]="全部成立",["priority"]="按优先级覆盖"};
 internal static readonly Dictionary<string,string> Fields=new(){
   ["scaling"]="倍率计算基础",["talent"]="技能倍率",["baseBonus"]="基础倍率修正",["flat"]="已合入附加值",["elementBonus"]="元素伤害加成",["universalBonus"]="通用伤害加成",
   ["dmgBonus"]="已合入伤害加成",["actorLevel"]="角色等级",["targetLevel"]="敌人等级",["defAdj"]="防御调整",["ignoreDef"]="无视防御",
   ["resistance"]="敌人抗性",["critRate"]="暴击率",["critDamage"]="暴击伤害",["weakPoint"]="命中弱点",["roll"]="暴击随机样本",["nativeCrit"]="原生暴击",
   ["group"]="伤害组系数",["elevation"]="伤害擢升",["atk"]="攻击力",["hp"]="生命值上限",["em"]="元素精通",["def"]="防御力",["frame"]="命中帧",
   ["hit"]="命中编号",["target"]="目标编号",["actor"]="队伍槽位",["sourceFrame"]="发起帧",["tag"]="攻击类型",["element"]="元素类型"};
 internal static readonly Dictionary<string,string> Probes=new(){
   ["talent"]="技能倍率",["scaled"]="倍率伤害",["flat"]="附加值",["base"]="基础伤害",["bonus"]="增伤比例",["boosted"]="增伤后伤害",["defense"]="防御系数",
   ["resist"]="抗性系数",["preCrit"]="暴击前伤害",["crit"]="暴击",["postCrit"]="暴击后伤害",["native"]="原生步骤结束",["final"]="公式结果"};
 internal static readonly Dictionary<string,string> Paths=new(){
   ["direct.damage"]="普通直伤",["reaction.direct"]="直接反应",["reaction.transform"]="剧变等反应",["reaction.amplified"]="增幅反应",["reaction.catalyzed"]="激化反应",
   ["reaction.other"]="其他反应",["untagged"]="未标注攻击类型",["unsupported"]="未开放的攻击",["simulation"]="环境伤害",["suppressed"]="伤害组受限"};
 internal static string Unit(string key)=>Units.GetValueOrDefault(key??"","数值");
 internal static string Show(double value,string unit=null)=>unit switch{
   "boolean"=>value!=0?"是":"否","factor"=>"×"+Text(value),"percent"=>Text(100*value)+"%",_=>Text(value)};
 internal static string Text(double x)=>x.ToString(x!=0&&Math.Abs(x)<1e-7?"G6":"0.#######",CultureInfo.InvariantCulture);
}
