namespace Rotation;

// These descriptors drive Shift+A, the canvas, inspector, MCP, compiler and
// handbook. The ports carry definitions. Only a watch starts an event chain.
static partial class EnemyActions {
 internal const int MaxActors=6;
 internal const string Overlay="enemyOverlay", Actor="enemyActor", Patrol="enemyPatrol",
  Move="enemyMoveDef", Follow="enemyFollow", Schedule="enemySchedule", Tempo="enemyTempo", Geometry="enemyGeometry",
  Impact="enemyImpact", HitPower="enemyHitPower", Hazard="enemyHazard", Watch="enemyWatch", Sense="enemySense";
 internal static readonly Dictionary<string,EnemyGraph.Part> Parts=new(){
  [Overlay]=new("独立行动方案","","只覆盖当前对手的行动。保留原生命、护盾、阶段和抗性。与「敌人定义」「遭遇主目标」三选一。"),
  [Patrol]=new("感知与移动","","距离按双方中心计算，单位米。近于下限时后退，远于上限时接近。速度为 0 时原地转向。警戒外返回出生点，活动半径为 0 时不限。自主行为下，诱敌距离内可转向冰莲等诱敌物。0 表示不响应。"),
  [Actor]=new("行动主体","",$"把主体接到每个候选招式。指定成员优先于编号。一张图最多有 {MaxActors} 个行动主体，编号从 1 开始，0 用于未指定的首领。倒地可留下一块独立的危险区域。"),
  [Move]=new("候选招式","","名称会出现在战斗日志。连上主体和各项定义。选招条件在决策时重新采样，留场区域仅供圆形与锁定落点。"),
  [Follow]=new("招式衔接","","把前一招的「招式」接进来，再接到下一招的「衔接」。仅在自主行为中生效。多段按整招汇总，打断优先。被规避要求没有一段命中。有效帧从收招或中断当帧开始，0 表示直到下次出招。"),
  [Schedule]=new("选招规则","","自主模式按感知距离、起手距离、优先级和冷却选招。同级轮转。固定轴按登场首帧与重复帧排程，0 表示只放一次。形态、血线和条件两种模式都生效。"),
  [Tempo]=new("出招时间","","从本次起手计帧。「锁定前换目标」允许起手后转向新诱敌物或在其消失后转回前台。关闭时起手选定，每段重瞄单独生效。锁定帧后不再追踪，前摇结束开始判定。段间隔按两次出伤的开始帧计算，不能短于有效帧。开启首段命中才追击后，首段被规避或落空将直接收招。护盾吸收仍计为命中。"),
  [Geometry]=new("攻击形状","","距离为半径或前向长度。宽度用于直线、突进、弹道、扫射或环带。角度用于扇形和扫射。前后偏移沿锁定方向计米。突进时才可触发成员碰撞。「跃至落点」限锁定落点形状，自主模式下敌人在判定时移至先前锁定的位置，固定行动轴保留原地判定。"),
  [Impact]=new("敌方伤害","","按战斗环境中的敌方攻击基数乘以倍率，进入防御、抗性、护盾与受击结算。附着量用元素量单位，0 为无附着。启用受击反应后按角色身上的附着结算。间隔按同一敌人的招式与受击队员分开计时。剧变基数为 0 时按等级估算，冻结为 0 时使用 60 帧。首段命中按攻击基数施加生命之契，无视护盾，每隔指定帧流失生命直到清契。有契时倍率按命中前状态计算。三项设为 0 关闭，仅对直接攻击生效。"),
  [HitPower]=new("指定段倍率","","将敌方伤害接入，只覆盖某一段直接攻击的倍率。段号从 1 开始。可串联多个不同段号，未指定的段沿用原倍率。按 M 旁路后保留上游伤害。区域和退场脉冲请直接连接敌方伤害。"),
  [Hazard]=new("持续危险区域","","圆形区域留在原落点。招式命中与否都能生成，首次脉冲在一个间隔后。倒地残留从击破帧立即结算第一跳。不会跟随新目标。"),
  [Sense]=new("读取交战状态","","连接比较节点作为选招条件，或在招式事件里读取。最近一次命中包含护盾吸收和仅判定，实际扣血单独读取。队伍位置从 1 开始。「受诱敌影响」以 1 表示瞄准诱敌物。「索敌距离」跟随所选对象，「与前台距离」始终使用前台的位置。"),
  [Watch]=new("敌人招式事件","","接入招式引用只监听这一招。留空监听该对象全部招式。每段分别记录命中、规避或落空，可驱动计数、转阶段或遭遇交互。")
 };
 internal static readonly string[] Outcomes=["any","hit","evade","miss","cancel","lost","absorbed"],
  OutcomeLabels=["正常收招","至少一段命中","被规避且未命中","全部落空","被打断","造成生命损失","被护盾吸收"];
 internal static string FollowLabel(J a,J m){
  string previous=m["after"].Str();
  if(string.IsNullOrEmpty(previous))return "";
  var prior=a["moves"].AsArray().FirstOrDefault(x=>x["node"].Str()==previous);
  int i=Array.IndexOf(Outcomes,m["followOn"].Str());
  int frames=m["followWindow"].I();
  return "接「"+(prior?["name"].Str()??previous)+"」"+OutcomeLabels[Math.Max(0,i)]+(frames>0?$"　{frames} 帧内":"");
 }
 internal static readonly string[] ShapeNames=["扇形","自身圆形","锁定落点","前向矩形","直线弹道","突进","转向扫射","扩散环"];
 internal static string ShapeName(string key){
  int i=Array.IndexOf(Shapes,key);return i<0?"范围":ShapeNames[i];
 }
 internal static readonly string[] Shapes=["fan","circle","site","box","shot","charge","sweep","ring"],
  Elements=["physical","pyro","hydro","electro","cryo","dendro","anemo","geo"],
  Gates=["any","normal","mechanism","shield","clear","weak"],
  Events=["moveStart","moveLock","moveHit","moveMiss","moveEvade","moveCancel","moveEnd"];
 internal static readonly string[] EventLabels=["起手时","锁定时","命中时","落空时","规避时","被中断时","收招完成时"];
 internal static readonly Dictionary<string,string> Readouts=new(){
  ["distance"]="与前台距离",["homeDistance"]="离出生点距离",["facingError"]="朝向偏差 °",
  ["enemyX"]="自身 X",["enemyY"]="自身 Y",["targetX"]="前台 X",["targetY"]="前台 Y",
  ["targetSlot"]="前台队伍位置",["targetHP"]="前台生命值",["targetMaxHP"]="前台生命上限",
  ["hp"]="自身生命值",["maxHP"]="自身生命上限",["shield"]="护盾或机制量",["stage"]="形态编号",["frame"]="当前帧",
  ["moveAge"]="出招已过帧",["movePart"]="当前段数",["moveLost"]="上段实际扣血",["moveAbsorbed"]="上段护盾吸收",
  ["moveConnected"]="上段命中",["moveDodged"]="上段被规避",["moveMissed"]="上段落空",
  ["moveAura"]="上段入射元素量 U",["moveICD"]="上段附着冷却帧",["moveReacted"]="上段触发反应",
  ["moveAmplify"]="上段反应倍率",["moveExtra"]="上段反应追加伤害",["moveFreeze"]="上段冻结帧数",
  ["taunted"]="受诱敌影响",["focusDistance"]="索敌距离"
 };
 internal static string AuraLabel(J m){
  if(m?["aura"].D() is not >0)return "";
  string label=m["element"].Str()=="physical"?"机制转为可附着元素后附着":"附着";
  return $"　·　{label} {m["aura"]} U"+(m["reactive"].Yes()?"　受击反应":"")+(m["auraICD"].I()>0?$"　间隔 {m["auraICD"]} 帧":"");
 }
 internal static string HuntLabel(J m){
  string note=m["confirmFirst"].Yes()?"　·　首段命中才追击":"";
  if(m["leap"].Yes())note+="　·　自主模式跃至落点";
  if(m["when"] is {} test&&test["op"].Str()=="gt"&&test["a"]?["op"].Str()=="facingError"&&test["b"]?["op"].Str()=="literal")
   note+=$"　·　朝向偏差大于 {test["b"]["value"]}°";
  if(m["partPowers"] is Arr items)
   note+="　·　"+string.Join("　",items.Select(i=>$"第 {i["part"]} 段 × {i["power"]}"));
  if(m["debtPct"].D()>0)note+=$"　·　生命之契 {m["debtPct"]}%";
  if(m["bleedFrames"].I()>0)note+=$"　·　每 {m["bleedFrames"]} 帧流失";
  if(m["debtMulti"].D()>0)note+=$"　·　有契 × {m["debtMulti"]}";
  return note;
 }
 internal static string ContactLabel(J a){
  string s=ElementLabel(a);
  if(a?["hitPower"]!=null)s+=(s==""?"":"　")+$"本段 × {a["hitPower"]}";
  if(a==null||a["debtBefore"].D()==0&&a["debtAfter"].D()==0)return s;
  string debt=$"生命之契 {a["debtBefore"].D():0.#} → {a["debtAfter"].D():0.#}";
  if(a["debtMultiplier"].D()>0)debt+=$"　有契 × {a["debtMultiplier"]}";
  return s==""?debt:s+"　"+debt;
 }
 static string ElementLabel(J a){
  if(a?["contact"] is not {} x)return "";
  if(x["cooldown"].I()>0)return $"未附着　冷却剩余 {x["cooldown"]} 帧";
  string eventName=x["name"].Str();
  if(eventName=="")return x["applied"].D()>0?$"附着后 {x["applied"].D():0.###} U":"";
  if(x["amplify"].D()>0)eventName+=$" × {x["amplify"]}";
  if(x["frozen"].I()>0)eventName+=$"　受控 {x["frozen"]} 帧";
  if(x["extra"].D()>0)eventName+=$"　剧变伤害 {x["extra"].D():N0}";
  return eventName;
 }
 internal static bool Has(string type)=>type!=null&&Parts.ContainsKey(type);
 internal static string Color(string t)=>t switch{
  Actor or Overlay or Patrol=>"#63D3BD",Sense=>"#79BBEE",Watch or Tempo=>"#E9BC69",
  Impact or HitPower or Hazard=>"#F09B77",Move=>"#BEA1F7",Follow=>"#DB9ED6",_=>"#80B2E7"};
 internal static (PortDef[],PortDef[]) Ports(string t)=>t switch{
  Overlay=>([],[]),
  Patrol=>([],[new("patrol","移动",PortType.EnemyPatrol)]),
  Actor=>([new("member","遭遇成员",PortType.ObjectRef),new("patrol","移动",PortType.EnemyPatrol,true),
           new("defeat","击破残留",PortType.EnemyHazard)],[new("actor","主体",PortType.EnemyActor)]),
  Schedule=>([],[new("schedule","规则",PortType.EnemySchedule)]),
  Tempo=>([],[new("tempo","时间",PortType.EnemyTempo)]),
  Geometry=>([],[new("geometry","形状",PortType.EnemyGeometry)]),
  Impact=>([],[new("impact","伤害",PortType.EnemyImpact)]),
  HitPower=>([new("impact","原伤害",PortType.EnemyImpact,true)],[new("impact","伤害",PortType.EnemyImpact)]),
  Hazard=>([new("impact","伤害",PortType.EnemyImpact,true)],[new("field","区域",PortType.EnemyHazard)]),
  Move=>([new("actor","主体",PortType.EnemyActor,true),new("schedule","选招",PortType.EnemySchedule,true),
          new("when","选招条件",PortType.Boolean),new("tempo","时间",PortType.EnemyTempo,true),
          new("geometry","形状",PortType.EnemyGeometry,true),new("impact","伤害",PortType.EnemyImpact,true),
          new("field","留场区域",PortType.EnemyHazard),new("after","衔接",PortType.EnemyFollow)],[new("move","招式",PortType.EnemyMove)]),
  Follow=>([new("move","前置招式",PortType.EnemyMove,true)],[new("follow","衔接",PortType.EnemyFollow)]),
  Watch=>([new("move","筛选招式",PortType.EnemyMove)],[new("then","触发",PortType.Exec)]),
  Sense=>([],Readouts.Select(p=>new PortDef(p.Key,p.Value,p.Key is "moveConnected" or "moveDodged" or "moveMissed" or "moveReacted"?PortType.Boolean:PortType.Number)).ToArray()),
  _=>([],[])
 };
 internal static List<ParameterField> Fields(BlueprintNode n){
  List<ParameterField> list=[];
  void Add(string id,string label,double initial,double min,double max,bool integer=false,string[] labels=null,string[] keys=null,bool flag=false)
    =>list.Add(new(id,label,()=>n.Overrides?.GetValueOrDefault(id,initial)??initial,v=>(n.Overrides??=[])[id]=v,
      min,max,integer,labels,flag,keys));
  void Flag(string key,string label,bool initial=false)=>Add(key,label,initial?1:0,0,1,true,["关闭","开启"],null,true);
  void Menu(string key,string label,string[] labels,string[] keys)=>Add(key,label,0,0,keys.Length-1,true,labels,keys);
  void Frame(string key,string label,int initial,int min=0,int max=10800)=>Add(key,label,initial,min,max,true);
  switch(n.Type){
   case Actor:
    Add("slot","成员编号",0,0,MaxActors,true);
    Frame("delay","登场准备帧",24);Flag("stopOnBreak","机制解除停手",true);
    Add("restStage","停手形态",0,0,9999,true);Frame("interrupt","交互打断帧",0,0,3600);break;
   case Patrol:
    Add("speed","移动速度 m/s",3,0,60);Add("turn","转速 °/s",360,1,3600);
    Add("near","保持距离下限",0,0,200);Add("far","保持距离上限",2.5,0,200);
    Add("sight","警戒距离",30,.1,400);Add("leash","活动半径",24,0,400);
    Add("tauntRange","诱敌距离",0,0,100);break;
   case Schedule:
    Add("min","起手最短距离",0,0,400);Add("max","起手最远距离",4,.01,400);
    Add("priority","优先级",0,0,9999,true);Frame("cooldown","冷却帧",180);
    Add("stage","限定形态",0,0,9999,true);Add("hpBelow","生命低于 %",0,0,100);
    Menu("gate","机制条件",["全部","常态","机制中","有盾或计量","无盾或归零","虚弱"],Gates);
    Flag("home","先回出生点");
    Frame("first","固定轴首帧",24);Frame("every","固定轴周期帧",240);break;
   case Tempo:
    Frame("windup","前摇帧",48,0,3600);Frame("lock","锁定帧",28,0,3600);
    Frame("active","有效帧",5,1,3600);Add("hits","段数",1,1,60,true);
    Frame("gap","段间隔帧",0,0,3600);Flag("reaim","每段重瞄");Flag("retarget","锁定前换目标");Frame("recovery","收招帧",54);
    Flag("confirmFirst","首段命中才追击");break;
   case Geometry:
    Menu("shape","形状",ShapeNames,Shapes);
    Add("reach","距离 / 半径",4,.01,400);Add("width","宽度 / 环厚",2,0,200);
    Add("angle","张角 °",120,0,360);Add("offset","前后偏移",0,-100,100);
    Flag("ram","成员碰撞");Flag("leap","跃至落点");break;
   case HitPower:
    Add("part","段号",2,1,60,true);Add("power","本段倍率",1,0,100);break;
   case Impact:
    Menu("element","伤害元素",["物理","火","水","雷","冰","草","风","岩"],Elements);
    Add("power","伤害倍率",1,0,100);Add("poise","削韧",22,0,1000);
    Add("aura","附着量 U",0,0,4);Flag("undodgeable","无视规避");
    Flag("reactive","受击反应");Frame("auraICD","附着间隔帧",0);Add("reactionBase","剧变基数",0,0,999999);
    Frame("freezeFrames","冻结帧数",0,0,600);
    Add("debtPct","生命之契 %",0,0,1000);Frame("bleedFrames","流失间隔帧",0,0,3600);
    Add("debtMulti","有契时倍率",0,0,100);break;
   case Hazard:
    Add("radius","半径",3,.01,400);Frame("interval","间隔帧",60,1,3600);Add("count","脉冲次数",4,1,120,true);break;
   case Follow:Menu("followOn","前招结果",OutcomeLabels,Outcomes);Frame("followWindow","有效帧",0);break;
   case Watch:Menu("on","触发时机",EventLabels,Events);break;
  }
  return list;
 }
}
