namespace Rotation;

static class CalibrationExamples {
 internal sealed record Recipe(string Id,string Title,string Metric,string Anchor,string Condition,double? Reference=null,string Unit="");
 internal static readonly Recipe[] All=[
  new("aloha","阿罗夏 · 长按到首次命中","frames","指示区消失 → 标靶受击闪光","松手画面作锚，标靶受击闪光作观测。F444 飘字晚于受击，不能代替接触帧。",19),
  new("sandrone","桑多涅 · 稳转速度","speed","稳定转动起点 → 稳定转动终点","按实际方向累计角度，剔除起转与停手。演示暂取 ±1 录像帧，未计角度读数误差。同片重叠窗口只计一次。",4.1),
  new("lotus","甘雨 · 消耗冰莲的距离","center","霜华矢释放 → 是否消耗冰莲","全队仅一名冰元素角色。记录甘雨与冰莲中心的距离，先在临界点两侧逼近。",12),
  new("resonance","钟离 · 千岩同心范围","center","岩脊共鸣 → 角色是否触发","分别测试岩脊和衍形。记录钟离或当前前台与单个岩脊中心的距离。",8),
  new("ping-e","萍末 · 单放战技产球","gate","首次有效产球 → 第二次命中","仅用战技，不带西风。排除未命中和其他产球来源，分别记录微粒数量和拾取时刻。",720),
  new("ping-q","萍末 · 单放爆发产球","gate","首次有效产球 → 下一次外景命中","仅用元素爆发，不带西风。让敌人全程处于外景，观察相邻产球时刻。",720),
  new("ping-chain","萍末 · 战技接爆发共用计时","gate","战技首次产球 → 爆发外景命中","对照单放。战技后立即爆发，再测试间隔略短于、恰好等于和超过 12 秒。按有效命中对齐。",720),
  new("board-on","青枰 · 前台落子","frames","前一枚白子出现 → 下一枚白子出现","保持前台。控制第四枚白子时刻，观察是否触发击蒙。",90),
  new("board-off","青枰 · 后台落子","frames","切人后白子出现 → 下一枚白子出现","先完成前台对照再切人，单独观察切人后的首个间隔，避开过渡时刻。",60),
  new("board-scale","青枰 · 击蒙提子倍率","value","第四枚白子 → 提子出伤","同一面板、抗性和增益。先测无黑子，再测首个黑子，单独剔除附加段，记录倒推过程。",4.44,"倍"),
  new("hutao","胡桃 · 普攻转重击","frames","普攻起手 → 重击实际开始","用输入显示确认重击按下时刻。逐帧提前输入，寻找最早可取消帧。"),
  new("stone","钟离 · 长按战技","frames","战技起手 → 首次受击闪光","保持角色和标靶坐标。分开观察长按技能的释放、命中和护盾出现。"),
  new("xiao","魈 · 奋羽层数","value","起跳前记录奋羽 → 落地后读取层数","分别测试一、二、三层，按同一高度落地，记录消耗层数与额外段数。",null,"层"),
  new("verdict2","安娜丝塔夏 · 第三枪接二段裁灭","frames","裁灭图标变暗 → 左侧记录首次列出二段伤害","先打三枪再按第二段 E。按键浮窗、图标、伤害分开取帧。±2 帧只含观察误差，未剔除显示延迟。连按 E 不适用。",23),
  new("example","教学 · 半径与边缘","edge","技能起手 → 同目标命中判定","构造数据，仅演示扣除半径、区间开闭和独立复核，不代表任何角色的实测。",8)
 ];
 internal static CalibrationStudy Get(string id){
  var r=All.SingleOrDefault(x=>x.Id==id)??throw new InvalidDataException("找不到该校准示例。");
  Observation Edge(string name,int f,bool hit,double center,bool verify=false)=>new(){Clip=name,Verify=verify,Anchor=f,Frame=f+26,X=0,Y=center,Radius=.5,Hit=hit};
  var s=new CalibrationStudy{Subject=r.Title,Metric=r.Metric,Unit=r.Unit,Reference=r.Reference,AnchorEvent=r.Anchor,Condition=r.Condition,Phase="beta",Version="7.4 V2"};
  return id switch{
   "verdict2"=>s with{Phase="unknown",Version="待核实",Samples=[
    new(){Clip="短轴甲",Press=1397,Anchor=1399,Frame=1431,Uncertainty=2,Note="前一次输入偏早，按实际出手的裁灭段号核对。"},
    new(){Clip="手动乙",Press=1193,Anchor=1195,Frame=1226,Uncertainty=2,Note="使用二段技能图标起算，连按的普攻不作接招证据。"},
    new(){Clip="短轴丙",Press=1382,Anchor=1384,Frame=1415,Uncertainty=2,Note="三段录像均用于提出假设，另取新样本作独立复核。"}]},
   "aloha"=>s with{Phase="unknown",Version="待核实",Samples=[
    new(){Clip="伏袭霆击 · 松手",Anchor=418,Frame=437,Uncertainty=1,Note="原记录 F417 至 F418 指示区消失，F437 标靶受击。区间按一帧误差保守估计。"}]},
   "sandrone"=>s with{Phase="unknown",Version="待核实",Samples=[
    new(){Clip="千星稳转",Anchor=1862,Frame=1922,Measured=246.42,Uncertainty=1,Tolerance=0,Note="读数 252.57° 至 138.99°，跨过零点。"},
    new(){Clip="千星稳转",Anchor=2235,Frame=2354,Measured=493.87,Uncertainty=1,Tolerance=0,Note="中间经过 319.81°。与上一条同片，仍需独立复核。"}]},
   "example"=>s with{Phase="demo",Version="示例",Samples=[
    Edge("测量 A",0,true,8.4),Edge("测量 A",120,false,8.6),
    Edge("复核 B",30,true,8.5,true),Edge("复核 B",160,false,8.55,true)]},
   _=>s
  };
 }
 internal static CalibrationStudy Create(EvidenceNote note,string current){
  string key=note.Test switch{
   "lotus-solo"=>"lotus","echo / twin"=>"resonance","vista0"=>note.Title.StartsWith("战技")?"ping-e":"ping-q",
   "board-refresh"=>note.Title.StartsWith("前台")?"board-on":"board-off","board0 / board6"=>"board-scale",_=>""
  };
  var unit=note.Unit.Trim();
  var study=key!=""?Get(key):new CalibrationStudy{Subject=note.Title,Unit=unit,Version=note.Version,Condition=note.Condition,
   Metric=unit switch{"米"=>"edge","帧"=>"frames",_=>"value"},Phase=note.Version=="7.4 V2"?"beta":"unknown"};
  return study with{Reference=Calibration.Number(current)};
 }
}
