namespace Rotation;

// Enemy graphs share the node canvas, typed wires, parameter overrides,
// mute routing, formula groups and source map with other blueprint editors.
static partial class EnemyGraph {
  static EnemyGraph(){foreach(var (key,value) in SceneGraph.Parts.Concat(EnemyActions.Parts))Parts.Add(key,value);}
  internal sealed record Part(string Title,string Op,string Help);
  internal static readonly Dictionary<string,Part> Parts=new(){
    ["enemyClock"]=new("形态周期","clock","以本次进入形态的帧为起点。间隔为 0 时只执行一次。离开形态后旧周期立即作废。"),
    ["enemyUnitClock"]=new("逐个增援周期","unitClock","按每名增援自己的登场帧计时。按标签筛选，空标签表示所有增援。"),
    ["enemyEnter"]=new("进入形态时","enter","初始形态也会触发。形态编号 0 监听所有形态。"),
    ["enemyDepart"]=new("离开形态前","depart","在切换前收尾一次。此时不会因退场重复触发切换。"),
    ["enemyChange"]=new("切换形态后","change","仅在切换到不同形态后触发。初始化不触发。"),
    ["enemyArrival"]=new("增援登场时","arrival","按实际创建的每一名循环增援执行。空标签接受全部。"),
    ["enemyDefeat"]=new("增援被击败时","defeat","只接收本首领的增援。阶段撤回、替换、首领退场清理不计。"),
    ["enemyFall"]=new("队员倒下时","fall","生命归零或救援超时后每个队员触发一次。保护成功时不触发。"),
    ["enemyMemoryBorn"]=new("忆灵登场时","memoryBorn","只监听标记为忆灵的召唤物。刷新、普通召唤物和领域不计。"),
    ["enemyMemoryEnd"]=new("忆灵退场时","memoryEnd","只接收耗尽、到期或主动召回。替换、模拟结束不计。"),
    ["enemyForm"]=new("进入指定形态","form","编号相同则保持当前形态。真正切换时停止旧周期、收回临时许可并从局部 0 帧开始。"),
    ["enemyCounter"]=new("读取计数器","","按计数器编号读本首领的值。未写入前为 0。"),
    ["enemySet"]=new("设置计数器","set","写入此首领的计数器。改显示名不会改动计数器编号。"),
    ["enemyAdd"]=new("累加计数器","add","在当前值上加上增量，支持负数。"),
    ["enemySpawn"]=new("循环增援","spawn","每个首领最多同时保留 4 名。空位可补员，每次登场使用全新对象编号，位置偏移左右对称。"),
    ["enemyTaken"]=new("设置受到伤害提高","taken","在护盾和生命扣除前应用，0.5 表示提高 50%。如需累加，请读取原值再相加。"),
    ["enemyPermit"]=new("授予临时爆发许可","permit","从场上角色起选择可行动队员。许可替代一次能量或专属资源，保留冷却与境界检查。仅成功时按生命上限付费，优先抵扣护盾。"),
    ["enemyUnmark"]=new("收回爆发许可","unmark","只收回本首领的许可，不收费。"),
    ["enemyStrike"]=new("直接受击 · 队员","strike","按阶段事件直接结算，不检查空间和闪避。需要走位躲避时请用候选招式。优先场上角色。每名目标分别承受设定值，先结算护盾，再结算实际损失与致命保护。"),
    ["enemySplit"]=new("直接受击 · 全队分摊","split","不检查走位和闪避。按当前可参与的队员数量平分总量。每人独立结算护盾及生命损失。"),
    ["enemyControl"]=new("施加行动限制","control","从当前角色开始限制一段时间。可抵抗。首领退场时只清除自己的限制。"),
    ["enemyProfile"]=new("敌人定义","","每张图保留一个定义。可在目标与挂载指定等级、抗性、位置和数量。没有指定时沿用战斗环境。"),
    ["enemyStart"]=new("敌人登场","start","每个首领在战斗开始时执行一次。增援拥有独立生命值，不会复制首领的阶段图。"),
    ["enemyCross"]=new("首次跨越血线","cross","生命比例 0.5 等于 50%。仅在扣血前高于、扣血后不高于该血线时触发一次。多条血线从高到低结算，击败优先。"),
    ["enemyFrame"]=new("到达指定帧","frame","战斗帧从 0 开始。此帧开始时执行一次，已退场的目标跳过。"),
    ["enemyArkhe"]=new("受到始基力攻击","arkhe","有效的芒性或荒性攻击结算后触发，护盾完全吸收也能触发。击败与无敌时跳过。连接「读取敌人」的本击始基力区分芒荒。"),
    ["enemyBreak"]=new("护盾被击破","break","一次伤害将护盾耗尽时触发。主动解除、覆盖护盾以及击败时跳过。"),
    ["enemyRead"]=new("读取敌人","","读取当前目标。扣血前、实际扣血、护盾吸收取触发本次事件的攻击，其余值在动作执行时读取。"),
    ["enemyStage"]=new("切换阶段","stage","阶段编号加一，阶段名称使用此节点的名称。阶段计时从当前帧重新开始。"),
    ["enemyShield"]=new("设置护盾","shield","替换剩余护盾。新护盾从下一击开始吸收，同帧也生效。设为 0 只解除护盾。"),
    ["enemyDispel"]=new("解除护盾","dispel","立即解除剩余护盾。不会触发「护盾被击破」。"),
    ["enemyHeal"]=new("恢复生命值","heal","最多恢复至生命值上限。已触发的血线保持已触发。"),
    ["enemyImmune"]=new("设置无敌","immune","从当前帧起阻止后续伤害，期间不消耗护盾。到期帧可受伤。0 帧立即解除。"),
    ["enemyMove"]=new("移动敌人","move","设置战场绝对坐标，单位为米。更新领域成员和后续攻击的范围判定。"),
    ["enemyReinforce"]=new("召集增援","reinforce","名称取此节点名称，坐标相对首领。每个节点在每位首领下仅登场一次，每位首领最多 4 个增援。"),
    ["enemyWithdraw"]=new("撤回增援","withdraw","让该首领仍在场的所有增援退场，不计为击败。其他首领的增援不受影响。"),
    ["enemyLeave"]=new("敌人退场","leave","终止此目标的所有阶段，撤回所属增援。保留退场时的生命值。"),
    ["enemyRequire"]=new("满足条件时继续","require","条件为真才执行后续节点。可连接比较结果。")
  };
  static readonly Dictionary<string,string> Readouts=new(){
    ["hp"]="当前生命值",["maxHP"]="生命值上限",["before"]="扣血前生命值",["lost"]="实际扣血",
    ["shield"]="剩余护盾",["absorbed"]="本次吸收",["arkhe"]="本击始基力（芒 1，荒 2）",["frame"]="当前帧",["stage"]="阶段编号",["stageAge"]="阶段持续帧",["index"]="目标编号",
    ["live"]="在场增援数",["taken"]="受到伤害提高",["transitions"]="切换次数",["party"]="存活队员数",["unitAge"]="增援在场帧"
  };
  internal static readonly string[] MathTypes=["input","constant","formulaGroup","add","multiply","subtract","divide","min","max","lt","le","gt","ge","eq","ne"];
  internal static readonly string[] Quick=["enemyCross","enemyStage","enemyShield","enemyRead","constant","multiply"];
  internal static bool FormEntry(string t)=>t is "enemyClock" or "enemyUnitClock" or "enemyEnter" or "enemyDepart" or "enemyChange" or "enemyArrival" or "enemyDefeat" or "enemyFall" or "enemyMemoryBorn" or "enemyMemoryEnd";
  internal static bool Counter(string t)=>t is "enemyCounter" or "enemySet" or "enemyAdd";
  internal static bool Tag(string t)=>t is "enemyUnitClock" or "enemyDefeat" or "enemyArrival" or "enemySpawn";
  internal static bool Entry(string t)=>t==EnemyActions.Watch||SceneGraph.Entry(t)||FormEntry(t)||t is "enemyStart" or "enemyFrame" or "enemyCross" or "enemyBreak" or "enemyArkhe";
  internal static bool Allows(string t)=>Parts.ContainsKey(t)||MathTypes.Contains(t);
  internal static string Category(string t)=>EnemyActions.Has(t)?"敌人行动":SceneGraph.Parts.ContainsKey(t)?SceneGraph.Category(t):Entry(t)?"事件":t switch{
    "enemyProfile" or "enemyRead"=>"输入与输出","enemyReinforce" or "enemyWithdraw" or "enemyLeave" or "enemyMove"=>"对象与集合",
    "enemyRequire"=>"逻辑与比较",_=>"敌人阶段"};
  internal static string Accent(string t)=>EnemyActions.Has(t)?EnemyActions.Color(t):SceneGraph.Parts.ContainsKey(t)?SceneGraph.Accent(t):Entry(t)?"#E5B75D":t switch {
    "enemyRead" or "enemyProfile"=>"#74B5E9","enemyReinforce" or "enemyWithdraw" or "enemyMove"=>"#6DCEB4",
    "enemyStage"=>"#B7A2EF","enemyHeal"=>"#86C98B",_=>"#E99775"};
  internal static (PortDef[],PortDef[]) Ports(string t){
    if(EnemyActions.Has(t))return EnemyActions.Ports(t);
    if(SceneGraph.Parts.ContainsKey(t))return SceneGraph.Ports(t);
    var then=new PortDef("then",Entry(t)?"触发":"继续",PortType.Exec);
    if(t=="enemyCounter")return ([],[new("value","数值",PortType.Number)]);
    if(t=="enemyRead")return ([],Readouts.Select(x=>new PortDef(x.Key,x.Value,PortType.Number)).ToArray());
    if(t=="enemyProfile")return([],[]);
    if(Entry(t))return([],[then]);
    var run=new PortDef("in","执行",PortType.Exec);
    if(t=="enemyRequire")return([run,new("value","条件",PortType.Boolean,true)],[then]);
    return([run],t=="enemyLeave"?[]:[then]);
  }
  internal static void Init(BlueprintNode n){
    if(!Parts.ContainsKey(n.Type))return;
    if(SceneGraph.Parts.ContainsKey(n.Type)){SceneGraph.Init(n);return;}
    n.OffsetX=n.Type=="enemyReinforce"?3:0;
    n.OffsetY=n.Type=="enemyMove"?2.4:0;
    n.Value=n.Type switch{
      "enemyProfile"=>10000,"enemyCross"=>.5,"enemyReinforce"=>2000,
      "enemyFrame" or "enemyImmune"=>60,"enemyShield" or "enemyHeal"=>1000,_=>0
    };
    if(FormEntry(n.Type)){n.Num=0;n.Value=60;n.Delay=120;}
    if(Counter(n.Type)){n.Key="计数";n.Value=n.Type=="enemyAdd"?1:0;}
    if(n.Type=="enemyForm"){n.Value=1;n.Name="形态 1";}
    if(n.Type=="enemySpawn"){n.Key="增援";n.Value=2000;n.Num=2;n.Max=4;n.OffsetX=1.6;}
    if(n.Type=="enemyPermit"){n.Value=120;n.Num=1;n.Flat=.5;}
    if(n.Type=="enemyStrike"||n.Type=="enemySplit"){n.Value=1000;n.Num=1;}
    if(n.Type=="enemyControl"){n.Value=30;n.Num=1;}
    if(n.Type=="enemyStage")n.Name="第二阶段";
    if(n.Type=="enemyReinforce")n.Name="增援";
  }
  internal static List<ParameterField> Parameters(BlueprintNode n){
    if(EnemyActions.Has(n.Type))return EnemyActions.Fields(n);
    if(SceneGraph.Parts.ContainsKey(n.Type))return SceneGraph.Fields(n);
    var fields=new List<ParameterField>();
    void Number(string label,double min=0,double max=999999999,bool whole=false)
       =>fields.Add(new("value",label,()=>n.Value,v=>n.Value=v,min,max,whole));
    void Count(int min=1,int max=4)=>fields.Add(new("count","数量",()=>n.Num,v=>n.Num=(int)v,min,max,true));
    if(FormEntry(n.Type))fields.Add(new("form","监听形态",()=>n.Num,v=>n.Num=(int)v,0,9999,true));
    switch(n.Type){
      case "enemyClock" or "enemyUnitClock":
        Number("首次触发帧",1,10800,true);
        fields.Add(new("every","间隔帧",()=>n.Delay,v=>n.Delay=(int)v,0,10800,true));break;
      case "enemyForm":Number("形态编号",1,9999,true);break;
      case "enemySet" or "enemyAdd":Number(n.Type=="enemySet"?"写入值":"增量",-999999999);break;
      case "enemyTaken":Number("提高比例",-1,10000);break;
      case "enemyPermit":
        Number("许可帧数",1,10800,true);Count();
        fields.Add(new("rate","生命代价比例",()=>n.Flat,v=>n.Flat=v,0,1));break;
      case "enemyStrike":Number("每人承受");Count();break;
      case "enemySplit":Number("总量");break;
      case "enemyControl":Number("控制帧数",0,10800,true);Count(0,999999999);break;
      case "enemyProfile":Number("生命值上限",1);break;
      case "enemyCross":Number("生命比例",0,1);break;
      case "enemyFrame":Number("战斗帧",0,10800,true);break;
      case "enemyShield":Number("吸收量");break;
      case "enemyImmune":Number("持续帧",0,10800,true);break;
      case "enemyHeal":Number("恢复量");break;
      case "enemyMove" or "enemyReinforce" or "enemySpawn":
        bool spawn=n.Type!="enemyMove";
        if(n.Type=="enemySpawn"){Count();fields.Add(new("limit","在场上限",()=>n.Max,v=>n.Max=(int)v,1,4,true));}
        if(spawn)Number("生命值上限",1);
        fields.Add(new("x",spawn?"横偏移":"坐标 X",()=>n.OffsetX,v=>n.OffsetX=v,-100,100));
        fields.Add(new("y",spawn?"纵偏移":"坐标 Y",()=>n.OffsetY,v=>n.OffsetY=v,-100,100));
        break;
    }
    return fields;
  }
}
