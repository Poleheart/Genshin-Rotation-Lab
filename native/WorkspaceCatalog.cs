using System.Reflection;

namespace Rotation;

partial class MainWin {
 // Optional features have no build-order dependency. Only these hard-coded
 // signatures are looked up. Files never supply method names or commands.
 const BindingFlags WorkspaceFlags=BindingFlags.Public|BindingFlags.NonPublic;
 static MethodInfo WorkspaceFeature(string method,params Type[] types)=>
   typeof(MainWin).GetMethod(method,WorkspaceFlags|BindingFlags.Instance,null,types,null);
 static T PreferenceReader<T>(string name) where T:Delegate=>
   typeof(MainWin).Assembly.GetType("Rotation.Preferences")?.GetMethod(name,WorkspaceFlags|BindingFlags.Static,null,
     typeof(T).GetMethod("Invoke").GetParameters().Select(p=>p.ParameterType).ToArray(),null)?.CreateDelegate<T>();
 static readonly Func<string,string> shortcutName=PreferenceReader<Func<string,string>>("Shortcut");
 static readonly Func<string,KeyEventArgs,bool> shortcutMatches=PreferenceReader<Func<string,KeyEventArgs,bool>>("Matches");
 static bool TemporaryWorkspace {
   get {
     var type=typeof(MainWin).Assembly.GetType("Rotation.Preferences");
     return (type?.GetProperty("SafeStart",WorkspaceFlags|BindingFlags.Static)?.GetValue(null)
       ??type?.GetField("SafeStart",WorkspaceFlags|BindingFlags.Static)?.GetValue(null)) is true;
   }
 }
 static readonly MethodInfo manualPane=WorkspaceFeature("CreateManualPane");
 static readonly MethodInfo inventoryPane=WorkspaceFeature("CreateInventoryPane");

 // Stable ids also form the suffix of editor.* commands. Keep Shift+F1…F12
 // in their historical order independent of the grouping in the picker.
 static readonly (string Title,string Icon,string Group,string Id)[] editors=[
   ("队伍与环境","\uE77B","队伍与配装","team"),("动作编辑器","\uE70F","排轴编辑","actions"),("综合分析","\uE8A1","战斗分析","analysis"),
   ("战斗时间轴","\uE916","排轴编辑","timeline"),("出伤时间轴","\uE9D2","排轴编辑","damage"),("逐帧","\uE768","战斗分析","frame"),
   ("逐击伤害","\uE9F9","战斗分析","hits"),("战斗日志","\uE8A5","战斗分析","log"),
   ("伤害构成","\uE9D2","战斗分析","sources"),("目标伤害","\uE7C1","战斗分析","targets"),
   ("能量与等待","\uE945","战斗分析","energy"),("敌人阶段","\uE81C","战斗分析","phases"),
   ("反应记录","\uE9D9","战斗分析","reactions"),("添加动作","\uE710","排轴编辑","actions.add"),
   ("圣遗物优化","\uE9D9","队伍与配装","optimizer"),("蓝图编辑器","\uE943","工坊与蓝图","blueprint"),
   ("技能时间轴","\uE916","工坊与蓝图","skills"),("模组管理器","\uE8F1","工坊与蓝图","mods"),
   ("战斗规则","\uE943","规则与调试","rules"),("逐帧调试","\uE943","规则与调试","debug"),
   ("怪物工坊","\uE81C","工坊与蓝图","enemy"),("数据曲线","\uE9D2","实战与对照","curves"),
   ("元素与反应","\uE916","规则与调试","elements"),("二维战场","\uE7C1","实战与对照","battlefield"),
   ("参数反演","\uE9D9","实战与对照","inversion"),("交互排轴","\uE7C1","排轴编辑","interactive"),
   ..(inventoryPane==null?Array.Empty<(string,string,string,string)>():[("练度与背包","\uE7B8","队伍与配装","inventory")]),
   ("结果对照","\uE8FD","实战与对照","difference"),
   ("角色工坊","\uE77B","工坊与蓝图","actor"),
   ("排轴分析","\uE9D2","战斗分析","advice"),("录像转排轴","\uE714","排轴编辑","video"),
   ..(manualPane==null?Array.Empty<(string,string,string,string)>():[("使用手册","\uE897","帮助与工具","manual")])
 ];
 static string EditorId(string title)=>title=="敌人蓝图"?"enemy":editors.FirstOrDefault(e=>e.Title==title).Id;
 static string EditorTitle(string id)=>editors.FirstOrDefault(e=>e.Id==id).Title;
 static string WorkspaceId()=>Guid.NewGuid().ToString("N");

