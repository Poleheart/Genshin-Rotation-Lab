namespace Rotation;

sealed class SignalField {
 public string Id {get;set;}="amount";
 public string Unit {get;set;}="number";
 public bool Optional {get;set;}
}
sealed class SignalSchema {
 public string Name {get;set;}="自定义事件";
 public string Id {get;set;}="custom.pulse";
 public int Version {get;set;}=1;
 public string Scope {get;set;}="team";
 public List<SignalField> Fields {get;set;}=new();
 public SignalSchema Copy()=>JsonSerializer.Deserialize<SignalSchema>(JsonSerializer.Serialize(this));
}
sealed class GroupBinding {
 public string Host {get;set;}="";
 public string Name {get;set;}="effect";
 public string Slot {get;set;}="first";
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
 public string Pick {get;set;}
 public string Unit {get;set;}="number";
 public int Version {get;set;}=1;
 public bool Write {get;set;}
}
static partial class SharedNodes {
 internal static readonly Dictionary<string,string> Titles=new(){
  ["listen"]="当事件发生",["publish"]="发布事件",["startListener"]="开始监听",["stopListener"]="停止监听",
  ["eventData"]="读取事件上下文",["eventTag"]="匹配伤害类型",["eventElement"]="匹配元素",["eventKey"]="匹配事件标记",
  ["sampleFacing"]="采样朝向",["readScan"]="读取扫过对象",["gateSet"]="检查逐目标间隔",["recordHit"]="记录有效命中",
  ["objects"]="选取对象",["filterSet"]="筛选集合",["combineSet"]="集合运算",["snapshotSet"]="集合快照",
  ["sampleObject"]="采样对象",["property"]="读取对象属性",["summarize"]="统计集合",["forObjects"]="遍历对象",["containsObject"]="集合包含",
  ["draw"]="随机采样",["sampleId"]="样本编号",["values"]="数值列表",["exposeBuff"]="公开 Buff 端口",
  ["sharedRead"]="读取公开效果",["sharedWrite"]="写入公开效果",["grantCount"]="授予实例数"
 };
 internal static string Category(string type)=>type switch{
  "listen" or "publish" or "startListener" or "stopListener" or "eventData" or "eventTag" or "eventElement" or "eventKey"=>"事件",
  "exposeBuff" or "grantCount"=>"Buff",
  "sharedRead" or "sharedWrite"=>"组接口",
  "draw" or "sampleId"=>"随机",
  "skillRange"=>"对象",
  _=>Titles.ContainsKey(type)?"集合":null
 };
 internal static readonly Dictionary<string,SignalSchema> Native=Catalog();
 static Dictionary<string,SignalSchema> Catalog(){
  using var s=typeof(SharedNodes).Assembly.GetManifestResourceStream("Rotation.signals.json")!;
  var map=JsonSerializer.Deserialize<Dictionary<string,SignalSchema>>(s,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
  foreach(var (id,t) in map)t.Id=id;
  return map;
 }
 internal static readonly Dictionary<string,string> Fields=new(){
  ["prevState"]="原动作状态",["nextState"]="新动作状态",["segmented"]="同一动作的分段",["attackUnits"]="本击附着量",["arkhe"]="始基力（无 0，芒 1，荒 2）",
  ["firstDamage"]="同次攻击本帧首次造成正伤害",["attackPayload"]="随击数值",["snapshotCR"]="快照暴击率",["snapshotCD"]="快照暴击伤害",
  ["snapshotAtk"]="快照攻击力",["snapshotDef"]="快照防御力",["snapshotHP"]="快照生命值上限",["snapshotEM"]="快照元素精通",
  ["first"]="首次支援",["castID"]="施放编号",["transaction"]="事务编号",["actual"]="实际扣除",["external"]="来自受击",
  ["bonusElementA"]="反应增益元素 A",["bonusElementB"]="反应增益元素 B",
  ["reactedElement"]="扩散或结晶元素",["distance"]="距前台位置（米）",["units"]="岩造物计数",["shardOwner"]="触发结晶的角色",["overwritten"]="替换了原护盾",["crystallize"]="结晶护盾",["strength"]="护盾量",["elementId"]="元素编号",["mobile"]="跟随前台",["burstCost"]="来自爆发消耗",
  ["requested"]="原损失量",["fatal"]="将要倒下",["priorStrength"]="受击前护盾量",["incomingElement"]="来袭元素编号",["shattered"]="本击破盾",
  ["caller"]="发起人",["from"]="原角色",["to"]="目标角色",["request"]="请求编号",["reason"]="原因码",
  ["wandering"]="流荡风旋",["rounds"]="剩余轮数",["amount"]="实际值",["previous"]="原值",["current"]="现值",["crit"]="暴击",["overheal"]="溢出治疗量",
  ["absorbed"]="护盾吸收量",["beforeShield"]="护盾抵挡前伤害",["poiseDMG"]="本击削韧值",["poiseLoss"]="实际削韧量",["poiseBroken"]="本击击破韧性",["maxHP"]="事件时生命上限",["toTeam"]="全队治疗",["flatDamage"]="当前基础伤害附加值",["beforeDebt"]="抵扣生命之契前",["kind"]="类型",["other"]="另一位角色",["particle"]="能量球",["duration"]="持续帧",["limit"]="授予次数",["hold"]="长按"
 };
 internal static readonly Dictionary<string,string> Regions=new(){
  ["mondstadt"]="蒙德",["liyue"]="璃月",["inazuma"]="稻妻",["sumeru"]="须弥",["fontaine"]="枫丹",["natlan"]="纳塔",["nodkrai"]="挪德卡莱",["snezhnaya"]="至冬"
 };
 internal static readonly Dictionary<string,string> Properties=new(){
  ["id"]="对象编号",["atk"]="攻击力",["def"]="防御力",["baseAtk"]="基础攻击力",["em"]="元素精通",["currentHP"]="当前生命值",
  ["maxHP"]="生命值上限",["hpRatio"]="生命值比例",["energy"]="元素能量",["maxEnergy"]="能量上限",
  ["stamina"]="队伍体力",["level"]="等级",["asc"]="突破阶段",["cons"]="命之座",["rarity"]="星级",["element"]="元素类型",
  ["weapon"]="武器类型",["weaponLevel"]="武器等级",["refine"]="精炼等阶",["normal"]="普攻等级",["skill"]="战技等级",["burst"]="爆发等级",
  ["hpDebt"]="生命之契",["skillCD"]="战技冷却",["burstCD"]="爆发冷却",["charges"]="战技可用次数",["burstCharges"]="爆发可用次数",["base"]="基础面板",["stat"]="实时面板",
  ["pullWeight"]="牵引重量（0 固定）",["vortexWeight"]="风眼牵引重量",["enemyAtkMultiplier"]="敌人攻击力系数",["petrifyLeft"]="石化剩余帧",["resist"]="对象抗性",["aura"]="元素附着",["alive"]="对象有效",["burning"]="正在燃烧",["isActive"]="场上角色",["characterKey"]="是指定角色",["region"]="属于地区",["isSelf"]="是持有者",
  ["canEnter"]="可上场",["gateCount"]="上场限制数量",["gateLeft"]="上场限制剩余帧",["gateSource"]="上场限制来源",
  ["isEnemy"]="是敌人",["hitRadius"]="圆形碰撞半径",["playerDistance"]="距场上角色（米，无坐标为 -1）",["shardWait"]="晶片可拾取还需帧数（无效为 -1）",["isConstruct"]="是岩造物",["constructUnits"]="岩造物计数",["constructKind"]="岩造物类型匹配",["x"]="横坐标",["y"]="纵坐标",["dx"]="朝向 X",["dy"]="朝向 Y",
  ["nonExtra"]="面板（排除二次转化）",["frozen"]="处于冻结",["healthPool"]="敌人按生命值结算",["slime"]="史莱姆类敌人",
  ["sameElement"]="与持有者同元素",["moonsign"]="提供的月兆等级",["hexerei"]="魔导角色",["partyTrait"]="拥有队伍特性",
  ["hasWeaponParam"]="已填写武器参数",["weaponParam"]="武器参数值",["poiseFactor"]="削韧承受倍率（1 为常态）",["poiseLeft"]="剩余韧性",["maxPoise"]="韧性上限",["motionState"]="当前动作状态序号（后台为 -1）",
  ["motionFrames"]="动作已经过帧（后台为 -1）",["normalCursor"]="普通攻击连段计数",["supportA"]="普攻协同延迟 A（行秋）",["supportB"]="普攻协同延迟 B（夜兰）",
  ["supportOnce"]="普攻协同仅触发一次",["normalState"]="正在普通攻击",["hasArkhe"]="角色拥有始基力",["shielded"]="护盾庇护",["nightsoul"]="夜魂加持",["nightPoints"]="当前夜魂值",["nightLimit"]="夜魂值上限",["sinceEntry"]="切入后经过帧",["enemyCount"]="敌人计数",["memberMark"]="持有本来源队员标记",["memberMarkLeft"]="本来源队员标记剩余帧",["jumpAssist"]="可强化跳跃",["gameStatus"]="持有战斗状态",["gameStatusLeft"]="战斗状态剩余帧",
  ["crystalLeft"]="队伍结晶护盾剩余帧",["constructDistance"]="最近岩造物距离"
 };
 internal static readonly Dictionary<string,string> Constructs=new(){
   ["lunar_crystallize"]="月笼",["ningguang"]="璇玑屏",["zhongli"]="岩脊",
   ["traveler_skill"]="荒星",["traveler_burst"]="岩嶂",["albedo"]="阳华",["itto"]="阿丑",["custom"]="通用岩造物",["kachina"]="冲天转转"
 };
 internal static readonly Dictionary<string,string> Context=new(){
  ["source"]="行为来源",["owner"]="归属角色",["publisher"]="发布角色",["target"]="实际目标",["recipient"]="事件接收角色",["effectTarget"]="修正接收对象",
  ["current"]="遍历对象",["frame"]="事件帧",["event"]="事件编号",["parent"]="父事件编号",["cast"]="施放编号",["skillType"]="攻击类型",
  ["element"]="伤害元素",["damageSource"]="原生来源编号",
  ["field.wandering"]="流荡风旋",["field.attackUnits"]="本击附着量",["field.arkhe"]="本击始基力（无 0，芒 1，荒 2）",["field.priorStrength"]="受击前护盾量",["field.incomingElement"]="来袭元素编号",["field.shattered"]="本击破盾",["field.absorbed"]="护盾吸收量",["field.beforeShield"]="护盾抵挡前伤害",["field.amount"]="实际值",["field.poiseDMG"]="本击削韧值",["field.poiseLoss"]="实际削韧量",["field.poiseBroken"]="本击击破韧性",["field.maxHP"]="事件时生命上限",["field.overheal"]="溢出治疗量",["field.beforeDebt"]="抵扣生命之契前的治疗量",
  ["weakPoint"]="命中弱点",["travelFrames"]="快照至命中帧数"
 };
 internal static readonly Dictionary<string,string> Lists=new(){["index"]="按序号取值",["count"]="计数",["distinct"]="去重计数",["sum"]="求和",["min"]="最小值",["max"]="最大值",["mean"]="平均值",["curve"]="采样曲线"};
 internal static readonly Dictionary<string,string> Sets=new(){["team"]="全队",["others"]="除持有者外",["self"]="持有者",["active"]="场上角色",["next"]="持有者的下一位",["previous"]="持有者的上一位",["member"]="指定队伍槽位",["primary"]="主目标",["enemies"]="场上敌人",["travelContacts"]="本次位移接触的敌人",["undefeated"]="未被击败的敌人",["cores"]="普通草原核",["convertedCores"]="所有已转化的草原核",["ownCores"]="本角色转化的草原核",["source"]="事件来源",["publisher"]="发布者",["owner"]="归属角色",["target"]="实际目标",["current"]="当前命中或遍历对象",["gadgets"]="场上战斗物件",["enemyGadgets"]="可被技能选取的战斗物件",["auraCarriers"]="可附着元素的场上实体",["constructs"]="场上的岩造物",["shards"]="场上的结晶晶片",["readyShards"]="可拾取的结晶晶片",["bountifulCores"]="丰穰之核",["bloomCores"]="普通草原核与丰穰之核",["vortices"]="星辉风旋",["wanderingVortices"]="流荡风旋"};
 internal static bool Operation(string type)=>type is "publish" or "startListener" or "stopListener" or "draw" or "forObjects" or "snapshotSet" or "sharedWrite" or "recordHit";
 internal static void Init(BlueprintNode n){
  switch(n.Type){
   case "listen":n.Signal=Native["core.damage"].Copy();break;
   case "publish":n.Signal=new(){Fields=[new()]};break;
   case "sampleFacing":n.Delay=0;break;
   case "recordHit":n.ICD=24;n.Shared=true;break;
   case "readScan":n.Text="";n.Duration=1;n.Delay=0;n.BoxW=25;n.BoxL=50;n.Num=0;n.Shared=false;n.Width=312;break;
   case "objects":n.Text="team";break;
   case "eventData":n.Text="source";break;
   case "eventElement":n.Element="cryo";break;
   case "eventTag":n.HitTag="normal";break;
   case "filterSet":n.Element="any";n.Text="player";n.Status="stable";break;
   case "combineSet":n.Text="union";break;
   case "property":n.Text="atk";break;
   case "summarize":n.Text="count";n.Key="atk";break;
   case "draw":n.Text="real";n.BoxW=0;n.BoxL=1;n.Table=[1,1];break;
   case "values":n.Text="index";n.Table=[0,1,2];break;
   case "sharedRead":case "sharedWrite":case "exposeBuff":n.Binding=new(){Slot=""};n.Text="stored";break;
  }
 }
 const PortType N=PortType.Number,E=PortType.Exec,B=PortType.Boolean,O=PortType.ObjectRef,S=PortType.ObjectSet,R=PortType.Listener;
 internal static PortType Unit(string u)=>u=="object"?O:FormulaOps.Unit(u);
 static PortDef Field(SignalField f,bool input,string id)=>new("field."+f.Id,id=="core.beforeLoss"&&f.Id=="absorbed"?"代偿量":Fields.GetValueOrDefault(f.Id,f.Id),Unit(f.Unit),input&&!f.Optional);
 internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
  PortDef exec=new("in","执行",E),next=new("then","继续",E),fail=new("fail","失败",E),
   set=new("objects","对象集合",S,true),target=new("object","对象",O,true),value=new("value","数值",N),
   members=new("objects","集合",S),index=new("index","序号",N),sub=new("listener","监听引用",R,true),
   key=new("target","Buff Key",PortType.BuffKey,true);
  var fields=(n.Signal?.Fields??[]).Where(f=>f?.Id!=null).DistinctBy(f=>f.Id);
  PortDef[] instance=n.Binding?.Pick=="index"?[new("index","实例序号",N)]:[];
  return n.Type switch{
   "listen"=>([],[new("then","触发",E),..(n.PerCast?new PortDef[]{new("listener","监听引用",R)}:[]),
     new("source","行为来源",O),new("target","实际目标",O),new("event","事件编号",N),..fields.Select(f=>Field(f,false,n.Signal.Id))]),
   "publish"=>([exec,new("objects","收件集合",S),..fields.Select(f=>Field(f,true,n.Signal.Id))],[next,fail,new("event","事件编号",N)]),
   "startListener" or "stopListener"=>([exec,sub],[next,fail]),
   "eventData"=>([],[new("value",Context.GetValueOrDefault(n.Text,"值"),n.Text is "source" or "target" or "publisher" or "owner" or "recipient" or "effectTarget" or "current"?O:n.Text=="weakPoint"?B:N)]),
   "eventElement"=>([new("elementId","元素编号",N)],[new("value","匹配",B)]),
   "eventTag" or "eventKey"=>([],[new("value","匹配",B)]),
   "sampleFacing"=>([],[new("angle","累计角度",N),new("dx","方向 X",N),new("dy","方向 Y",N),
      new("x","坐标 X",N),new("y","坐标 Y",N),new("valid","样本有效",B)]),
   "readScan"=>([new("input",n.Text=="volley"?"关闭时集合":"候选集合",S)],
     [members,new("view","取景名单",PortType.ViewSpec),new("value","试验开启",B)]),
   "gateSet"=>([set,new("record","命中记录",PortType.HitRecord,true)],[new("ready","可以命中",S),new("blocked","冷却中",S)]),
   "recordHit"=>([exec,set],[next,fail,new("record","命中记录",PortType.HitRecord)]),
   "objects"=>([],[members]),
   "filterSet"=>([new("input","候选",S,true),new("area","范围",PortType.Area)],[members]),
   "combineSet"=>([new("left","集合 A",S,true),new("right","集合 B",S,true)],[members]),
   "sampleObject"=>([set,index],[new("object","对象",O)]),
   "property" when n.Text=="element"=>([target],[new("value","元素编号",N),new("menu","角色元素",PortType.Menu,false,"attack/element")]),
   "property" when n.Text=="weapon"=>([target],[new("menu","武器类型",PortType.Menu,false,MenuCatalog.Weapon),new("value","类别序号",N)]),
   "property"=>([target],[new("value",Properties.GetValueOrDefault(n.Text,"属性"),n.Text is "alive" or "isActive" or "characterKey" or "region" or "partyTrait" or "hexerei" or "sameElement" or "isEnemy" or "isConstruct" or "constructKind" or "isSelf" or "aura" or "canEnter" or "frozen" or "burning" or "healthPool" or "slime" or "nightsoul" or "hasWeaponParam" or "supportOnce" or "normalState" or "hasArkhe" or "shielded" or "gameStatus" or "jumpAssist" or "memberMark"?B:n.Text=="gateSource"?O:N)]),
   "summarize"=>([set],[value]),
   "snapshotSet"=>([exec,new("input","实时集合",S,true)],[next,new("objects","固定成员",S)]),
   "forObjects"=>([exec,set],[new("each","逐个执行",E),next,new("object","当前对象",O),index]),
   "containsObject"=>([set,target],[new("value","包含",B)]),
   "draw" when n.Text=="combatDisk"=>([exec],[next,new("value","横偏移",N),new("y","纵偏移",N),new("ordinal","抽样次数",N)]),
   "draw"=>([exec],[next,new("value","本次结果",N),new("ordinal","抽样次数",N)]),
   "sampleId"=>([],[new("value","样本编号",N)]),
   "values"=>(n.Text is "index" or "curve"?[new("index",n.Text=="index"?"序号":"进度",N)]:[],[value]),
   "exposeBuff"=>([key],[]),
   "grantCount"=>([key,new("objects","接收者",S)],[value]),
   "sharedRead"=>(instance,[new("value",PublicEffects.FieldName(n.Text),n.Text is "exists" or "canRead"?B:PublicEffects.Payload(n.Text)?Unit(n.Binding?.Unit??"number"):N),
     new("attribute","属性编号",N),new("isStat","是"+BlueprintPane.StatName(n.Stat),B),new("effectKind","效果类型",N),new("exists","实例有效",B),
     new("canRead","可求值",B),new("step","结算步骤",N),new("side","作用侧",N),new("unit","修正单位",N),new("id","修正编号",N)]),
   "sharedWrite"=>([exec,new("value","存储值",Unit(n.Binding?.Unit??"number"),true),..instance],[next,fail]),
   _=>([],[])
  };
 }
}
