namespace Rotation;

sealed partial class BlueprintPane {
  // Organise only choices already allowed by the current canvas. The menu
  // never manufactures nodes which the wire filter or compiler excluded.
  static class NodeCategories {
    static readonly string[] order=[
      "输入与输出","节点组","事件","敌人阶段","对象与集合","修正","Buff","装备","技能","命中与伤害","时间与任务",
      "命中输入","属性","修正端口","数学","逻辑与比较","转换","采样与列表"
    ];
    internal static int Order(string name){
      var i=Array.IndexOf(order,name);return i<0?order.Length:i;
    }
    internal static (string Icon,string Color) Style(string category)=>category switch{
      "输入与输出"=>("⇄","#83BDF1"),"节点组"=>("◇","#70D4AE"),
      "敌人阶段"=>("◇","#E99775"),"事件"=>("ϟ","#F6C266"),"对象与集合"=>("◎","#70D5B4"),"修正"=>("◆","#FFBB72"),"Buff"=>("✧","#C69BF4"),
      "装备"=>("⬡","#E4B771"),"技能"=>("▷","#8BBDF6"),"命中与伤害"=>("⊕","#E89C78"),
      "时间与任务"=>("◷","#92D4E2"),"命中输入"=>("⇥","#86BDF1"),
      "属性"=>("◆","#E6BC6F"),"修正端口"=>("⊞","#72D9B8"),
      "数学"=>("∑","#8BD5BA"),"逻辑与比较"=>("≷","#ECA3BF"),
      "转换"=>("⇆","#71C7E1"),"采样与列表"=>("⋮","#B7A0EC"),_=>("·",Dim)
    };
    internal static string[] PathOf(string type,bool rule){
      if(EnemyGraph.Parts.ContainsKey(type))return [EnemyGraph.Category(type)];
      if(type is SocketInterfaces.Inputs or SocketInterfaces.Outputs)return ["输入与输出"];
      if(rule){
        var parts=type.Split('/',2);
        string op=parts[0];
        if(op=="input")return ["命中输入",parts[1] switch{
          "scaling" or "talent" or "baseBonus" or "flat" or "elementBonus" or "universalBonus" or "dmgBonus" or "elevation" or "group"=>"倍率与加成",
          "actorLevel" or "targetLevel" or "defAdj" or "ignoreDef" or "resistance" or "atk" or "hp" or "em" or "def"=>"面板与防御",
          "critRate" or "critDamage" or "weakPoint" or "roll" or "nativeCrit"=>"暴击",
          _=>"命中信息"
        }];
        if(op is "port" or "count" or "present")return ["修正端口",FormulaNames.Ops[op]];
        if(op=="attr")return ["属性"];
        if(op=="const")return ["输入与输出"];
        if(op=="call")return ["节点组"];
        if(op is "onePlus" or "minusOne" or "scalar" or "amount" or "factor" or "ratio")return ["转换"];
      }
      return type switch{
        "input" or "constant" or "output" or "capture"=>["输入与输出"],
        "skillGroup" or "formulaGroup"=>["节点组"],
        "bearing" or "orbitContact"=>["数学","空间与碰撞"],
        "add" or "sub" or "subtract" or "mul" or "multiply" or "div" or "divide" or "pow" or "sqrt" or "neg" or "negate" or "modulo"=>["数学","基础运算"],
        "abs" or "min" or "max" or "lerp" or "curve" or "clamp"=>["数学","范围与插值"],
        "round" or "floor" or "ceil"=>["数学","取整"],
        "lt" or "gt" or "le" or "ge" or "eq" or "ne"=>["逻辑与比较","比较"],
        "and" or "or" or "not" or "select"=>["逻辑与比较","逻辑与选择"],
        "menuValue" or "menuSelect"=>["逻辑与比较","菜单"],
        "asAmount" or "asFactor" or "asPercent" or "toNumber"=>["转换"],
        "listen" or "publish" or "startListener" or "stopListener" or "event" or "eventData" or "eventTag" or "eventElement" or "eventKey"=>["事件"],
        "skillSwap" or "skillGate" or "skillOpenGate" or "skillGateRead"=>["对象与集合","换人与上场资格"],
        "skillCycle" or "skillStopCycle" or "skillCycleRead"=>["时间与任务","周期"],
        _ when ClockNodes.Boundary(type)=>["节点组","接口"],
        "fieldModifier" or "bindFieldModifier"=>["修正","领域"],
        "buffEffect" or "ruleEffect" or "skillFieldGrant" or "skillStat" or "skillAttackMod" or "skillReact" or "skillHealBonus"=>["修正","旧图兼容"],
        _ when ObjectNodes.Titles.ContainsKey(type)||ClockNodes.Titles.ContainsKey(type)||type is "summonGroup" or "fieldGroup"=>["对象与集合","召唤物与领域"],
        "sampleFacing" or "readScan" or "gateSet" or "recordHit"=>["对象与集合","瞄准与命中"],
        "skillRange" or "objects" or "filterSet" or "combineSet" or "snapshotSet" or "sampleObject" or "property" or "summarize" or "forObjects" or "containsObject"=>["对象与集合"],
        "draw" or "sampleId" or "values"=>["采样与列表"],
        "constructMod" or "bindMod"=>["修正","定义与绑定"],
        "readMod" or "writeMod" or "revokeMod"=>["修正","读取与控制"],
        "createBuff" or "grantCount" or "skillReleaseClaim"=>["Buff","创建与效果"],
        "buffQuery" or "readBuff" or "writeBuff" or "refreshBuff" or "extendBuff" or "removeBuff"=>["Buff","实例与期限"],
        "exposeBuff" or "sharedRead" or "sharedWrite"=>["Buff","跨修改器"],
        "stackGroup" or "addStack" or "resetStacks" or "stackCount"=>["装备","叠层"],
        "condition" or "equipBranch" or "refine" or "pieces"=>["装备","条件与读取"],
        "statMod" or "mount" or "unmount" or "mounted"=>["装备","属性修正"],
        "frame" or "timer" or "pending" or "cancelTask" or "skillDelay" or "skillPeriod" or "skillClock" or "skillParam" or "skillTimeline" or "skillDropTask"=>["时间与任务"],
        "skillJumpAssist" or "skillSetNormal" or "skillActionLock" or "skillActionLabel" or "skillResizeAction" or "skillEntry" or "skillPhase" or "skillWindow" or "skillMotion" or "skillTransition" or "skillState" or "skillCancel" or "skillRelease" or "skillEnd"=>["技能","入口与动作"],
        "skillVar" or "skillAdd" or "skillSet" or "varGet" or "skillRead" or "skillReadout" or "skillWrite"=>["技能","变量与数据"],
        "skillRepeat" or "skillIf" or "skillBranch" or "skillSequence" or "skillDecide" or "skillTest" or "skillHeld"=>["技能","执行与条件"],
        "talent" or "consPick" or "activePick" or "skillTalent" or "skillCons" or "skillActive"=>["技能","角色与天赋"],
        "skillSurvive" or "skillMitigate" or "skillControlGuard" or "skillShield" or "skillBoostShield" or "skillDismissShield" or "skillSetShieldLife"=>["技能","保护与控制"],
        "skillConsume" or "skillCap" or "skillPowerRules" or "skillUseCD" or "skillSwapWait" or "skillReduce" or "skillExtendCD" or "skillResetCD"=>["技能","资源与冷却"],
        "skillExtend"=>["技能","状态"],
        "skillHarmony"=>["技能","月曜反应"],
        "skillTakeShard"=>["技能","结晶晶片"],
        "skillConvertVortex" or "skillRadianceTime"=>["命中与伤害","附着与反应"],
        "skillBountifulCore" or "skillConvertCore" or "skillTakeCore" or "skillDetonateCore" or "skillSetCoreLife"=>["技能","草原核"],
        "skillNightPulse" or "skillNightLimit" or "skillNightBegin" or "skillNightGive" or "skillNightSpend" or "skillNightClear" or "skillNightEnd"=>["技能","夜魂"],
        "skillAddDew" or "skillAddMoonDew" or "skillSetMoonDew" or "skillConsumeDew" or "skillDewRate"=>["技能","草露"],
        "skillStamHold" or "skillStamRelease" or "skillSpendStamina" or "skillStamina" or "skillRevive" or "skillParticle" or "skillHealScaled" or "skillHealPercent" or "skillHeal" or "skillEnergy" or "skillDebt" or "skillHealToDebt" or "skillEndHealToDebt" or "skillRestrictHeal" or "skillDrain"=>["技能","生命与能量"],
        "skillCenter" or "skillSort" or "skillLimit" or "skillRotate"=>["命中与伤害","判定与选取"],
        "skillReaction" or "skillICD"=>["命中与伤害","附着与反应"],
        _ when StrikeNodes.Reader(type)=>["命中与伤害","读取与计数"],
        "skillCounterRead" or "skillCounterWrite"=>["命中与伤害","读取与计数"],
        _ when StrikeNodes.Titles.ContainsKey(type)=>["命中与伤害","攻击设置"],
        "skillAfterHit" or "skillHit" or "skillLaunch" or "skillProbe" or "skillDamage" or "skillSubmit" or "skillCount" or "skillFollow"=>["命中与伤害","攻击与命中"],
        "skillTouch" or "skillInfuse" or "skillAura" or "skillSelfAura" or "skillSelfSwirl" or "skillSelfReact" or "skillExtraHitChance" or "skillStarRule" or "skillPolestar" or "skillEnable"=>["命中与伤害","附着与反应"],
        "skillHitFlat" or "skillHitRate" or "skillHitIgnore" or "skillHitTaken" or "skillHitStat" or "skillMemberMark" or "skillStatus" or "skillBaseBonus" or "skillElevation"=>["命中与伤害","属性与加成"],
        "skillResist" or "skillDefense" or "skillEnemyAtk" or "skillRevoke" or "skillMarkEnemy" or "skillPetrify" or "skillEnemyCount"=>["命中与伤害","敌人修正"],
        _=>["其他"]
      };
    }
  }
}
