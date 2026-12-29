namespace Rotation;

sealed class ActorTiming {
 internal const int FrameLimit=36000;
 internal int MaxRecovery=>Channel?3600:FrameLimit;
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public bool DirectCharge {get;set;}
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public bool LiveCancel {get;set;}
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public string ChargeRule {get;set;}
 internal string ChargeMode{
   get=>DirectCharge?"free":string.IsNullOrEmpty(ChargeRule)?"auto":ChargeRule;
   set{DirectCharge=value=="free";ChargeRule=value is "chain" or "noLast" or "afterNormal"?value:null;}
 }
 internal static readonly Dictionary<string,string> ChargeModes=new(){
   ["auto"]="随武器类型",["free"]="允许直接重击",["chain"]="须接在非末段普攻后",["noLast"]="禁止接在末段普攻后",["afterNormal"]="须紧接任意一段普攻"
 };
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public bool RequireAir {get;set;}
 public bool Channel {get;set;}
 public bool Speed {get;set;}
 public int Queue {get;set;}
 public int EnergyDelay {get;set;}
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public int CooldownDelay {get;set;}
 public Dictionary<string,int> Cancel {get;set;}=new();
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public List<string> Normalized {get;set;}
 internal void CountHitlag(string key,bool on){
   Normalized?.Remove(key);
   if(on)(Normalized??=[]).Add(key);
   if(Normalized?.Count==0)Normalized=null;
 }
 public List<string> Deny {get;set;}=new();
 public List<int> Support {get;set;}=new();
}
sealed class LaunchOptions {
 public string Center {get;set;}="owner";
 public string ICD {get;set;}="none";
 public string Travel {get;set;}="";
 public double Units {get;set;}=1;
 public int Snapshot {get;set;}
 public double Poise {get;set;}
 public double AlternatePoise {get;set;}
 public double Hitlag {get;set;}
 public double Factor {get;set;}
 public bool DefenseHalt {get;set;}
 public bool Blunt {get;set;}
}
static class ActorOps {
 internal const string TraitPrefix="trait.";
 internal static bool ValidTrait(string key)=>!string.IsNullOrWhiteSpace(key)&&key==key.Trim()&&
   !key.Any(c=>c is '\r' or '\n' or '\0')&&System.Text.Encoding.UTF8.GetByteCount(key)<=144;
 internal static bool NamedTrait(string key)=>key?.StartsWith(TraitPrefix,StringComparison.Ordinal)==true;
 // Order matches selfElements in the simulation. Append query options after
 // the existing target entries to keep saved menu ordinal values stable.
 internal static readonly Dictionary<string,string> SelfElements=new(){
   ["cryo"]="冰",["pyro"]="火",["hydro"]="水",["electro"]="雷",["dendro"]="草"
 };
 internal static string AuraName(string k)=>k switch{
   "anemo"=>"风元素","geo"=>"岩元素",_=>SelfElements.TryGetValue(k,out var name)?name+"元素":k
 };
 internal static void AddSelfQueries(Dictionary<string,string> fields){
   foreach(string k in SelfElements.Keys)fields["selfAura."+k]="场上角色 · "+AuraName(k)+"附着量 U";
 }
 internal static readonly Dictionary<string,string> Commands=new(){
  ["skillInfuse"]="infuse",["skillStamina"]="stamina",["skillActionLock"]="actionLock",["skillActionLabel"]="actionLabel",["skillSwapWait"]="swapWait",["skillResizeAction"]="resizeAction",["skillBountifulCore"]="bountifulCore",["skillConvertCore"]="convertCore",["skillHarmony"]="harmony",["skillConvertVortex"]="convertVortex",["skillRadianceTime"]="radianceTime",["skillTakeShard"]="takeShard",["skillTakeCore"]="takeCore",["skillDetonateCore"]="detonateCore",["skillSetCoreLife"]="setCoreLife",
  ["skillSetNormal"]="setNormal",["skillNightPulse"]="nightPulse",["skillStamHold"]="stamHold",["skillStamRelease"]="stamRelease",
  ["skillNightLimit"]="nightLimit",["skillNightBegin"]="nightBegin",["skillNightGive"]="nightGive",["skillNightSpend"]="nightSpend",["skillNightClear"]="nightClear",["skillNightEnd"]="nightEnd",
  ["skillConsumeDew"]="consumeDew",["skillAddDew"]="addDew",["skillAddMoonDew"]="addMoonDew",["skillSetMoonDew"]="setMoonDew",["skillDewRate"]="dewRate",
  ["skillSpendStamina"]="spendStamina",["skillExtend"]="extend",["skillHealScaled"]="healScaled",["skillHealPercent"]="healPercent",["skillHealBonus"]="healBonus",
  ["skillExtraHitChance"]="extraHitChance",["skillPolestar"]="polestar",["skillStarRule"]="stellarRule",["skillEnable"]="flag",["skillTalent"]="talent",["skillStat"]="stat",["skillReact"]="react",["skillAttackMod"]="attack",
  ["skillBaseBonus"]="base",["skillElevation"]="elevation",["skillStatus"]="status",["skillMemberMark"]="memberMark",["skillJumpAssist"]="jumpAssist",["skillDropTask"]="cancelTask",["skillParticle"]="particle",
  ["skillBoostShield"]="boostShield",["skillSetShieldLife"]="setShieldLife",["skillDismissShield"]="dismissShield",["skillShield"]="shield",["skillPhase"]="phase",["skillRevive"]="revive",["skillHeal"]="heal",["skillEnergy"]="energy",["skillDebt"]="debt",["skillRestrictHeal"]="restrictHeal",["skillHealToDebt"]="healToDebt",["skillEndHealToDebt"]="endHealToDebt",["skillReduce"]="reduce",["skillExtendCD"]="extendCD",["skillResetCD"]="reset",["skillDrain"]="drain",["skillUseCD"]="useCD",
  ["skillTouch"]="touch",["skillSelfSwirl"]="selfSwirl",["skillSelfReact"]="selfReact",["skillSelfAura"]="selfAura",["skillResist"]="resist",["skillEnemyAtk"]="enemyAtk",["skillDefense"]="defense",["skillRevoke"]="removeEnemy",["skillMarkEnemy"]="markEnemy",["skillPetrify"]="petrify",["skillEnemyCount"]="enemyCount",["skillReleaseClaim"]="releaseClaim"
 };
 internal static readonly Dictionary<string,string> Titles=new(){
  ["skillExtend"]="延长状态",["skillHealScaled"]="按治疗加成恢复",["skillHealPercent"]="按生命上限治疗",["skillHealBonus"]="受治疗加成",
  ["skillInfuse"]="施加武器附魔",["skillStamina"]="恢复体力",["skillActionLock"]="限制动作",["skillActionLabel"]="标记动作阶段",["skillSwapWait"]="延长换人等待",["skillResizeAction"]="调整本次动作时长",["skillBountifulCore"]="转化为丰穰之核",["skillConvertCore"]="转化草原核",["skillHarmony"]="触发月笼谐奏",["skillConvertVortex"]="转化为流荡风旋",["skillRadianceTime"]="延长辉映·星扩散",["skillTakeShard"]="拾取结晶晶片",["skillTakeCore"]="移除草原核",["skillDetonateCore"]="引爆草原核",["skillSetCoreLife"]="设置草原核剩余帧",
  ["skillSetNormal"]="设置普攻段数",["skillNightPulse"]="额外触发夜魂迸发",["skillStamHold"]="暂停体力恢复",["skillStamRelease"]="解除体力恢复限制",
  ["skillNightLimit"]="设置夜魂值上限",["skillNightBegin"]="进入夜魂加持",["skillNightGive"]="获得夜魂值",["skillNightSpend"]="消耗夜魂值",["skillNightClear"]="清空夜魂值",["skillNightEnd"]="退出夜魂加持",
  ["skillConsumeDew"]="消耗草露",["skillAddDew"]="获得草露",["skillAddMoonDew"]="获得山月草露",["skillSetMoonDew"]="设置山月草露",["skillDewRate"]="草露生成效率",
  ["skillSpendStamina"]="消耗体力",["skillMotion"]="动作衔接",["skillLaunch"]="发射攻击",["skillRead"]="战斗数据",["skillReadout"]="逐帧观察",["skillExtraHitChance"]="设置反应额外命中概率",["skillPolestar"]="创建或刷新极星辉域",["skillStarRule"]="提高星反应参数",["skillEnable"]="启用特性",
  ["skillTalent"]="天赋等级提升",["skillStat"]="持续属性修正",["skillReact"]="反应伤害加成",["skillAttackMod"]="攻击属性修正",
  ["skillBaseBonus"]="基础伤害加成",["skillElevation"]="伤害擢升",["skillStatus"]="设置状态",["skillMemberMark"]="设置队员标记",["skillJumpAssist"]="强化跳跃",["skillDropTask"]="撤销角色任务",
  ["skillParticle"]="生成元素微粒",["skillBoostShield"]="增加护盾吸收量",["skillSetShieldLife"]="设置护盾剩余帧",["skillDismissShield"]="解除指定护盾",["skillShield"]="生成护盾",["skillPhase"]="启动另一阶段",["skillHeal"]="治疗",["skillEnergy"]="恢复元素能量",["skillDebt"]="调整生命之契",["skillRestrictHeal"]="限制接受治疗",["skillHealToDebt"]="治疗转为生命之契",["skillEndHealToDebt"]="解除治疗转化",
  ["skillReduce"]="减少冷却",["skillExtendCD"]="延长冷却",["skillResetCD"]="重置冷却（恢复一次）",["skillRevive"]="复苏角色",["skillDrain"]="损耗生命值",["skillUseCD"]="消耗次数并启动冷却",
  ["skillTouch"]="零伤害受击",["skillSelfSwirl"]="触发自身扩散",["skillSelfReact"]="触发自身反应",["skillSelfAura"]="施加角色附着",["skillResist"]="敌人抗性修正",["skillEnemyAtk"]="敌人攻击力修正",["skillDefense"]="敌人防御修正",["skillRevoke"]="移除敌人修正",["skillMarkEnemy"]="标记敌人",["skillPetrify"]="施加石化",["skillEnemyCount"]="写入敌人计数",["skillReleaseClaim"]="解除同名占用"
 };
 internal static readonly Dictionary<string,string> Queries=new(){
  ["swapTarget"]="本次换人目标序号",["entrySkill"]="本次是入场战技",["entryManual"]="本次由手动换人入场",
  ["priorAction"]="上一动作是否为指定动作",["priorArg"]="上一动作的参数值",["startArg"]="角色初始参数",["hasStartArg"]="是否填写角色初始参数",
  ["normalIndex"]="普攻计数（末段后归零）",["normalState"]="场上角色正在普通攻击",["ownerDashing"]="本人在场上冲刺",["ownerCastingSkill"]="本人在场上施放战技",["ownerCastingBurst"]="本人在场上施放爆发",["burstState"]="场上角色正在施放元素爆发",["atk"]="攻击力",["baseAtk"]="基础攻击力",["nonExtraAtk"]="攻击力（排除二次转化）",["def"]="防御力",["hp"]="生命值上限",["em"]="元素精通",
  ["asc"]="突破阶段",["radiance"]="星辉状态",["reaction"]="本击的星反应",["eventValue"]="本次伤害或治疗量",
  ["nightActive"]="夜魂加持中",["nightPoints"]="当前夜魂值",["nightLimit"]="夜魂值上限",
  ["swapDelay"]="换人过渡帧",["swapCD"]="换人冷却剩余帧",
  ["energy"]="元素能量",["skillCD"]="战技剩余帧",["skillCharges"]="战技次数",["specialCharges"]="独立战技剩余次数",["specialCD"]="独立战技冷却剩余帧",["burstCD"]="爆发剩余帧",
  ["worldStatus"]="全场状态剩余帧",["shieldHP"]="指定护盾剩余吸收量",["shieldLeft"]="指定护盾剩余帧",["status"]="状态剩余帧",["hasStatus"]="拥有状态",
  ["rankAttack"]="普攻有效等级",["rankSkill"]="战技有效等级",["rankBurst"]="爆发有效等级",["stamina"]="当前体力",["chargeStaminaFactor"]="重击体力消耗系数",["dashStaminaFactor"]="冲刺体力消耗系数",
  ["actionAge"]="本次动作已过战斗帧",["dew"]="草露合计",["verdantDew"]="草露",["moonridgeDew"]="山月草露",["dewProgress"]="草露生成进度 %",["dewFrames"]="草露生成剩余帧",["moonsign"]="队伍月兆等级",
  ["hasInfusion"]="指定武器附魔仍在生效",["selfAuraCount"]="场上角色的元素附着种类数"
 };
 internal static readonly Dictionary<string,string> Events=new(){
  ["start"]="开始",["global"]="常驻",["cancel"]="取消",["poiseBreak"]="重击破韧中断",["end"]="结束",["swap"]="退场",["change"]="资源变化",
  ["init"]="角色初始化",["begin"]="本动作起手",["preSkill"]="战技起手前",["preBurst"]="爆发起手前",["preCharge"]="重击起手前",
  ["preAttack"]="普攻起手前",["arrive"]="登场",["damage"]="本人造成伤害",["hit"]="本人命中",["heal"]="本人提供治疗"
 };
 internal static readonly Dictionary<string,string> Filters=new(){
  ["any"]="全部",["normal"]="普通攻击",["charge"]="重击",["skill"]="元素战技",["burst"]="元素爆发",["plunge"]="下落攻击",
  ["stellar"]="全部星反应",["stellarconduct"]="直接星超导",["stellarswirl"]="直接星扩散",["beam"]="冷凝射线标签",
  ["lunarbloom"]="直接月绽放",["directlunarcharged"]="直接月感电",["directlunarcrystallize"]="直接月结晶",["hold"]="长按元素战技",
  ["lunarcharged"]="月感电反应",["lunarcrystallize"]="月结晶反应"
 };
 internal static readonly Dictionary<string,string> ActionNames=new(){
   ["attack"]="普通攻击",["charge"]="重击",["skill"]="元素战技",["burst"]="元素爆发",["dash"]="冲刺",["jump"]="跳跃",["swap"]="切换角色",
   ["walk"]="行走",["aim"]="瞄准",["high_plunge"]="高空下落",["low_plunge"]="低空下落"
 };
 internal static readonly string[] StarKeys=["pulseBonus","vortexLevel","swirlMultiplier"];
 internal static readonly string[] StarLabels=["辉域脉冲额外层数","星旋涡二级开关","星扩散倍率增量"];
 internal static readonly string[] Features=["stellarconduct","stellarswirl","arkhe","moonsign","hexerei","lunarbloom","lunarcharged","lunarcrystallize","manualPolestar"];
 internal static readonly string[] FeatureLabels=["星超导","星扩散","拥有始基力","提供一级月兆","魔导角色","启用月绽放","启用月感电","启用月结晶","由蓝图创建极星辉域"];
 internal static readonly string[] TalentKeys=["attack","skill","burst","team.attack","team.skill","team.burst"];
 internal static readonly string[] TalentNames=["普通攻击","元素战技","元素爆发","全队 · 普通攻击","全队 · 元素战技","全队 · 元素爆发"];
 internal static readonly string[] Series=["none","normal","skill","burst","sweep","beam","plunge","charge"];
 internal static readonly Dictionary<string,string> InfusionFilters=new(){
  ["any"]="普攻、重击与下落",["normal"]="普通攻击",["charge"]="重击",["plunge"]="下落攻击",
  ["normalCharge"]="普攻与重击",["normalPlunge"]="普攻与下落",["chargePlunge"]="重击与下落"
 };
 internal static bool Enemy(string op)=>op is "resist" or "defense" or "enemyAtk" or "removeEnemy" or "markEnemy" or "petrify" or "enemyCount";
 internal static bool Recipient(string op)=>op is "touch" or "restrictHeal" or "healToDebt" or "endHealToDebt" or "memberMark" or "jumpAssist" or "infuse" or "selfAura" or "shield" or "react" or "attack" or "stat" or "base" or "elevation" or "energy" or "revive" or "heal" or "healScaled" or "healPercent" or "healBonus" or "drain" or "debt" or "releaseClaim" or "reset" or "reduce" or "extendCD";
 internal static bool HasValue(string op)=>op is not ("touch" or "restrictHeal" or "dismissShield" or "setShieldLife" or "stamHold" or "stamRelease" or "nightPulse" or "nightEnd" or "nightClear" or "actionLock" or "actionLabel" or "harmony" or "convertVortex" or "takeShard" or "takeCore" or "detonateCore" or "setCoreLife" or "infuse" or "releaseClaim" or "endHealToDebt" or "extend" or "markEnemy" or "petrify" or "removeEnemy" or "flag" or "memberMark" or "jumpAssist" or "status" or "cancelTask" or "phase" or "reset");
 internal static (PortDef[] In,PortDef[] Out) Ports(string type){
   var exec=new PortDef("in","执行",PortType.Exec);
   var value=new PortDef("value","数值",PortType.Number);
   var next=new PortDef("then","继续",PortType.Exec);
   (PortDef[],PortDef[]) TargetPorts(string op){
     var set=new PortDef("objects",Enemy(op)?"敌人集合":"接收集合",PortType.ObjectSet,Enemy(op));
     return (HasValue(op)?[exec,value,set]:[exec,set],[next]);
   }
   return type switch{
     "skillMotion"=>([new("limit","段数上限",PortType.Number),new("alternate","从第二阶段开始",PortType.Boolean),new("canStart","允许起手",PortType.Boolean),new("stamina","体力消耗",PortType.Number),new("staminaNeed","起手所需体力",PortType.Number),new("chargePass","本次允许直接重击",PortType.Boolean),new("defaultMove","改用通用移动动作",PortType.Boolean),new("ignoreDashCD","忽略连续冲刺冷却",PortType.Boolean),new("dashCostDelay","冲刺体力扣除帧",PortType.Number),
       new("aimRelease","瞄准松手帧",PortType.Number),new("aimTurn","左右各限（°）",PortType.Number),new("aimStart","指示起始帧",PortType.Number),
       new("aimFull","指示满幅帧",PortType.Number),new("aimRadius","指示半径（米）",PortType.Number),new("aimAngle","指示开角（°）",PortType.Number),
       new("segmented","当前动作是延续段",PortType.Boolean),new("supportOnce","普攻协同仅触发一次",PortType.Boolean),new("burstReady","爆发资源足够",PortType.Boolean),new("energyCost","本次爆发能量消耗",PortType.Number),new("burstFollowup","爆发接续中（保留原冷却）",PortType.Boolean),
       new("burstAsPlunge","本次爆发改用下落动作状态",PortType.Boolean),new("normalAsCharge","本次普攻改用重击动作状态",PortType.Boolean),new("actionState","本次动作状态",PortType.Menu,false,MenuCatalog.Motion),new("entrySkill","换入后触发战技",PortType.Boolean),new("swapSkill","手动换人改为战技",PortType.Boolean),new("followup","战技接续中",PortType.Boolean),new("followupCD","接续冷却剩余帧",PortType.Number),new("parallelCD","并行战技冷却帧",PortType.Number),new("specialCharges","独立战技初始次数",PortType.Number),new("freeFollowup","接续免次数检查",PortType.Boolean),new("specialOnly","接续时仅重置或缩短独立冷却",PortType.Boolean),new("keepCooldown","接续时显示原战技冷却",PortType.Boolean),new("skillToggle","仅切换形态（不算施放战技）",PortType.Boolean),
       new("normalAsSkill","本次普攻改用战技动作状态",PortType.Boolean),new("keepNormal","重置时保留普攻段数（首段）",PortType.Boolean),new("minimumNormal","本次普攻最低段（0 自动）",PortType.Number),new("nextNormal","下次普攻段（0 自动）",PortType.Number),new("hintNormal","提示下段（首段 · 0 自动）",PortType.Number),new("hintCount","提示总段数（首段 · 0 自动）",PortType.Number),new("initialCharges","战技初始次数",PortType.Number),new("cooldown","本次冷却帧",PortType.Number),
       new("airPass","允许直接接下落",PortType.Boolean),new("energyAt","本次扣能帧",PortType.Number),new("liveShift","实时衔接偏移帧",PortType.Number),
       new("waitPastEnd","允许衔接晚于动作结束",PortType.Boolean),
       ..ActionNames.Select(pair=>new PortDef("block_"+pair.Key,"禁止接"+pair.Value,PortType.Boolean))],[]),
     "skillReadout"=>([value with{Required=true},new("objects","显示队员",PortType.ObjectSet)],[]),
     "skillRead"=>([],[value]),
     "skillSetNormal"=>([exec,value with{Label="下次普攻段"}],[next]),
     "skillSwapWait"=>([exec,value with{Label="换人剩余帧"}],[next]),
     "skillResizeAction"=>([exec,value with{Label="本次动作总帧"}],[next]),
     "skillBountifulCore"=>([exec,new("objects","草原核集合",PortType.ObjectSet,true),value with{Label="迸发半径"}],[next]),
     "skillConvertCore"=>([exec,new("objects","草原核集合",PortType.ObjectSet,true),value with{Label="碰撞半径"}],[next]),
     "skillHarmony"=>([exec,new("objects","敌人",PortType.ObjectSet,true),new("contributors","贡献角色",PortType.ObjectSet,true)],[next]),
     "skillConvertVortex"=>([exec,new("objects","风旋集合",PortType.ObjectSet,true)],[next]),
     "skillRadianceTime"=>([exec,value with{Label="额外帧数"}],[next]),
     "skillTakeShard"=>([exec,new("objects","晶片集合",PortType.ObjectSet,true)],[next]),
     "skillTakeCore" or "skillDetonateCore" or "skillSetCoreLife"=>([exec,new("objects","草原核集合",PortType.ObjectSet,true)],[next]),
     "skillDewRate"=>([exec,value with{Label="效率加成"}],[next]),
     "skillSetMoonDew" or "skillConsumeDew" or "skillAddDew" or "skillAddMoonDew"=>([exec,value with{Label="数量"}],[next]),
     "skillNightLimit" or "skillNightBegin" or "skillNightGive" or "skillNightSpend"=>([exec,value with{Label=type=="skillNightLimit"?"夜魂值上限":type=="skillNightBegin"?"初始夜魂值":"夜魂值"}],[next]),
     "skillSpendStamina" or "skillStamina"=>([exec,value with{Label="体力点数"}],[next]),
     "skillEndHealToDebt"=>([exec,new("objects","接收集合",PortType.ObjectSet)],[next]),
     "skillHealToDebt"=>([exec,value with{Label="转化比例"},new("objects","接收集合",PortType.ObjectSet)],[next]),
     "skillHealScaled" or "skillHealPercent"=>([exec,value,new("given","治疗加成",PortType.Number),new("objects","接收集合",PortType.ObjectSet)],[next]),
     "skillSelfSwirl"=>([exec,value with{Label="风元素量 U"}],[next]),
     "skillSelfReact"=>([exec,value with{Label="元素量 U"}],[next with{Label="已反应"},new("else","未反应",PortType.Exec)]),
     "skillSelfAura"=>([exec,new("objects","接收集合",PortType.ObjectSet),value with{Label="元素量 U"}],[next]),
     "skillLaunch"=>([exec,new("probe","命中",PortType.Contact,true),new("damage","伤害",PortType.Damage,true),
            new("reaction","反应类型",PortType.Number)],[next,new("contact","命中时",PortType.Exec)]),
     _ when Enemy(Commands[type]) || Recipient(Commands[type])=>TargetPorts(Commands[type]),
     _ when HasValue(Commands[type])=>([exec,value],[next]),
     _=>([exec],[next])
   };
 }
 internal static void Init(BlueprintNode n){
   if(!Titles.ContainsKey(n.Type))return;
   n.HitTag="any";
   switch(n.Type){
    case "skillMotion":n.Timing=new();n.Value=3;break;
    case "skillLaunch":n.Launch=new();break;
    case "skillRead":n.Text="atk";break;
    case "skillReadout":n.Key="";break;
    case "skillExtraHitChance":n.Key="lunarcharged";n.Value=0.33;break;
    case "skillEnable":n.Key="stellarconduct";break;
    case "skillRadianceTime":n.Value=240;n.Duration=600;break;
    case "skillPolestar":n.Value=15;n.Duration=360;n.FollowActive=true;break;
    case "skillStarRule":n.Key="pulseBonus";n.Value=1;break;
    case "skillTalent":n.Key="attack";n.Value=3;break;
    case "skillPhase":n.Key="second";break;
    case "skillUseCD":n.Key="skill";n.Value=60;break;
    case "skillEnemyCount":n.Key="层数";n.Value=1;break;
    case "skillMarkEnemy":n.Key="mark";n.Duration=60;break;
    case "skillPetrify":n.Duration=240;break;
    case "skillResist" or "skillDefense" or "skillEnemyAtk":n.Key=n.Id;n.Duration=600;n.Value=-.15;break;
    case "skillReduce" or "skillExtendCD" or "skillResetCD":n.Key="skill";break;
    case "skillRestrictHeal":n.Key=n.Id;n.Text="";n.Who="self";n.Duration=300;n.Width=310;break;
    case "skillEndHealToDebt":n.Key=n.Id;n.Who="self";break;
    case "skillHealToDebt":n.Key=n.Id;n.Who="self";n.Duration=300;n.Value=1;n.Shared=true;n.Width=310;break;
    case "skillInfuse":n.Key=n.Id;n.Element="cryo";n.Who="self";n.Duration=300;n.Width=310;break;
    case "skillActionLock":n.Key="形态";n.HitTag="dash";n.Duration=60;break;
    case "skillActionLabel":n.Key="起手";n.Text="";break;
    case "skillNightBegin" or "skillNightLimit":n.Value=60;break;
    case "skillNightGive" or "skillNightSpend":n.Value=1;break;
    case "skillSetNormal":n.Value=1;break;
    case "skillStamHold" or "skillStamRelease":n.Key="体力恢复";break;
    case "skillSwapWait":n.Value=4;break;
    case "skillResizeAction":n.Value=60;n.ICD=0;break;
    case "skillSetCoreLife":n.Duration=1;break;
    case "skillBountifulCore":n.Value=6.5;n.Duration=24;break;
    case "skillConvertCore":n.Value=2;n.Duration=720;break;
    case "skillDewRate":n.Key="生成效率";n.Value=.25;n.Duration=0;break;
    case "skillConsumeDew" or "skillAddDew" or "skillAddMoonDew":n.Value=1;break;
    case "skillSetMoonDew":n.Value=0;break;
    case "skillStamina" or "skillSpendStamina":n.Value=10;break;
    case "skillRevive":n.Value=1;n.Who="active";break;
    case "skillTouch":n.Element="physical";n.Who="active";n.Key="零伤害受击";break;
    case "skillSelfSwirl":n.Value=1;n.Width=306;break;
    case "skillSelfReact":n.Element="electro";n.Who="active";n.Value=1;n.Width=306;break;
    case "skillSelfAura":n.Element="cryo";n.Who="active";n.Duration=60;n.Value=1;n.Width=306;break;
    case "skillBoostShield":n.Key="护盾";n.Value=100;break;
    case "skillSetShieldLife":n.Key="护盾";n.Duration=60;break;
    case "skillDismissShield":n.Key="护盾";break;
    case "skillShield":n.Duration=300;n.Key="护盾";n.Value=1000;break;
    case "skillJumpAssist":n.Key="强化跳跃";n.Duration=960;n.Who="team";break;
    case "skillMemberMark" or "skillStatus" or "skillExtend":n.Duration=60;goto default;
    default:n.Key=n.Id;n.Value=1;break;
   }
 }
 internal static Obj Command(BlueprintNode n,IrResult result,Obj targets=null){
   var op=Commands[n.Type];
   void Error(string message)=>result.Issues.Add(new("actor.command",IssueLevel.Error,message,n.Id));
   if(n.Duration is <0 or >36000||n.ICD is <0 or >36000||n.Who is not ("self" or "team" or "active"))Error("持续帧、冷却或作用范围无效。");
   if(op=="petrify"&&targets==null)Error("请选择要石化的敌人。");
   if(Enemy(op)&&op!="petrify"&&(string.IsNullOrWhiteSpace(n.Key)||targets==null))Error("需要敌人集合和不为空的修正键。");
   if(op=="touch"&&!SkillImpact.Elements.Contains(n.Element))Error("请指定受击元素或物理类型。");
   if(op=="selfReact"&&(n.Element==null||!SelfElements.ContainsKey(n.Element)))result.Issues.Add(new("reaction.element",IssueLevel.Error,"触发元素仅支持冰、火、水、雷、草元素。",n.Id,"element"));
   if(op=="selfAura"){
     if(n.Element==null||!SelfElements.ContainsKey(n.Element))result.Issues.Add(new("aura.element",IssueLevel.Error,"角色附着仅支持冰、火、水、雷、草元素。",n.Id,"element"));
     if(n.Duration<1)result.Issues.Add(new("aura.duration",IssueLevel.Error,"角色附着持续帧应为 1 至 36000。",n.Id,"duration"));
   }
   if(op=="endHealToDebt"&&string.IsNullOrWhiteSpace(n.Key))Error("请填写要解除的治疗转化名称。");
   if(op=="healToDebt"&&(string.IsNullOrWhiteSpace(n.Key)||n.Duration<1))Error("请填写转化名称与正持续帧。");
   if(op=="infuse"&&(string.IsNullOrWhiteSpace(n.Key)||n.Duration<1||!InfusionFilters.ContainsKey(n.HitTag??"")||!SkillImpact.Elements[..7].Contains(n.Element)))Error("武器附魔需要七种元素之一、适用攻击、附魔键与正持续帧。");
   if(op=="particle"&&n.Element!="none"&&!SkillImpact.Elements[..7].Contains(n.Element))Error("微粒请选择七种元素之一或无元素。");
   if(op=="harmony"&&targets==null)Error("请连接月笼谐奏的敌人集合。");
   if(op=="convertVortex"&&targets==null)Error("请选择星辉风旋集合。");
   if(op=="radianceTime"&&n.Duration<1)Error("辉映时长加成需要正持续帧。");
   if(op=="takeShard"&&targets==null)Error("请选择结晶晶片集合。");
   if(op is "bountifulCore" or "convertCore" or "takeCore" or "detonateCore" or "setCoreLife"&&targets==null)Error("请选择草原核集合。");
   if(op=="setCoreLife"&&n.Duration<1)Error("草原核剩余帧应为 1 至 36000。");
   if(op is "bountifulCore" or "convertCore"&&n.Duration<1)Error("转化草原核需要正持续帧。");
   if(op=="setShieldLife"&&(n.Duration<1||n.Duration>36000))Error("护盾剩余帧应为 1 至 36000。");
   if(op is "dismissShield" or "setShieldLife" or "boostShield"&&(string.IsNullOrWhiteSpace(n.Key)||n.Key.IndexOfAny(['\r','\n'])>=0))Error("请输入自己的单行护盾名。");
   if(op=="shield"&&n.Duration<1)Error("护盾持续帧需要大于 0。");
   if(op is "dewRate" or "releaseClaim" or "extend" or "status" or "cancelTask" or "particle" && string.IsNullOrWhiteSpace(n.Key))Error("状态、任务或微粒需要有效的名称。");
   if(op is "memberMark" or "jumpAssist" &&(string.IsNullOrWhiteSpace(n.Key)||n.Key.IndexOfAny(['\r','\n'])>=0))Error("请填写单行队员标记名。");
   if(op=="extraHitChance"&&n.Key is not ("lunarcharged" or "lunarcrystallize"))Error("请选择月感电或月结晶。");
   if(op=="stellarRule"&&!StarKeys.Contains(n.Key))Error("请选择一项星反应参数。");
   if(op=="flag"&&!(Features.Contains(n.Key)||NamedTrait(n.Key)&&ValidTrait(n.Key[TraitPrefix.Length..]))||op=="talent"&&!TalentKeys.Contains(n.Key)||
     op is "reduce" or "extendCD" or "reset" or "useCD"&&n.Key is not ("skill" or "burst" or "special_skill")||op=="phase"&&n.Key is not ("first" or "second"))Error("目标类型无效。");
   if(op is "stat" or "attack"&&!Blueprint.Stats.Contains(n.Stat)||op is "react" or "attack" or "elevation" or "base"&&!ModSignature.TagLabels.ContainsKey(n.HitTag))Error("属性或攻击类型无效。");
   var command=new Obj{["op"]=op,["key"]=n.Key,["stat"]=n.Stat,["who"]=n.Who,["tag"]=n.HitTag,["duration"]=n.Duration,
     ["icd"]=n.ICD,["hitlag"]=n.Hitlag,["extra"]=n.Shared,["element"]=n.Element};
   if(op is "stamHold" or "stamRelease"&&string.IsNullOrWhiteSpace(n.Key))Error("请填写体力恢复限制名。");
   if(op=="restrictHeal"){
     if(string.IsNullOrWhiteSpace(n.Key)||(n.Key+n.Text).IndexOfAny(['\r','\n'])>=0)Error("请填写单行限制名。自身治疗例外可留空。");
     command["tag"]=n.Text??"";
   }
   if(op=="actionLock"&&n.WaitRecovery)command["waitRecovery"]=true;
   if(op=="actionLock"&&(string.IsNullOrWhiteSpace(n.Key)||!ActionNames.ContainsKey(n.HitTag??"")))Error("请选择动作并填写限制名。");
   if(op=="actionLabel"){
     if(string.IsNullOrWhiteSpace(n.Key)||(n.Key+n.Text).IndexOfAny(['\r','\n'])>=0)Error("请填写单行的动作阶段名。");
     command["key"]=n.Key?.Trim();command["stat"]=n.Text?.Trim()??"";
   }
   if(op=="polestar"){
     if(n.Duration<1||n.Duration>36000)Error("极星辉域的持续帧应为 1 至 36000。");
     command["followActive"]=n.FollowActive;
   }
   if(op=="shield"){
     if(n.ShieldElement!=null&&n.ShieldElement!="none"&&!SkillImpact.Elements[..7].Contains(n.ShieldElement))Error("护盾元素无效。");
     command["shieldElement"]=n.ShieldElement??"none";command["followActive"]=n.FollowActive;
     if(n.PerCast)command["castShield"]=true;
   }
   if(n.PublicKey&&op is "resist" or "defense" or "enemyAtk" or "removeEnemy")command["publicKey"]=true;
   if(targets!=null)command["targets"]=targets;
   return command;
 }
}

