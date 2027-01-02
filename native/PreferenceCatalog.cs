using System.Collections.Frozen;

namespace Rotation;

// The registry is the only source of defaults and of importable fields. Unknown
// fields in the local file are preserved separately and never reach a profile.
internal enum PreferenceKind { Toggle, Number, Choice, Color, Key }
internal sealed record PreferenceSpec(string Id,string Group,string Name,object Default,
  string Aliases="",string Unit="",int Min=0,int Max=0,string[] Choices=null,string Context="") {
  internal PreferenceKind Kind=>Default is bool?PreferenceKind.Toggle:Default is int?PreferenceKind.Number:
    Choices!=null?PreferenceKind.Choice:Context.Length>0?PreferenceKind.Key:PreferenceKind.Color;
  internal bool Portable=>Group is "外观" or "战斗配色" or "蓝图与时间轴" or "数值与表格" or "快捷键";
  internal bool Restart=>Id=="save.start";
  internal string Scope=>Group=="新建排轴"?"仅新建空白方案":Restart?"本机 · 下次启动":Context.Length>0?"本机 · "+Context:"本机";
  internal string Show(object value)=>Id=="compute.workers"&&value is 0?"自动":value is bool b?b?"开启":"关闭":value+Unit;
  internal string Implementation=>Id.Split('.')[0] switch {
    "appearance"=>"PreferenceTheme / Shared / Theme.xaml",
    "battle"=>"BattleColors / BattleMapDraw / Timeline / CurvePlot",
    "canvas"=>"SocketCanvas / SocketGestures / BlueprintEditor",
    "timeline"=>"Timeline / CurvePlot","table"=>"PreferenceTables / Reports / BattleColors / TargetDamage",
    "input"=>"NumericField / Timeline / BlueprintEditor","key"=>"Main / Workspace / SocketSearch / SocketGestures",
    "save"=>"PreferenceFiles / Main / Accounts / About","blank"=>"PreferenceFiles.BlankPlan",
    "compute"=>"Store / Optimizer / core/compute.cjs",
    "workspace"=>"WorkspaceCache / WorkspaceSessions / PreferenceFiles",
    _=>throw new InvalidOperationException("未登记实现位置 "+Id)
  };
  internal string TestCase=>Id.Split('.')[0] switch {
    "appearance"=>"外观与安全缩放","battle"=>"语义配色与同帧预览","canvas"=>"网格、端口命中与连线",
    "timeline"=>"刻度与定位","table"=>"精确值、表格排序与布局","input"=>"数值拖动与编辑",
    "key"=>"按键录制与上下文","save"=>"本机记录与隐私","blank"=>"新建与既有方案隔离",
    "compute"=>"固定种子串行与并行结果对照",
    "workspace"=>"切换布局、缩减后台缓存和恢复视图",
    _=>throw new InvalidOperationException("未登记验收场景 "+Id)
  };
  internal string Notification=>Restart?"启动读取":Id==WorkspaceCachePolicy.Id?"应用后立即生效":Group switch {
    "新建排轴"=>"创建时读取","保存与隐私"=>"应用后读取","快捷键" or "输入"=>"下一次输入",
    "模拟性能"=>"应用后下一次模拟生效",
    _=>"外观快照变化"
  };
  internal bool Matches(string query,object value) {
    string text=Normalize($"{Name} {Aliases} {Group} {Scope} {Show(value)} {Show(Default)} {Id} {string.Join(" ",Choices??[])}");
    return text.Contains(Normalize(query),StringComparison.OrdinalIgnoreCase);
    static string Normalize(string s)=>s.Replace(" ","").Replace("，",",").Replace("＋","+").Replace("逗号",",").Replace("空格","Space").Replace("回车","Enter");
  }
  internal bool Accept(J node,out object value) {
    value=Default;
    if(node is not System.Text.Json.Nodes.JsonValue j)return false;
    if(Kind==PreferenceKind.Number){
      if(!j.TryGetValue<int>(out int n)||n<Min||n>Max)return false;
      value=n;return true;
    }
    if(Kind==PreferenceKind.Toggle){
      if(!j.TryGetValue<bool>(out bool b))return false;
      value=b;return true;
    }
    if(!j.TryGetValue<string>(out var s)||s==null||s.Length>64)return false;
    switch(Kind){
      case PreferenceKind.Choice:if(!Choices.Contains(s))return false;break;
      case PreferenceKind.Color:if(!Regex.IsMatch(s,@"\A#[0-9A-Fa-f]{6}\z"))return false;s=s.ToUpperInvariant();break;
      case PreferenceKind.Key:if(!PreferenceKeys.Valid(this,s))return false;break;
    }
    value=s;return true;
  }
}

