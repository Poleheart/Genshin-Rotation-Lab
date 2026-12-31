namespace Rotation;

// Editable declarations, subject references and operations. These nodes
// compile to the enemy interpreter. No named preset has a custom runtime.
static partial class SceneGraph {
 internal static readonly string[] ReachIds=["normal","charged","plunge","skill","burst","ranged","other"];
 internal static readonly string[] ReachNames=["普通攻击","重击","下落攻击","元素战技","元素爆发","远程穿刺","其他攻击"];
 internal static readonly double[] ReachDefaults=[1.5,1.8,1.5,3.5,4,6,2];
 internal static readonly string[] Elements=["pyro","hydro","cryo","electro","dendro","anemo","geo"];
 internal static readonly string[] ElementNames=["火","水","冰","雷","草","风","岩"];
 internal const string ResistancePrefix="baseRes_";
 internal static readonly string[] ResistanceIds=[..Elements,"physical"];
 internal static readonly string[] BaseElements=["hydro","pyro","cryo","electro","dendro"];
 internal static readonly string[] Interactions=["","cut","ram","use"];
 internal static readonly string[] Ways=["仅分组","切断连线","引导碰撞","局部打断"];
 static readonly string[] Roles=["敌人","首领","机关","援军","部件","弱点","木桩"];
 static readonly Dictionary<string,string> Status=new(){
  ["hp"]="当前生命值",["maxHP"]="生命值上限",["shield"]="剩余护盾",["resist"]="抗性修正",["height"]="最低触达高度",
  ["generation"]="登场代次",["instance"]="本次实例",["index"]="对象槽位",["unitAge"]="登场帧数"};
 static readonly Dictionary<string,string> Counts=new(){
  ["count"]="成员总数",["live"]="在场数量",["broken"]="本轮击破数",["cleared"]="已破盾数"};
 static readonly Dictionary<string,string> Impact=new(){
  ["sourceSlot"]="本次对象槽位",["before"]="受击前生命值",["lost"]="实际扣血",["absorbed"]="护盾吸收",["applied"]="有效附着量",
  ["shaved"]="元素削盾量",["wasFrozen"]="此前冻结",["reacted"]="触发反应",["manual"]="人工指定"};
 static readonly Dictionary<string,string> Clock=new(){["frame"]="战斗帧",["wave"]="波次",["stage"]="阶段编号",["stageAge"]="阶段帧数"};
 internal static readonly Dictionary<string,EnemyGraph.Part> Parts=new(){
  ["sceneMain"]=new("遭遇主目标","","每场一个主目标，位于 1 号槽。可与「声明对象」「建立关系」组合。击破产球为可选演练规则，命中击破后 100 帧拾取无元素微粒。"),
  ["sceneUnit"]=new("声明对象","","每个对象单独保存生命、护盾和附着。预留对象须等到登场后才能命中。击破产球只计直接扣血击破，100 帧后拾取。"),
  ["sceneReach"]=new("攻击触达高度","","单位为米，按攻击分类设置。属于空间近似参数。没有节点时各类按 1.5 米计。"),
  ["sceneLink"]=new("建立关系","","用对象引用定义成员。每种交互对已开启的关系生效一次。选「仅分组」可用于批量设置或统计。"),
  ["scenePick"]=new("选取遭遇对象","","右栏按名称选取，按编号保存。单体引用与集合、关系分开。可从组内读取其他组声明的对象。"),
  ["sceneRelation"]=new("选取关系","","持有声明的关系引用，可选取成员或作为开启和关闭交互的对象。"),
  ["sceneThis"]=new("读取受击对象","","只在带对象上下文的入口中使用。若本击使目标退场，后续操作不能转到下一代。"),
  ["sceneAll"]=new("全体遭遇对象","","全体包括预留槽。普通操作略过未登场者，登场操作只处理未登场者。"),
  ["sceneOthers"]=new("除本对象外","","除本次事件所属对象外的所有对象。"),
  ["sceneRead"]=new("读取对象与护盾","","读取一名对象。共享盾返回持有者的同一份剩余量。抗性修正单位为百分点。"),
  ["sceneAura"]=new("读取对象附着","","返回本对象当前实际附着量，单位 U。盾量由「读取对象与护盾」另行读取。"),
  ["sceneCount"]=new("统计本轮击破","","区分击破、破盾和撤回。开始新一轮时清空击破记录。"),
  ["sceneReadLink"]=new("读取关系","","检查交互是否开启，以及已经成功交互的次数。"),
  ["sceneReadHit"]=new("读取本次命中","","本次对象槽位可用于任意带对象的事件。其余端口在受击或破盾执行链上读取。状态量 1 为是、0 为否，实际附着量已经过冷却。"),
  ["sceneReadClock"]=new("读取遭遇阶段","","公共时间不依赖一号目标是否存活。"),
  ["sceneStart"]=new("遭遇开始","begin","在第 0 帧执行一次，先于角色行动。"),
  ["sceneClock"]=new("遭遇定时到期","due","计时编号一致且同一对象时才触发。未接对象时使用公共计时。"),
  ["sceneHit"]=new("遭遇对象受击","impact","扣血、破盾后通知仍在场的实际目标。未接筛选时监听所有对象。"),
  ["sceneBreak"]=new("对象破盾时","wardBreak","仅接收当次真正归零的护盾。人工指定与实际命中互斥。"),
  ["sceneDown"]=new("对象被击破","down","成员归零或被击破时触发。超时撤回不触发。"),
  ["sceneArrive"]=new("对象重新登场","arrivalScene","在新实例就位后触发，包括首次启用预留位。"),
  ["sceneUse"]=new("关系交互成功","use","只在指定关系有效且成员仍在场时通知一次。"),
  ["sceneWave"]=new("开始新一轮","wave","增加波次并清除上一轮的击破记录。"),
  ["sceneStage"]=new("切换遭遇阶段","stage","以节点名称为阶段名，编号供条件节点比较。"),
  ["sceneTimer"]=new("启动遭遇定时","timer","同名同对象重新计时。对象离场自动取消。空对象为公共时钟。"),
  ["sceneCancel"]=new("取消遭遇定时","cancel","只取消相同计时编号和归属的定时。"),
  ["sceneOpen"]=new("开启关系交互","open","检查成员是否均在场并记录当前代次，已开启时不重复结算。"),
  ["sceneClose"]=new("关闭关系交互","close","使本次交互失效，不计入成功次数。"),
  ["sceneWard"]=new("设置元素盾","ward","按本击有效附着量乘消耗系数。装甲可透过伤害。冻结破坏使用同一实例的实际反应。"),
  ["sceneHPWard"]=new("设置吸收盾","ward","按伤害量抵扣，超出部分扣生命值。"),
  ["sceneShare"]=new("共享护盾","share","受保护者借用持盾者的同一份盾量。附着和反应仍发生在实际受击者。"),
  ["sceneClear"]=new("撤销对象护盾","clearWard","撤销护盾不会触发破盾。"),
  ["sceneAppear"]=new("指定对象登场","appear","在指定的空槽生成新实例。旧实例的计时、附着和锁定攻击不会转移。"),
  ["sceneRecall"]=new("撤回指定对象","recall","离场并取消该对象的定时。不会记作击破。"),
  ["sceneRetire"]=new("击破指定对象","retire","对仍在场的对象记录一次击破。不要用它代替人工交互输入。"),
  ["sceneResist"]=new("修改指定对象抗性","resist","设置额外全抗性，单位百分点。基础抗性与队伍减抗另算。"),
  ["sceneAttack"]=new("修改敌人攻击力","attackUp","只影响使用该敌人攻击力的伤害。"),
  ["sceneFloor"]=new("生命值下限","floor","限制后续扣血不会低于指定值。填 0 解除。"),
  ["sceneHarm"]=new("机制扣血","harmPct","按各目标生命上限百分比直接扣血，单列统计，不记作角色输出。"),
  ["sceneHeal"]=new("按上限恢复","healPct","按各自生命上限恢复，只作用于在场对象。")
 };
 internal static bool Entry(string type)=>type is "sceneStart" or "sceneClock" or "sceneHit" or "sceneBreak" or "sceneDown" or "sceneArrive" or "sceneUse";
 internal static bool Unit(string t)=>t is "sceneMain" or "sceneUnit";
 internal static bool Definition(string t)=>Unit(t)||t is "sceneReach" or "sceneLink";
 internal static bool Timer(string t)=>t is "sceneTimer" or "sceneCancel" or "sceneClock";
 internal static bool Link(string t)=>t is "sceneUse" or "sceneOpen" or "sceneClose" or "sceneReadLink";
 internal static bool IsReader(string t)=>Parts.TryGetValue(t,out var part)&&part.Op==""&&!Definition(t);
 internal static string Category(string t)=>Entry(t)?"事件":Definition(t)?"遭遇声明":IsReader(t)?"对象与读数":"遭遇操作";
 internal static string Accent(string t)=>Entry(t)?"#E5B75D":Definition(t)?"#64D6BB":IsReader(t)?"#74B5E9":"#C59DFA";
 internal static bool Optional(string t)=>Timer(t)||t is "sceneHit" or "sceneBreak" or "sceneDown" or "sceneArrive";
 internal static bool NoRef(string t)=>t is "sceneWave" or "sceneStage" or "sceneStart" or "enemySet" or "enemyAdd" or "enemyRequire";
 internal static (PortDef[],PortDef[]) Ports(string t){
  PortDef single=new("ref","对象",PortType.ObjectRef,true),link=new("ref","关系",PortType.SceneLink,true);
  PortDef subjects=new("ref",Entry(t)?"筛选对象":"作用对象",PortType.SceneSubject,!Optional(t));
  PortDef many=new("members","成员",PortType.ObjectSet);
  static PortDef[] Outs(Dictionary<string,string> fields)=>fields.Select(v=>new PortDef(v.Key,v.Value,PortType.Number)).ToArray();
  if(Unit(t)||t is "scenePick" or "sceneThis")return([],[single with{Required=false}]);
  if(t=="sceneReach")return([],[]);
  if(t=="sceneLink")return(Enumerable.Range(1,5).Select(i=>new PortDef("member"+i,"成员 "+i,PortType.ObjectRef,i==1)).ToArray(),[link with{Required=false},many]);
  if(t=="sceneRelation")return([],[link with{Required=false},many]);
  if(t is "sceneAll" or "sceneOthers")return([],[many]);
  if(t=="sceneRead")return([single],Outs(Status));
  if(t=="sceneAura")return([single],[new("aura","附着量",PortType.Number)]);
  if(t=="sceneCount")return([subjects],Outs(Counts));
  if(t=="sceneReadLink")return([link],[new("open","已开启",PortType.Number),new("uses","成功次数",PortType.Number)]);
  if(t=="sceneReadHit")return([],Outs(Impact));
  if(t=="sceneReadClock")return([],Outs(Clock));
  var ins=new List<PortDef>();var outs=new List<PortDef>{new("then",Entry(t)?"触发":"继续",PortType.Exec)};
  if(!Entry(t))ins.Add(new("in","执行",PortType.Exec));
  if(!NoRef(t))ins.Add(Link(t)?link:Timer(t)?single with{Label="计时对象",Required=false}:subjects);
  if(t=="sceneShare")ins.Add(single with{Id="owner",Label="持盾者"});
  if(Entry(t)&&t is not ("sceneStart" or "sceneUse"))outs.Add(single with{Id="subject",Label="本次对象",Required=false});
  return(ins.ToArray(),outs.ToArray());
 }
 internal static void Init(BlueprintNode n){
  if(Unit(n.Type)){n.Key="u_"+n.Id;n.Value=10000;n.OffsetY=3;}
  if(n.Type=="sceneLink")n.Key="r_"+n.Id;
  if(Timer(n.Type))n.Key="定时";
  if(n.Type=="sceneTimer")n.Value=60;
  if(n.Type=="sceneWard")n.Value=6;
  if(n.Type=="sceneHPWard")n.Value=10000;
  if(n.Type=="sceneStage"){n.Name="下一阶段";n.Value=2;}
  if(n.Type=="sceneAppear")n.Value=100;
  if(n.Type is "sceneHeal" or "sceneHarm")n.Value=20;
 }
 internal static List<ParameterField> Fields(BlueprintNode n){
  var a=new List<ParameterField>();
  void Num(string label,double min=0,double max=999999999,bool whole=false)=>a.Add(new("value",label,()=>n.Value,x=>n.Value=x,min,max,whole));
  void Field(string id,string label,double initial=0,double min=0,double max=100,string[] choices=null,bool flag=false,string[] keys=null)
   =>a.Add(new(id,label,()=>n.Overrides?.GetValueOrDefault(id,initial)??initial,v=>(n.Overrides??=[])[id]=v,min,choices==null?max:choices.Length-1,choices!=null,choices,flag,keys));
  if(Unit(n.Type)){
   Num("生命值上限",1);
   a.Add(new("x","横坐标",()=>n.OffsetX,v=>n.OffsetX=v,-100,100));
   a.Add(new("y","纵坐标",()=>n.OffsetY,v=>n.OffsetY=v,-100,100));
   Field("radius","碰撞半径",1,.1,10);Field("height","触达高度");Field("role","身份",n.Type=="sceneMain"?1:0,choices:Roles);
   if(n.Type=="sceneUnit")Field("reserve","预留槽",choices:["关","开"],flag:true);
   a.Add(new("defeatParticles","击破产球（无元素）",()=>n.Overrides?.GetValueOrDefault("defeatParticles")??0,
    v=>(n.Overrides??=[])["defeatParticles"]=v,0,100,true));
   // Keep older scenes sparse. An omitted element inherits the environment.
   for(int i=0;i<ResistanceIds.Length;i++){
    var key=ResistancePrefix+ResistanceIds[i];
    if(n.Overrides?.ContainsKey(key)==true)
     Field(key,(i<Elements.Length?ElementNames[i]:"物理")+"基础抗性 %",10,-200,500);
   }
  }
  switch(n.Type){
   case "sceneReach":
    for(int i=0;i<ReachIds.Length;i++)Field(ReachIds[i],ReachNames[i],ReachDefaults[i]);break;
   case "sceneLink":Field("mode","交互方式",choices:Ways,keys:Interactions);break;
   case "sceneWard":
    Num("初始盾量");Field("base","盾元素",choices:["水","火","冰","雷","草"],keys:BaseElements);
    Field("armor","装甲可透伤",choices:["关","开"],flag:true);Field("frozen","冻结后可击破",choices:["关","开"],flag:true);
    Field("stellar","星烁系数");
    double[] rates=[.5,0,1,.4,2,.5,.5];
    for(int i=0;i<Elements.Length;i++)Field(Elements[i],ElementNames[i]+"元素消耗",rates[i]);
    break;
   case "sceneAura":Field("auraEle","附着类型",choices:["水","火","冰","雷","草","冻结","激化"],keys:[..BaseElements,"frozen","quicken"]);break;
   case "sceneTimer":Num("延迟帧",1,3600000,true);break;
   case "sceneStage":Num("阶段编号",1,999999999,true);break;
   case "sceneHPWard":Num("吸收量");break;
   case "sceneResist":Num("抗性修正 %",-500,1000);break;
   case "sceneAttack":Num("攻击修正 %",-500,1000);break;
   case "sceneAppear":Num("生命值 %",.000001,100);break;
   case "sceneHeal" or "sceneHarm":Num("生命值 %",0,100);break;
   case "sceneFloor":Num("生命下限");break;
  }
  return a;
 }
}