static partial class SkillIr {
 internal static void BindMotion(BlueprintDoc doc,Obj c,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r){
   var reads=new Arr();
   foreach(var n in doc.Nodes){
     if(n.Type=="skillReadout"){
       if(string.IsNullOrWhiteSpace(n.Name)||reads.Any(x=>x["name"].Str()==n.Name))
         r.Issues.Add(new("actor.readout",IssueLevel.Error,"逐帧观察需要不重复的名称。",n.Id));
       var read=new Obj{["name"]=n.Name,["value"]=Expr(n,"value",0,nodes,incoming,r)};
       if(SharedNodes.Set(n,"objects",nodes,incoming,r) is Obj set)read["targets"]=set;
       // Older automatically created readouts used the internal node id
       // for their display name. Preserve any actual user-provided alias.
       if(!string.IsNullOrWhiteSpace(n.Key)&&n.Key.Trim()!=n.Id)read["label"]=n.Key.Trim();
       reads.Add(r.Mark(read,n.Id));
     }
     if(n.Type!="skillMotion")continue;
     var t=n.Timing;
     if(c.ContainsKey("motion")||t==null||t.Channel&&doc.Tracks.Any(t=>t.Kind=="action")||t.Queue<0||t.Queue>t.MaxRecovery||t.EnergyDelay is <0 or >3600||
        t.Cancel.Any(x=>!ActorOps.ActionNames.ContainsKey(x.Key)||x.Value<0||x.Value>t.MaxRecovery)||t.Deny.Any(k=>!ActorOps.ActionNames.ContainsKey(k))||
        t.Support.Count is not (0 or 2)){
       r.Issues.Add(new("actor.timing",IssueLevel.Error,"一个技能只能有一份动作衔接。检查帧数，持续重击与主动作轨道不能同时占用。",n.Id));continue;
     }
     var m=new Obj{["queue"]=t.Queue,["speed"]=t.Speed,["energyDelay"]=t.EnergyDelay,["channel"]=t.Channel,
       ["cancel"]=new Obj(t.Cancel.Select(x=>new KeyValuePair<string,J>(x.Key,x.Value))),["deny"]=new Arr(t.Deny.Select(v=>(J)v).ToArray()),
       ["support"]=new Arr(t.Support.Select(v=>(J)v).ToArray())};
     if(t.Channel){
       m["limit"]=Expr(n,"limit",n.Value,nodes,incoming,r);m["alternate"]=Expr(n,"alternate",0,nodes,incoming,r);
     }
     Wired(m,n,nodes,incoming,r,ActorOps.ActionNames.Keys.Select(k=>"block_"+k).ToArray());
     if(t.Channel&&ActorOps.ActionNames.Keys.Any(k=>m["inputs"]?["block_"+k]!=null))
       r.Issues.Add(new("motion.block",IssueLevel.Error,"分段引导不支持本次禁止接续条件。",n.Id));
     if(t.DirectCharge)m["directCharge"]=true;
     if(!t.Channel&&t.LiveCancel)m["liveCancel"]=true;
     if(t.ChargeRule is "chain" or "noLast" or "afterNormal"&&!t.DirectCharge)m["chargeRule"]=t.ChargeRule;
     else if(!string.IsNullOrEmpty(t.ChargeRule))r.Issues.Add(new("motion.charge",IssueLevel.Error,"重击衔接条件无效或重复。",n.Id));
     if(!t.Channel&&t.Normalized is {Count:>0}){
       var normalized=t.Normalized.Intersect(t.Cancel.Keys).ToArray();
       if(normalized.Length>0)m["normalized"]=new Arr(normalized.Select(x=>(J)x).ToArray());
     }
     if(t.RequireAir)m["requireAir"]=true;
     if(t.CooldownDelay>0)m["cooldownDelay"]=t.CooldownDelay;
     if(!t.Channel){
       if(n.Duration>0)m["length"]=n.Duration;
       if(n.Duration is <0 or >ActorTiming.FrameLimit)r.Issues.Add(new("motion.length",IssueLevel.Error,"动作总帧应为 1 至 "+ActorTiming.FrameLimit+"，或填 0 沿用动作表。",n.Id));
       Wired(m,n,nodes,incoming,r,ParameterFields.For(n).Select(x=>x.Id).ToArray());
     }
     Wired(m,n,nodes,incoming,r,"canStart","stamina","staminaNeed","defaultMove","ignoreDashCD","dashCostDelay","aimRelease","aimTurn","aimStart","aimFull","aimRadius","aimAngle","segmented","supportOnce","burstReady","energyCost","burstFollowup","burstAsPlunge","normalAsCharge","chargePass","actionState","entrySkill","swapSkill","followup","followupCD","parallelCD","specialCharges","freeFollowup","specialOnly","keepCooldown","skillToggle","airPass","energyAt","normalAsSkill","keepNormal","minimumNormal","nextNormal","hintNormal","hintCount","initialCharges","cooldown","liveShift","waitPastEnd");
     if(m["inputs"] is Obj inputs){
       (string id,string name,int min,int max,bool frames)[] sight=[
         ("aimRelease","瞄准松手帧",0,36000,true),("aimStart","指示起始帧",0,36000,true),("aimFull","指示满幅帧",0,36000,true),
         ("aimTurn","左右各限",0,180,false),("aimRadius","指示半径",0,120,false),("aimAngle","指示开角",1,360,false)];
       if(inputs["aimRelease"]==null&&sight.Any(f=>inputs[f.id]!=null))
         r.Issues.Add(new("actor.timing",IssueLevel.Error,"请连接「瞄准松手帧」，用来确定转向限制和指示区的结束时间。",n.Id,"aimRelease"));
       foreach(var f in sight)
         if(inputs[f.id]?["const"] is {} raw&&(raw.D()<f.min||raw.D()>f.max||f.frames&&raw.D()!=Math.Truncate(raw.D())))
           r.Issues.Add(new("parameter.invalid",IssueLevel.Error,$"「{f.name}」应为 {f.min} 至 {f.max} 的{(f.frames?"整数":"数值")}。",n.Id,f.id));
     }
     if((m.ContainsKey("liveCancel")||m["inputs"]?["liveCancel"]!=null)&&doc.Tracks.Any(v=>v.Kind=="action"))
       r.Issues.Add(new("motion.dynamic",IssueLevel.Error,"主动作轨已控制输入权限，不能同时启用实时衔接。",n.Id,"liveCancel"));
     if(m["inputs"]?["liveShift"] is {} shift&&(t.Channel||doc.Tracks.Any(v=>v.Kind=="action")||shift["const"] is {} frames&&(frames.D() is <-3600 or >3600||frames.D()!=Math.Truncate(frames.D()))))
       r.Issues.Add(new("motion.shift",IssueLevel.Error,"实时偏移只能用于无主状态轨的普通动作，范围为 -3600 至 3600 的整数帧。",n.Id,"liveShift"));
     if(m["inputs"]?["actionState"] is {} animation){
       if(new[]{"normalAsSkill","normalAsCharge","burstAsPlunge"}.Any(key=>m["inputs"][key]!=null))
         r.Issues.Add(new("motion.duplicateState",IssueLevel.Error,"本次动作状态与旧的动作状态切换输入不能同时连接。",n.Id,"actionState"));
       if(animation["const"] is {} stateValue&&(stateValue.D() is <1 or >9||stateValue.D()!=Math.Truncate(stateValue.D())))
         r.Issues.Add(new("motion.actionState",IssueLevel.Error,"选择攻击、技能或移动状态。待机与换人由队伍控制。",n.Id,"actionState"));
     }
     if(m["inputs"]?["initialCharges"]?["const"] is {} charges&&(charges.D() is <1 or >9||charges.D()!=Math.Truncate(charges.D())))
       r.Issues.Add(new("motion.initialCharges",IssueLevel.Error,"战技初始次数应为 1 至 9 的整数。",n.Id,"initialCharges"));
     if(m["inputs"]?["cooldown"]?["const"] is {} cooldown&&(cooldown.D() is <0 or >36000||cooldown.D()!=Math.Truncate(cooldown.D())))
       r.Issues.Add(new("motion.cooldown",IssueLevel.Error,"本次冷却帧应为 0 至 36000 的整数。",n.Id,"cooldown"));
     if(m["inputs"]?["supportOnce"]!=null&&t.Channel)
       r.Issues.Add(new("motion.once",IssueLevel.Error,"分段引导不支持单次普攻协同。",n.Id,"supportOnce"));
     if(m["inputs"]?["segmented"]!=null&&t.Channel)
       r.Issues.Add(new("motion.segment",IssueLevel.Error,"分段引导由引导器管理延续段，不能同时连接当前动作是延续段。",n.Id,"segmented"));
     if(m["inputs"]?["energyCost"]?["const"] is {} amount&&(amount.D() is <0 or >200))
       r.Issues.Add(new("motion.energyCost",IssueLevel.Error,"本次能量消耗应在 0 至角色能量上限之间。",n.Id,"energyCost"));
     if(t.Channel&&m["inputs"]?["skillToggle"]!=null)r.Issues.Add(new("motion.toggle",IssueLevel.Error,"仅切换形态不支持分段引导。",n.Id,"skillToggle"));
     if(t.Channel)foreach(var port in new[]{"dashCostDelay","burstReady","energyCost","burstFollowup","burstAsPlunge","normalAsCharge","chargePass","actionState"})
       if(m["inputs"]?[port]!=null)r.Issues.Add(new("motion.burst",IssueLevel.Error,"动作状态替换及爆发资源条件不支持分段引导。",n.Id,port));
     if((m["inputs"]?["entrySkill"]!=null||m["inputs"]?["swapSkill"]!=null)&&t.Channel)
       r.Issues.Add(new("motion.entry",IssueLevel.Error,"入场战技只适用于普通动作，不能用于分段引导。",n.Id,"entrySkill"));
     if(m["inputs"]?["airPass"]!=null&&!t.RequireAir)r.Issues.Add(new("motion.air",IssueLevel.Error,"连接「允许直接接下落」需启用「下落须腾空并落地」。",n.Id,"airPass"));
     if(m["inputs"]?["energyAt"]?["const"] is {} at&&(at.D() is <0 or >3600||at.D()!=Math.Truncate(at.D())))
       r.Issues.Add(new("motion.energyAt",IssueLevel.Error,"扣能帧需要 0 至 3600 的整数。",n.Id,"energyAt"));
     if(m["inputs"]?["keepCooldown"]!=null&&m["inputs"]?["followup"]==null)
       r.Issues.Add(new("motion.keepCooldown",IssueLevel.Error,"保留原战技冷却需要连接「战技接续中」。",n.Id,"keepCooldown"));
     if(m["inputs"]?["specialCharges"] is {} extraQueue){
       if(t.Channel||m["inputs"]?["followup"]==null||m["inputs"]?["parallelCD"]!=null||m["inputs"]?["followupCD"]!=null)
         r.Issues.Add(new("motion.specialCharges",IssueLevel.Error,"独立战技次数只适用于非引导接续，需连接战技接续条件，不能并用并行冷却或接续冷却剩余帧。",n.Id,"specialCharges"));
       if(extraQueue["const"] is {} count2&&(count2.D() is <1 or >9||count2.D()!=Math.Truncate(count2.D())))
         r.Issues.Add(new("motion.specialCharges",IssueLevel.Error,"独立战技初始次数应为 1 至 9 的整数。",n.Id,"specialCharges"));
     }
     if(m["inputs"]?["specialOnly"]!=null&&m["inputs"]?["specialCharges"]==null)
       r.Issues.Add(new("motion.specialOnly",IssueLevel.Error,"独立战技单独接受冷却调整时需要设置初始次数。",n.Id,"specialOnly"));
     if(m["inputs"]?["freeFollowup"]!=null&&m["inputs"]?["specialCharges"]==null)
       r.Issues.Add(new("motion.freeFollowup",IssueLevel.Error,"免次数检查需要设置独立战技初始次数。",n.Id,"freeFollowup"));
     if(m["inputs"]?["parallelCD"] is {} second){
       if(t.Channel||m["inputs"]?["followup"]==null||m["inputs"]?["followupCD"]!=null)
         r.Issues.Add(new("motion.parallelCD",IssueLevel.Error,"并行冷却需要非引导动作并连接「战技接续中」，与手动的「接续冷却剩余帧」互斥。",n.Id,"parallelCD"));
       if(second["const"] is {} frames2&&(frames2.D() is <1 or >36000||frames2.D()!=Math.Truncate(frames2.D())))
         r.Issues.Add(new("motion.parallelCD",IssueLevel.Error,"并行战技冷却帧应为 1 至 36000 的整数。",n.Id,"parallelCD"));
     }
     if(m["inputs"]?["followupCD"] is {} cd){
       if(m["inputs"]["followup"]==null)
         r.Issues.Add(new("motion.followup",IssueLevel.Error,"设置接续冷却时须连接「战技接续中」。",n.Id,"followup"));
       if(cd["const"] is {} v&&(v.D() is <0 or >36000||v.D()!=Math.Truncate(v.D())))
         r.Issues.Add(new("motion.followupCD",IssueLevel.Error,"接续冷却剩余帧应为 0 至 36000 的整数。",n.Id,"followupCD"));
     }
     if(m["inputs"]?["stamina"]?["const"] is {} cost&&cost.D() is <0 or >240)
       r.Issues.Add(new("motion.stamina",IssueLevel.Error,"体力消耗应为 0 至 240。",n.Id,"stamina"));
     if(m.ContainsKey("inputs"))m["node"]=n.Id;
     c["motion"]=r.Mark(m,n.Id);
   }
   if(reads.Count>0)c["reads"]=reads;
 }
 static Obj Launch(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r,Arr cb){
   var request=Submit(n,nodes,incoming,r)?["submit"];
   if(request==null||request["damage"]==null)return null;
   var p=n.Launch;var damage=request["damage"];var area=request["area"];
   if(p==null||p.Center is not ("owner" or "primary" or "victim")||!ActorOps.Series.Contains(p.ICD)||area["pick"].Str()!="all"||
     p.Snapshot<0||p.Snapshot>damage["delay"].I()||p.Units is <0 or >4||p.Hitlag is <0 or >360||p.Factor is <0 or >1||
     p.Travel!=""&&!Regex.IsMatch(p.Travel??"","^[a-zA-Z_][a-zA-Z_0-9]*$")){
     r.Issues.Add(new("actor.launch",IssueLevel.Error,"发射攻击要求完整范围及有效帧数。快照帧不得晚于命中帧。",n.Id));return null;
   }
   if(!damage.AsObject().ContainsKey("label"))damage["label"]=n.Name;
   damage["poise"]=p.Poise;
   // Detach instead of copying. The source map tracks identity down to the scalar.
   request.AsObject().Remove("area");request.AsObject().Remove("damage");
   var shot=new Obj{["area"]=area,["damage"]=damage,["center"]=p.Center,["icd"]=p.ICD,["units"]=p.Units,
     ["hitlag"]=p.Hitlag,["factor"]=p.Factor,["blunt"]=p.Blunt,["alternatePoise"]=p.AlternatePoise,
     ["defenseHalt"]=p.DefenseHalt,["snapshot"]=p.Snapshot,["travel"]=p.Travel,["reaction"]=Expr(n,"reaction",0,nodes,incoming,r)};
   if(request["targets"] is Obj selected){
     request.AsObject().Remove("targets");shot["targets"]=selected;
     if(request["setOnly"]?.GetValue<bool>()==true)shot["setOnly"]=true;
   }
   Wired(shot,n,nodes,incoming,r,ParameterFields.For(n).Select(x=>x.Id).ToArray());
   return new Obj{["type"]="launch",["node"]=n.Id,["launch"]=shot,["then"]=cb};
 }
}