internal static class PreferenceCatalog {
  internal static readonly PreferenceSpec[] All=Build().ToArray();
  internal static readonly FrozenDictionary<string,PreferenceSpec> ById=All.ToFrozenDictionary(t=>t.Id);
  internal static readonly string[] Groups=All.Select(x=>x.Group).Distinct().ToArray();
  internal static readonly PreferenceSpec[] Keys=All.Where(x=>x.Kind==PreferenceKind.Key).ToArray();
  static IEnumerable<PreferenceSpec> Build(){
    const string look="外观",ink="战斗配色",canvas="蓝图与时间轴",table="数值与表格",
      input="输入",files="保存与隐私",newPlan="新建排轴";
    yield return new("appearance.theme",look,"主题","深色","夜间 白天 亮色 黑白 对比度",Choices:["深色","浅色","高对比度","跟随系统"]);
    yield return new("appearance.scale",look,"界面缩放",100,"大小 DPI 放大 缩小 Ctrl+0","%",75,200);
    yield return new("appearance.font",look,"界面字号",13,"字体 字太小 文字大小"," DIP",11,18);
    yield return new("appearance.row",look,"表格行高",28,"行距 列表"," DIP",24,48);
    yield return new("appearance.density",look,"按钮紧凑度","标准","间距 留白",Choices:["紧凑","标准","宽松"]);
    yield return new("appearance.accent",look,"强调色","#83B9FA","高亮 主题色");
    yield return new("appearance.background",look,"深色主题背景","#191C20","底色 画布 背景色");
    yield return new("battle.assist",ink,"色觉辅助","标准","色弱 色盲",Choices:["标准","蓝橙分色","紫绿分色"]);
    yield return new("battle.shapes",ink,"反应形状与文字标记",false,"色弱 辅助 反应名 时间轴");
    yield return new("battle.names",ink,"角色名颜色","按元素","队员 名字",Choices:["按元素","统一颜色"]);
    yield return new("battle.name",ink,"统一角色名色","#E6E9EE","选择统一颜色时使用");
    foreach(var (el,title,hex) in new[]{("hydro","水","#60B5FF"),("pyro","火","#FF936C"),("electro","雷","#BC9AFF"),
      ("cryo","冰","#81E8F7"),("anemo","风","#5CE3BF"),("geo","岩","#F9CC71"),("dendro","草","#B4D971"),("physical","物理","#E6E9EE")})
      yield return new("battle.element."+el,ink,title+(el=="physical"?"伤害":"元素"),hex,el);
    foreach(var (id,title,hex) in new[]{
      ("overload","超载","#FF809A"),("superconduct","超导","#B5B2FF"),("freeze","冻结","#81E8F7"),("shatter","碎冰","#B9EAFF"),
      ("melt","融化","#FFB579"),("vaporize","蒸发","#F9D283"),("crystallize","结晶","#F9CC71"),("swirl","扩散","#5CE3BF"),
      ("charged","感电","#CB9CFF"),("burn","燃烧","#FF936C"),("quicken","原激化","#B4D971"),("aggravate","超激化","#DC96FF"),
      ("spread","蔓激化","#92E67A"),("bloom","绽放","#B4D971"),("hyperbloom","超绽放","#D4A1FF"),("burgeon","烈绽放","#FF9874"),
      ("lunarCharged","月感电","#B8A6FF"),("lunarCrystallize","月结晶","#FFE195"),("lunarBloom","月绽放","#A3F1AB"),
      ("stellarSwirl","星扩散","#61E6C6"),("stellarConduct","星超导","#8BCFFF"),("core","草原核","#B4D971"),
      ("bountiful","丰穰之核","#C8F88E"),("deceit","诳言之核","#86E9AE"),("seed","草种子","#B4D971"),
      ("whirlwind","星辉风旋","#61E6C6"),("drift","流荡风旋","#61E6C6"),("domain","极星辉域","#8BCFFF"),("stellar","星烁反应","#A8CEFF")})
      yield return new("battle.reaction."+id,ink,title,hex,"元素反应 反应记录 "+id);
    yield return new("battle.buff",ink,"增益状态","#77D5AF","正面 Buff");
    yield return new("battle.debuff",ink,"减益状态","#FF936C","负面 Debuff");
    yield return new("battle.curve",ink,"曲线参考线","#AABBD0","数据曲线 对照");
    yield return new("battle.ally",ink,"战场友方","#57DFC6","我方 前台");
    yield return new("battle.enemy",ink,"战场敌方","#FF998E","敌人");
    yield return new("battle.hit",ink,"战场命中标记","#FFCB79","伤害");
    yield return new("canvas.grid",canvas,"蓝图网格","点阵","网格线 画布",Choices:["点阵","方格","隐藏"]);
    yield return new("canvas.spacing",canvas,"蓝图网格间距",24,"每格"," DIP",12,60);
    yield return new("canvas.port",canvas,"端口尺寸",11,"接口 圆点 插口 命中"," DIP",8,16);
    yield return new("canvas.stroke",canvas,"连线粗细",100,"线宽","%",60,220);
    yield return new("canvas.selection",canvas,"选中描边颜色","#83B9FA","边框 节点 蓝图");
    yield return new("canvas.snap",canvas,"移动节点吸附到网格",false,"对齐 蓝图");
    yield return new("canvas.zoom",canvas,"蓝图与时间轴缩放中心","鼠标指针","滚轮 锚点",Choices:["鼠标指针","视图中心"]);
    yield return new("timeline.unit",canvas,"战斗时间轴刻度","秒","时间单位 帧号 F60",Choices:["秒","帧"]);
    yield return new("timeline.step",canvas,"每格帧数",0,"时间轴 0 自动"," 帧",0,3600);
    yield return new("timeline.cursor",canvas,"播放头色","#76B1FA","时间线 当前位置 游标");
    yield return new("table.digits",table,"伤害小数位",-1,"显示精度 -1 沿用各视图"," 位",-1,6);
    yield return new("table.group",table,"伤害使用千分位",true,"逗号 分隔符");
    yield return new("table.wan",table,"万单位","仅时间轴","数值 万位 缩写",Choices:["仅时间轴","总览与逐击","关闭"]);
    yield return new("table.percent",table,"伤害占比小数位",1,"百分比 百分数"," 位",0,5);
    yield return new("table.width",table,"表格列宽",100,"固定宽度","%",70,200);
    yield return new("table.frozen",table,"固定左侧列",0,"冻结 首列"," 列",0,3);
    yield return new("table.sort",table,"逐击默认排序","时间顺序","伤害 顺序",Choices:["时间顺序","伤害从高到低","伤害从低到高"]);
    yield return new("table.delay",table,"悬浮提示延时",400,"工具提示 鼠标 等待"," 毫秒",0,5000);
    yield return new("input.click",input,"数值框单击中间输入",true,"双击 键盘");
    yield return new("input.speed",input,"拖动灵敏度",100,"滑动 数值框","%",20,400);
    yield return new("input.fine",input,"按 Shift 细调速度",10,"精调 微调","%",1,100);
    yield return new("input.reverse",input,"反转图表滚轮方向",false,"鼠标 缩放 蓝图 曲线 战场");
    foreach(var (id,title,key,context) in new[]{
      ("preferences","打开首选项","Ctrl+,","全局"),("run","运行模拟","Ctrl+Enter","全局"),
      ("undo","撤销排轴修改","Ctrl+Z","排轴"),("redo","重做排轴修改","Ctrl+Y","排轴"),
      ("command.find","查找命令","Ctrl+Shift+P","全局"),("area.maximize","最大化或还原区域","Ctrl+Space","全局"),
      ("editor.blueprint","打开蓝图编辑器","Shift+B","全局"),("editor.actions.add","添加动作","Shift+A","排轴"),
      ("editor.battlefield","打开二维战场","Shift+V","全局"),("editor.curves","打开数据曲线","Shift+G","全局"),
      ("editor.debug","打开逐帧调试","Shift+J","全局"),("editor.rules","打开战斗规则","Shift+R","全局"),
      ("editor.inversion","打开参数反演","Shift+I","全局"),("editor.optimizer","打开圣遗物优化","Shift+O","全局"),
      ("blueprint.search","搜索节点","Shift+A","蓝图"),("blueprint.mute","禁用或启用节点","M","蓝图")}){
      if(id=="command.find"&&!typeof(MainWin).GetMethods(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Any(m=>m.Name=="WorkspaceKey"))continue;
      yield return new("key."+id,"快捷键",title,key,"按键 "+context,Context:context);
    }
    yield return new("compute.workers","模拟性能","并行样本上限",0,"性能 多线程 核心 并发 CPU 自动 单线程 速度 优化器"," 路",0,32);
    yield return new(WorkspaceCachePolicy.Id,"模拟性能","布局切换",WorkspaceCachePolicy.All,
      "工作区 标签页 后台 缓存 内存占用 节约内存 更少内存 更快切换 响应 速度 加载 流畅 卡顿",
      Choices:[WorkspaceCachePolicy.All,WorkspaceCachePolicy.Fast,WorkspaceCachePolicy.Balanced,WorkspaceCachePolicy.Lean]);
    yield return new("save.start",files,"启动时打开","上次方案","启动页",Choices:["上次方案","首个队伍预设","新建空白方案"]);
    yield return new("save.recent",files,"最近文件数量",8,"打开 历史记录 隐私 0 关闭"," 个",0,24);
    yield return new("save.interval",files,"自动保存恢复副本间隔",0,"备份 0 关闭"," 分钟",0,120);
    yield return new("save.keep",files,"恢复副本保留数",10,"历史 备份"," 份",1,100);
    yield return new("save.mask",files,"遮罩账号列表中的 UID",false,"隐私 隐藏 练度库");
    yield return new("save.hidePaths",files,"复制诊断时隐藏本机路径",true,"隐私 脱敏 版本信息");
    yield return new("save.notice",files,"文本报告附非官方声明",true,"导出 页脚 模型局限");
    yield return new("blank.duration",newPlan,"模拟时长",24,"初值 结束时间"," 秒",1,MaxPlanSeconds);
    yield return new("blank.iterations",newPlan,"模拟次数",100,"采样次数 样本"," 次",1,1000);
    yield return new("blank.cycles",newPlan,"循环次数",1,"循环"," 次",1,200);
    yield return new("blank.delay",newPlan,"切人延迟",12,"换人"," 帧",1,120);
    yield return new("blank.enemy",newPlan,"敌人等级",100,"木桩"," 级",1,200);
    yield return new("blank.seed",newPlan,"固定随机种子",0,"随机 0 不固定","",0,int.MaxValue);
    yield return new("blank.hitlag",newPlan,"计入命中停顿",true,"卡肉");
    yield return new("blank.ignore",newPlan,"忽略元素爆发能量限制",false,"无视能量 大招");
    yield return new("blank.simulateDisplacement",newPlan,"模拟角色强制位移",true,"回位 突进");
  }
}