 sealed record LayoutTemplate(string Id,string Name,string Purpose,Func<Area> Create);
 IEnumerable<LayoutTemplate> WorkspaceTemplates(){
   yield return new("rotation","排轴","设置队伍、动作分区和循环次数",DefaultAreas);
   yield return new("frames","逐帧","核对每一击、同帧事件和反应",()=>
     new(true,.24,new("逐帧"),new(false,.37,new("出伤时间轴"),
       new(true,.54,new("逐击伤害"),new(false,.54,new("战斗日志"),new("反应记录"))))));
   yield return new("curves","曲线","比较能量、增益层数和伤害",()=>
     new(false,.65,new("数据曲线"),new(true,.66,new("战斗时间轴"),new("逐帧"))));
   yield return new("battlefield","战场","追踪位移、领域和多目标伤害",()=>
     new(false,.69,new(true,.17,new("队伍与环境"),new(true,.70,new("二维战场"),
       new(false,.47,new("敌人阶段"),new("目标伤害")))),new("战斗时间轴")));
   yield return new("blueprint","蓝图","从模组对象进入节点图与技能时间轴",()=>
     new(true,.225,new("模组管理器"),new(false,.65,new("蓝图编辑器"),new("技能时间轴"))));
   yield return new("interactive","交互排轴","在战场走位和瞄准，逐招试算或录制操作",()=>new("交互排轴"));
   yield return new("gear","配装","优化圣遗物，检查能量等待与伤害来源",()=>
     new(true,.18,new("队伍与环境"),new(false,.68,new("圣遗物优化"),
       new(true,.48,new("能量与等待"),new("伤害构成")))));
   yield return new("experiment","参数实验","对照观测数据、拟合与验证排轴",()=>
     new(true,.40,new("参数反演"),new(false,.64,new("数据曲线"),new("逐击伤害"))));
   yield return new("rules","规则与调试","定位首个差异帧并检查公式端口",()=>
     new(true,.34,new("战斗规则"),new(false,.67,new("逐帧调试"),
       new(true,.5,new("战斗日志"),new("逐击伤害")))));
   yield return new("advice","排轴分析","比较容错、伤害、能量与实战表现",()=>new("排轴分析"));
   yield return new("video","录像转排轴","扫描录像，核对输入与伤害，另存排轴",()=>new("录像转排轴"));
   yield return new("characters","角色工坊","编辑角色和原型，拖入队伍试排",()=>
     new(true,.72,new("角色工坊"),new("队伍与环境")));
   yield return new("elements","元素与反应","编辑反应规则，核对实战中的元素变化",()=>
     new(false,.69,new("元素与反应"),new(true,.57,new("战斗时间轴"),new("反应记录"))));
   if(manualPane!=null)yield return new("manual","使用手册","查找操作、快捷键与示例",()=>new("使用手册"));
   yield return new("enemies","怪物工坊","在怪物工坊编辑阶段与行动，检查命中范围",()=>
     new(true,.42,new("怪物工坊"),new(false,.65,new("二维战场"),
       new(true,.48,new("敌人阶段"),new("目标伤害")))));
   if(inventoryPane!=null)yield return new("inventory","练度与背包","查看档案、装备和占用",()=>new("练度与背包"));
   yield return new("comparison","排轴对照","记录一份基准，改动作后核对每项变化",()=>
     new(false,.36,new("战斗时间轴"),new(true,.39,new("动作编辑器"),new("结果对照"))));
   yield return new("inspection","逐帧排查","在战场与逐击之间定位当前帧，检查附着和命中",()=>
     new(true,.56,new(false,.62,new("二维战场"),new("出伤时间轴")),
       new(false,.45,new("逐帧"),new("逐击伤害"))));
   yield return new("calibration","模组校准","从参数依据进入节点，核对战场判定和逐击",()=>
     new(true,.21,new("模组管理器"),new(true,.59,new("蓝图编辑器"),
       new(false,.56,new("二维战场"),new("逐击伤害")))));
 }
 Area DefaultAreas()=>new(true,Math.Clamp(240/Math.Max(ActualWidth,1000),.13,.24),new("队伍与环境"),
   new(false,.48,new("战斗时间轴"),new(true,.405,new("动作编辑器"),new("综合分析"))));
}