sealed partial class BlueprintPane {
 void ActorProperties(BlueprintNode n){
   void Label(string text,FrameworkElement value)=>props.Children.Add(Labelled(text,value,78));
   void Choice(string text,string[] keys,string[] names,string v,Action<string> set)=>Label(text,Pick(names,Math.Max(0,Array.IndexOf(keys,v)),i=>s.Edit(()=>set(keys[i]))));
   void Options(string name,Dictionary<string,string> keys,string v,Action<string> set)=>Choice(name,keys.Keys.ToArray(),keys.Values.ToArray(),v,set);
   void Num(string text,double value,double lo,double hi,bool whole,Action<double> set)=>Label(text,new NumericField(Blueprint.Fmt(value),lo,hi,whole,v=>{
     if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var x))s.Edit(()=>set(x),false);
   },110));
   void Key(string name,string value,Action<string> set){
     var field=Box(value);
     field.LostKeyboardFocus+=(_,_)=>{var v=field.Text.Trim();if(v!=value)s.Edit(()=>set(v),false);};
     Label(name,field);
   }
   void Flag(string label,bool v,Action<bool> set)=>props.Children.Add(Check(label,v,x=>s.Edit(()=>set(x))));
   void Note(string text)=>props.Children.Add(Para(text,Dim));
   switch(n.Type){
    case "skillRead":{
      var queries=new Dictionary<string,string>(ActorOps.Queries);
      foreach(var (k,v) in new Dictionary<string,string>{{"cryo","冰"},{"pyro","火"},{"hydro","水"},{"electro","雷"},{"dendro","草"},{"anemo","风"},{"geo","岩"}})
        queries["aura."+k]="目标附着 · "+v;
      ActorOps.AddSelfQueries(queries);
      Options("读取",queries,n.Text,v=>{n.Text=v;if(v=="priorAction"&&!ActorOps.ActionNames.ContainsKey(n.Key??""))n.Key="skill";});
      if(n.Text=="priorAction")Options("上一动作",ActorOps.ActionNames,n.Key,v=>n.Key=v);
      if(n.Text=="swapTarget")Note("按下队员头像时提供队伍位置，第一位是 1。普通施放为 0。若动作衔接的「手动换人改为战技」为真，本次保留当前角色。");
      if(n.Text=="worldStatus"){Key("全场状态名",n.Key,v=>n.Key=v);Note("读取战斗全场状态的剩余帧，例如 lunarcharged-cloud。未激活、到期或不存在时返回 0。");}
      if(n.Text is "shieldHP" or "shieldLeft"){Key("护盾名",n.Key,v=>n.Key=v);Note("由当前蓝图角色或本件装备生成的同名护盾。"+(n.Text=="shieldHP"?"吸收量按接收者合计。":"取各接收者中最长的剩余时间。")+"没有护盾时返回 0。");}
      if(n.Text is "priorArg" or "startArg" or "hasStartArg")Key("参数名",n.Key,v=>n.Key=v);
      if(n.Text is "startArg" or "hasStartArg")Note("读取配队时填写的角色参数，例如 start_energy。参数缺省时返回 0，可用是否填写区分明确填写的零。");
      if(n.Text is "entrySkill" or "entryManual")Note("换人完成时和本次入场战技内读到 1。手动换人可用第二项区分，普通起手为 0。");
      if(n.Text is "priorAction" or "priorArg")Note("在起手时读取前一动作。缺省参数为 0。延迟读取时取最近已开始的动作。");
      if(n.Text.StartsWith("selfAura."))Note("读取场上角色当前剩余的元素量，单位 U。未附着时返回 0。");
      if(n.Text=="hasInfusion")Key("附魔键",n.Key,v=>n.Key=v);
      if(n.Text is "status" or "hasStatus")Key("状态名",n.Key,v=>n.Key=v);
      if(n.Text is "rankAttack" or "rankSkill" or "rankBurst")Note("含命座与天赋等级提升，从 1 开始。可直接连接「天赋倍率」的等级输入。");
      if(n.Text=="radiance")Note("0 无星辉，1 星超导，2 星扩散。极星辉域优先。");
      if(n.Text=="reaction")Note("1 直接星超导，2 直接星扩散，3 星扩散反应。其他伤害返回 0。");
      return;
    }
    case "skillReadout":
      Key("显示名",n.Key,v=>n.Key=v);
      Note("逐帧面板和优化目标默认使用节点名称。接入「显示队员」后，帧末在所选每名队员下显示相同的值。空集合不显示，未连接时显示在持有者名下。重名时自动编号。");
      Note("排轴条件仍使用持有者和节点名称，例如 .角色编号.readout.名称。可为每名队员分别接入数值，用相同的显示名。");return;
    case "skillMotion":{
      Note("瞄准松手帧从动作起手算起，0 关闭瞄准。左右各限以起手朝向为中线，0 不限转角。指示半径从起始帧到满幅帧线性展开。伤害由松手时的发射攻击节点单独判定。");
      Note("冲刺、跳跃与行走可在起手时选择「改用通用移动动作」。开启时走系统移动逻辑，本动作图的施放入口和时间轴不会执行。");
      var t=n.Timing??=new();
      Note("「实时衔接偏移帧」在判断下一动作时求值，叠加到已设置的衔接帧上，限定在零与动作总帧之间。排队帧保持不变。");
      Note("「允许起手」未连接时允许施放。若条件为假，试排会在该动作报错并指出对应的动作衔接节点。");
      Note("起手所需体力只用于检查，不会额外扣除。体力消耗允许 0 至 240，未连接时重击沿用角色面板，冲刺按通用消耗。特殊冲刺可忽略连续冲刺冷却。");
      Note("「爆发资源足够」连接战意等自定义条件，每次尝试排入爆发时检查。资源不足时继续等候，忽略能量时跳过。");
      Note("「当前动作是延续段」随动作切换事件发出，供监听器区分首次和持续输入。未连接时为否。");
      Note("战技接续中为真时仅检查接续冷却，不消耗原战技次数。可接状态剩余帧，留空视为就绪。接续结束后显示原战技冷却。");
      Flag("持续重击",t.Channel,v=>t.Channel=v);
      Options("重击衔接",ActorTiming.ChargeModes,t.ChargeMode,v=>t.ChargeMode=v);
      Flag("下落须腾空并落地",t.RequireAir,v=>t.RequireAir=v);
      if(t.RequireAir)Note("「允许直接接下落」成立时可跳过腾空检查，仍按下落动作落地。");
      if(t.Channel){
         var d=s.Doc.Ability;
         Num("额外前摇",d.Windup,0,600,true,v=>d.Windup=(int)v);
         Num("阶段一起手",d.FirstTick,1,600,true,v=>d.FirstTick=(int)v);
         Num("阶段二起手",d.OverdriveFirstTick,1,600,true,v=>d.OverdriveFirstTick=(int)v);
         Num("每段帧数",d.BeamRate,1,600,true,v=>d.BeamRate=(int)v);
         Num("缺省段数",n.Value,1,256,true,v=>n.Value=v);
         Note("排轴用 count 或 beams 指定段数，也可以单独用 frames 指定持续帧。衔接帧数相对收尾起点。");
      }else{
        Note("动作总帧填 0 沿用动作表。默认在起手时取值。开启实时衔接后，每次判断下一动作时重新读取对应衔接帧，再加上实时偏移。");ParameterRows(n);
        Num("扣能帧",t.EnergyDelay,0,3600,true,v=>t.EnergyDelay=(int)v);
      }
      if(t.Channel)Num("默认后摇",t.Queue,0,3600,true,v=>t.Queue=(int)v);
      if(!t.Channel)Note("勾选「计入停顿」时，该衔接按战斗帧计时。排队帧仍按角色实际动作计时。");
      props.Children.Add(T("可接动作 · 帧",Blue,13,true));
      Note("「禁止接…」输入在动作起手时采样，限制本次动作的下一步。未连接时沿用下列衔接设置。");
      foreach(var (k,label) in ActorOps.ActionNames){
        var enabled=t.Cancel.ContainsKey(k);var denied=t.Deny.Contains(k);
        Choice(label,["inherit","allow","deny"],["默认","指定帧","禁止"],denied?"deny":enabled?"allow":"inherit",v=>{
           t.Deny.Remove(k);t.Cancel.Remove(k);if(v!="allow")t.CountHitlag(k,false);if(v=="deny")t.Deny.Add(k);if(v=="allow")t.Cancel[k]=t.Queue;
        });
        if(t.Channel&&enabled)Num("衔接帧",t.Cancel[k],0,3600,true,v=>t.Cancel[k]=(int)v);
      }
      Flag("设置协同攻击起始延迟",t.Support.Count==2,b=>t.Support=b?[0,0]:[]);
      if(t.Support.Count==2)Note("协同起始延迟从普攻第一段读取，支持按当前形态接入 0 至 600 帧。读取本身的延迟时使用未接线的基础值。");
      return;
    }
    case "skillLaunch":{
      var p=n.Launch??=new();
      ParameterRows(n);
      Key("飞行参数",p.Travel,v=>p.Travel=v);
      Note("伤害节点设置命中延迟。填入 travel 后可由排轴覆盖快照至命中的飞行帧数。");
      Note("反应类型 0 常规，1 直接星超导，2 直接星扩散。命中时为逐目标回调。");return;
    }
   }
   var op=ActorOps.Commands[n.Type];
   ParameterRows(n);
   if(ActorOps.Recipient(op)){
     Note("接入「接收集合」后，在执行时确定接收者。空集合无人接收。未接线时采用「默认接收者」。");
   }
   if(op=="actionLock"){
     Key("限制名",n.Key,v=>n.Key=v);
     Note("开启「等待恢复」后，排轴等待间隔结束再执行。关闭时遇到受限动作会报错。持续帧 0 只解除本来源、同名且同动作的限制。");
   }
   if(op=="actionLabel"){
     Key("阶段名",n.Key,v=>n.Key=v);
     Key("时间轴简称",n.Text,v=>n.Text=v);
     Note("执行时标记本次动作的阶段。逐帧显示阶段名，时间轴显示最后写入的简称。简称留空沿用原动作按键。");
   }
   if(op=="releaseClaim"){
     Key("同名占用",n.Key,v=>n.Key=v);
     Note("逐个解除接收者身上允许同名替换的占用及其效果。私有状态和未开放替换的占用会保留。");
   }
   if(op=="enemyCount"){
     Key("计数编号",n.Key,v=>n.Key=v);
     Note("写入 0 至 10 亿的整数。按持有者和目标独立保存，目标可为敌人或战斗物件，填 0 清除。同一持有者的其他蓝图可用「读取属性 → 敌人计数」读取。");
   }else if(op=="petrify"){
     Note("石化目标停止攻击与牵引，冻结被解除，不触发碎冰。持续帧为 0 时解除。可在战斗环境设置免疫，或通过读取属性查看敌人的石化剩余帧。");
   }else if(op=="markEnemy"){
     Key("状态名",n.Key,v=>n.Key=v);
     Note("同一敌人同名标记刷新，持续帧 0 移除。用筛选集合排除带有该标记的敌人。公开状态名可跨来源读取。");
   }else if(ActorOps.Enemy(op)){
     Key("修正键",n.Key,v=>n.Key=v);
     Note("每个敌人分别计时。共用修正键开启后，不同来源的同名修正也会互相替换，移除时同样要开启此项。数值 -0.15 表示降低 15%，持续帧 0 表示常驻。");
   }
   if(op=="enemyAtk")Note("只修正所选敌人的攻击力，按比例相加，最低为 0。战斗环境可指定周期受击来源。环境伤害、生命值损耗与草原核自伤保持原值。");
   if(op=="touch")Note("触发受到攻击及受击结算，保留来源和元素。护盾与生命值不变。需要附着时另接施加角色附着。");
   if(op=="selfReact")Note("用持有者的元素量与场上角色已有的元素附着进行反应判定。超载等反应可命中周围敌人。未反应时不追加附着，需要保留元素请把「未反应」接到「施加角色附着」。");
   if(op=="selfSwirl")Note("由持有者对场上角色身上的元素触发风反应。没有可扩散的附着时跳过。不会扣除生命或消耗护盾。");
   if(op=="selfAura"){
     Note("每名队员独立附着，换人后继续衰减。要限制在领域内，请接「读取领域成员」的圈内成员。默认接收者为场上角色。");
     Note("首次附着按持续帧衰减。同元素再次附着取较大值，沿用当前衰减速度。此节点只施加角色自身附着，不扣血，不触发命中。可用「战斗数据」观察剩余元素量。");
   }
   if(op=="restrictHeal"){
     Key("限制名",n.Key,v=>n.Key=v);
     Key("自身治疗例外",n.Text??"",v=>n.Text=v);
     Note("限制期间拒绝治疗，生命之契不会因此改变。例外须与本人治疗节点的日志来源完全一致，留空时所有治疗均无效。持续帧 0 表示常驻。");
   }
   if(op=="endHealToDebt"){
     Key("转化名称",n.Key,v=>n.Key=v);
     Note("解除同一来源、同一名称的治疗转化。保留已有的生命之契，后续治疗先抵消生命之契。");
   }
   if(op=="healToDebt"){
     Key("转化名称",n.Key,v=>n.Key=v);
     Note("接收治疗时先计入治疗加成与受治疗加成。转化期间不回复生命值，改为按比例增加生命之契。填 1 表示 100%，0.8 表示 80%。同名刷新，多个转化同时生效时取最高比例。");
   }
   if(op=="infuse"){
     Key("附魔键",n.Key,v=>n.Key=v);
     Note("只影响允许附魔的攻击，在取样时确定元素。不可覆盖的附魔生效期间会拒绝后续附魔。角色自身附着请用「施加角色附着」。");
   }
   if(op=="setNormal")Note("立即设置持有者下一次普通攻击使用的段数。1 表示从第一段开始。普攻起手时应接在普攻前事件上，本段结束后改段可用动作衔接的下次普攻段。");
   if(op=="nightPulse")Note("接入实际命中敌人的回调，沿用命中的来源和目标。不会消耗常规夜魂迸发冷却，也不会新增一次伤害。不能由夜魂迸发再次触发。");
   if(op is "stamHold" or "stamRelease"){
     Key("限制名",n.Key,v=>n.Key=v);
     Note("只影响持有者在场期间的体力自然恢复，直接回复仍可生效。同名限制重复施加会刷新，解除时按名称匹配。");
   }
   if(op=="nightLimit")Note("0 表示没有上限，降低上限时截断已有点数，不触发消耗。");
   if(op=="nightBegin")Note("进入加持并初始化夜魂值，按当前上限截断。不会触发获得事件。");
   if(op is "nightGive" or "nightSpend")Note("按实际增减量触发对应事件。夜魂值降至 0 后，可用分支决定何时退出加持。");
   if(op=="nightEnd")Note("只结束加持。需要清零时另接「清空夜魂值」。");
   if(op=="nightClear")Note("清空夜魂值，保留加持状态，不触发消耗事件。");
   if(op=="swapWait")Note("默认只延长换人等待。启用覆盖后可缩短等待，传入 0 会清除换人冷却。");
   if(op=="resizeAction")Note("在本次普通动作开始后的回调中，按起手时刻重设动作总帧与排队帧。已经切换或结束的动作不受影响。主动作轨与持续重击由各自时钟控制。");
   if(op=="bountifulCore")Note("普通草原核原位转为丰穰之核。保留归属、位置和场上名额。到期或超出上限时迸发，不能触发烈绽放或超绽放。");
   if(op=="convertCore")Note("可转换普通草原核与丰穰之核。保留原位置和场上名额，创建的核到期与被替换时均不迸发。选取对象可读取本角色转化的草原核。");
   if(op=="convertVortex")Note("将集合中仍在场的星辉风旋转化为流荡风旋，保留原有层数、引爆位置和剩余帧。已转化或已退场的对象会被跳过。");
   if(op=="radianceTime")Note("效果持续期间，全队下次进入或刷新辉映·星扩散时增加指定帧数。不同来源取最高值，额外帧数填 0 时移除此节点的加成。");
   if(op=="takeShard")Note("让当前场上角色逐个拾取集合中已可拾取的晶片。拾取成功后生成结晶护盾并触发拾取事件。可先用「筛选集合」控制范围和上限。");
   if(op=="takeCore")Note("移除集合中仍在场的普通草原核、丰穰之核或已转化草原核，不引爆。需要计算数量时，请在移除前用「集合统计」读取并保存。");
   if(op=="setCoreLife")Note("更改普通草原核与丰穰之核的剩余时间。设为 1 时在下一次更新时间到期，期间仍可被转化。");
   if(op=="detonateCore")Note("引爆集合中仍在场的普通草原核与丰穰之核。伤害使用该核生成时的归属角色。");
   if(op=="dewRate"){
     Key("效率键",n.Key,v=>n.Key=v);
     Note("同名刷新。草露生成时逐帧读取效率加成，小数 0.25 表示加快 25%。持续帧为 0 时常驻，接入条件可暂时归零。");
   }
   if(op=="consumeDew")Note("从全队共享资源中扣除，优先使用草露，再使用山月草露。数量不足时只扣除现有数量。");
   if(op is "addDew" or "addMoonDew" or "setMoonDew")Note("每种全队至多持有 3 枚。山月草露的过期时间由创建者通过定时器与设置节点控制。");
   if(op=="spendStamina")Note("按输入点数扣除队伍体力，体力不足时跳过。可读取「战斗数据」中的消耗系数，乘上基础点数后接入。默认计作重击，持续消耗优先于冲刺。");
   if(op=="stamina")Note("直接恢复队伍共用体力，至多恢复至体力上限。不重置上一次体力消耗时间。");
   if(op=="debt")Note("正值赋予生命之契，负值清除。单位为生命值，按对象各自的上限结算。在「生命之契变化后」中，实际值为现值减原值。");
   if(op=="revive")Note("只对生命值为零或无法战斗的角色生效。输入复苏后的生命值，0 不生效。复苏不触发治疗，不会解除其他来源的登场限制。");
   if(op is "healScaled" or "healPercent")Note("不连接「治疗加成」时读取施放者的当前面板。连线时只取输入的比例，如 0.15 表示 15%。受治疗加成由目标另外计算。");
   if(op=="drain")Note("按绝对值扣除，不超过当前生命。触发「损耗生命值」，不会触发「受到攻击」。");
   if(op=="useCD")Note("数值为冷却帧数。持有者次数不足时跳过。完全用节点管理时请将角色入口默认冷却设为 0。");
   if(op is "stat" or "attack")Choice("属性",Blueprint.Stats,Blueprint.Stats.Select(StatName).ToArray(),n.Stat,v=>n.Stat=v);
   if(op is "healScaled" or "healPercent")Note("计入施放者的治疗加成与目标的受治疗加成。"+(op=="healPercent"?"0.02 表示各目标生命值上限的 2%。":"数值为基础治疗量。"));
   if(op=="extend")Note("只为当前有效的状态追加持续帧，原有卡肉规则保持不变。");
   if(op=="boostShield"){Key("护盾名",n.Key,v=>n.Key=v);Note("为自身生成的每面同名护盾增加吸收量。保留已承受的伤害和原到期帧，不再触发获得护盾事件。数值小于等于零、护盾已破碎或到期时跳过。");}
   if(op=="setShieldLife"){Key("护盾名",n.Key,v=>n.Key=v);Note("从当前帧重新计算自身生成的存续同名护盾的剩余帧。保留当前吸收量、计时方式和随动作结束设置。已破碎或已到期的盾不会恢复。");}
   if(op=="dismissShield"){Key("护盾名",n.Key,v=>n.Key=v);Note("解除当前角色或本件装备生成的全部同名护盾。已到期或没有同名护盾时跳过。");}
   if(op=="shield")Note("不接「接收集合」时，开启「跟随前台」会生成一面随换人转移的护盾。接收集合有连线时，按集合内的角色分别施加。无元素沿用旧盾的吸收规则。");
   if(op=="drain")Note("固定物理受击会先扣除护盾并触发受击事件，数值为护盾吸收前的伤害。关闭时仅损耗生命值。");
   if(op is "heal" or "healScaled" or "healPercent")Note("豁免治疗转契时，本次治疗仍会优先清偿已有的生命之契。");
   if(op is "shield" or "heal" or "healScaled" or "healPercent" or "energy" or "touch" or "drain")Key("日志来源",n.Key,v=>n.Key=v);
   if(op is "cancelTask" or "particle" or "status" or "extend")Key(op=="particle"?"产球冷却名":op=="cancelTask"?"任务键":"状态名",n.Key,v=>n.Key=v);
   if(op=="talent"){
     Choice("目标",ActorOps.TalentKeys,ActorOps.TalentNames,n.Key,v=>n.Key=v);
     if(n.Key.StartsWith("team."))Note("全队常驻提升 0 至 4 级。同类全队效果取最高值，可与角色命之座叠加。");
   }
   if(op=="extraHitChance")Note("修改全场下一次及后续对应反应额外命中的概率，0.33 表示 33%。设为 0 恢复默认。月感电和月结晶分别记录。");
   if(op=="stellarRule"){
     Choice("星反应参数",ActorOps.StarKeys,ActorOps.StarLabels,n.Key,v=>n.Key=v);
     Note("写入队伍星反应参数，与已有值取最大值。脉冲层数为整数，旋涡开关填 0 或 1，倍率增量 0.1 表示提高 10%。");
   }
   if(op=="polestar")Note("以当前场上角色为中心。刷新时保留脉冲进度和待结算层数。启用「跟随前台」后中心逐帧移动。");
   if(op=="flag"&&n.Key=="manualPolestar")Note("全队星超导仍会触发反应事件，改由「创建或刷新极星辉域」决定领域的生成时机。需另行启用星超导。");
   if(op=="flag"){
     bool named=ActorOps.NamedTrait(n.Key);
     Choice("特性",[..ActorOps.Features,ActorOps.TraitPrefix],[..ActorOps.FeatureLabels,"自定义队伍特性"],named?ActorOps.TraitPrefix:n.Key,
       v=>n.Key=v==ActorOps.TraitPrefix?v+"队伍特性":v);
     if(named){
       Key("特性名",n.Key[ActorOps.TraitPrefix.Length..],v=>n.Key=ActorOps.TraitPrefix+v);
       Note("在角色初始化时声明，其他角色可用「对象属性」和「统计集合」按同名特性读取。特性随角色保留，临时效果请用队员标记。");
     }
   }
   if(op is "reduce" or "extendCD" or "reset" or "useCD")Choice("目标",["skill","burst","special_skill"],["元素战技","元素爆发","独立战技"],n.Key,v=>n.Key=v);
   if(op=="phase")Choice("阶段",["first","second"],["阶段一","阶段二"],n.Key,v=>n.Key=v);
   if(op=="jumpAssist"){
     Key("来源名",n.Key,v=>n.Key=v);
     Note("允许队员在跳跃后接高空或低空下落攻击。持续帧 0 结束本来源，其他来源独立计时。读取对象属性「可强化跳跃」判断是否仍可使用。");
   }
   if(op=="memberMark"){
     Key("标记名",n.Key,v=>n.Key=v);
     Note("对选中的每位队员独立计时。同一施加者可跨技能刷新或读取，来自不同角色和装备的标记互不覆盖。持续帧 0 清除此来源的同名标记。");
   }
   if(op=="status")Note("持续帧设为 0 时立即移除。角色状态沿用原生判定，到期帧的剩余帧为 0，仍可能判为有效。是否生效请读「拥有状态」。");
   if(op=="particle")Note("无元素微粒仍按各队员充能效率与前后台结算。飞行帧 0 沿用角色的微粒飞行帧数。相同名称共享产球冷却。");
   if(op is "stat" or "attack" or "react" or "base" or "elevation" or "healBonus")Note("数值在结算时读取。比例使用小数，如 0.2 为 20%。持续帧 0 表示常驻。");
 }
}
