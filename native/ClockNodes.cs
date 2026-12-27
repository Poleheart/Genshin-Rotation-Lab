namespace Rotation;

// Timers, object lifetimes, and field membership have separate identities.
// These are ordinary nodes, also used by the editable object group templates.
static class ClockNodes {
 internal static readonly Dictionary<string,string> Titles=new(){
  ["skillSwap"]="请求换人",["skillGate"]="限制上场",["skillOpenGate"]="解除上场限制",["skillGateRead"]="读取上场限制",
  ["skillCycle"]="创建周期",["skillStopCycle"]="停止周期",["skillCycleRead"]="读取周期",
  ["skillRelocate"]="移动召唤物",["skillConstruct"]="登记岩造物",["skillStorePanel"]="写入对象面板",["skillLoadPanel"]="读取对象面板",
  ["skillHost"]="登记召唤物",["skillOrder"]="指挥召唤物",["skillVitality"]="改变召唤物生命值",["skillBodyAura"]="设置召唤物附着",["skillZone"]="建立领域范围",["skillEachMember"]="逐个领域成员",
  ["skillSummonRead"]="读取召唤物",["skillFieldRead"]="读取领域",["skillReadRealm"]="读取独占境界",
  ["skillIdentity"]="读取对象身份",["skillSlotIn"]="组输入 · 对象槽",["skillSetIn"]="组输入 · 对象集合",
  ["modIn"]="组输入 · 修正定义",["modOut"]="组输出 · 修正定义",["skillAreaIn"]="组输入 · 空间范围",["skillSignalOut"]="组输出 · 执行",["skillSlotOut"]="组输出 · 对象槽"
 };
 internal static readonly Dictionary<string,string> ReadKinds=new(){
   ["skillSummonRead"]="summon",["skillFieldRead"]="field",["skillReadRealm"]="realm",["skillCycleRead"]="cycle",["skillIdentity"]="",["skillGateRead"]="gate"
 };
 internal static bool Host(string type)=>type is "skillGate" or "skillZone" or "skillHost" or "skillCycle";
 internal static bool Boundary(string type)=>StrikeNodes.ChannelType(type,out _)||type is "modIn" or "modOut" or "skillSlotIn" or "skillSetIn" or "skillAreaIn" or "skillSignalOut" or "skillSlotOut";
 internal static bool Output(string type)=>type?.StartsWith("strikeOut")==true||type is "modOut" or "skillSlotOut" or "skillSignalOut";
 internal static PortType ChannelType(string type)=>StrikeNodes.ChannelType(type,out var ch)?ch:type switch{
   "modIn" or "modOut"=>PortType.ModDefinition,"skillSignalOut"=>PortType.Exec,"skillSetIn"=>PortType.ObjectSet,"skillAreaIn"=>PortType.Area,_=>PortType.ObjectSlot
 };
 internal static string Socket(string type)=>type switch{
   "skillSignalOut"=>"in","skillSetIn"=>"objects","skillAreaIn"=>"area","skillSlotIn" or "skillSlotOut"=>"slot",_=>"value"
 };
 internal static string Channel(bool output,PortType t)=>t switch{
   PortType.ModDefinition=>output?"modOut":"modIn",PortType.ObjectSlot=>output?"skillSlotOut":"skillSlotIn",PortType.Area when !output=>"skillAreaIn",
   PortType.ObjectSet when !output=>"skillSetIn",PortType.Exec when output=>"skillSignalOut",_=>StrikeNodes.Channel(output,t)
 };
 internal static string Port(BlueprintNode n)=>"socket."+n.Id;
 internal static IEnumerable<PortDef> Channels(BlueprintNode n,bool output)=>n.Channels.Where(x=>Output(x.Type)==output)
    .Select(x=>new PortDef(Port(x),x.Name,ChannelType(x.Type),x.Type=="modIn"||x.Type=="skillSetIn"&&!SharedNodes.SetDefault(x)||StrikeNodes.ChannelType(x.Type,out _)));
 internal static void Init(BlueprintNode n){
   if(n.Type=="skillBodyAura"){n.Element="pyro";n.Value=1;n.Duration=60;n.Width=285;}
   if(n.Type=="skillConstruct"){n.Text="custom";n.Shared=true;n.Max=1;n.RefreshAll=false;n.Width=302;}
   if(n.Type=="skillSwap"){n.Delay=0;n.Max=0;n.Shared=false;n.Width=310;}
   if(Host(n.Type)){
     n.Duration=300;n.Delay=0;n.Num=30;n.Max=0;n.Width=292;n.Text="replace";
     if(n.Type=="skillZone")n.Area=new();
   }
 }
 internal static readonly Dictionary<string,string> Extra=new() {
  ["hp"]="当前生命值",["maxHP"]="生命值上限",["memory"]="计作忆灵",["touchElement"]="接触元素编号",["touchSource"]="接触来源队员编号",["touchUnits"]="接触元素量 U",["touchBloom"]="接触触发绽放",["touchBurning"]="接触触发燃烧",["touchQuicken"]="接触触发原激化",["payload"]="创建时存值",["objectClass"]="分类编号",["x"]="横坐标",["y"]="纵坐标",["distance"]="距场上角色",["depleted"]="生命值耗尽",
  ["interval"]="本次间隔帧",["limit"]="次数上限",["completed"]="达到次数上限",["actionEnd"]="随动作结束"
 };
 internal static bool Flag(string id)=>id is "touchBloom" or "touchBurning" or "touchQuicken" or "memory" or "depleted" or "alive" or "dismissed" or "replaced" or "expired" or "completed" or "lost" or "actionEnd";
 internal static PortDef Read(string field)=>new(field,Extra.GetValueOrDefault(field)??ObjectNodes.Fields[field],Flag(field)?PortType.Boolean:PortType.Number);
 internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
   var exec=new PortDef("in","执行",PortType.Exec);
   var then=new PortDef("then","继续",PortType.Exec);
   var slot=new PortDef("slot","对象槽",PortType.ObjectSlot,true);
   var duration=new PortDef("duration","持续帧",PortType.Number);
   var rerun=new PortDef("policy","重施方式",PortType.Number);
   var bind=new PortDef("ref","对象槽",PortType.ObjectSlot);
   var created=new PortDef("created","创建时",PortType.Exec);
   var end=new PortDef("end","结束时",PortType.Exec);
   var pulse=new PortDef("pulse","周期触发",PortType.Exec);
   if(n.Type=="modOut")return ([new("value","修正",PortType.ModDefinition,true)],[]);
   if(n.Type=="modIn")return ([],[new("value","修正",PortType.ModDefinition)]);
   if(Boundary(n.Type))return Output(n.Type)?([new(n.Type=="skillSignalOut"?"in":"slot",n.Type=="skillSignalOut"?"执行":"对象槽",ChannelType(n.Type),n.Type=="skillSlotOut")],[])
     :([],[new(n.Type=="skillSlotIn"?"slot":n.Type=="skillSetIn"?"objects":"area","传入",ChannelType(n.Type))]);
   if(ReadKinds.ContainsKey(n.Type)){
     string[] common=["alive","id","owner","born","elapsed","duration","remaining"];
     string[] stop=["expired","replaced","dismissed"];
     string[] fields=n.Type switch{
       "skillIdentity"=>["alive","kind","id","owner","born","elapsed","duration","remaining"],
       "skillCycleRead"=>[..common,"ticks","next","interval","limit",..stop,"completed","lost","actionEnd"],
       "skillGateRead"=>[..common,..stop,"lost"],
       "skillSummonRead"=>[..common,"hp","maxHP","memory","depleted",..stop,"touchElement","touchSource","touchUnits","touchBloom","touchBurning","touchQuicken","payload","x","y","distance","objectClass"],
       "skillFieldRead"=>[..common,"members","grants",..stop,"lost"],
       _=>[..common,..stop]
     };
     return ([slot],fields.Select(Read).ToArray());
   }
   return n.Type switch{
     "skillSwap"=>([exec,new("objects","目标队员",PortType.ObjectSet,true),new("caller","发起角色",PortType.ObjectRef),new("delay","触发延迟帧",PortType.Number),
        new("wait","等待上限帧",PortType.Number),new("force","技能强制",PortType.Boolean)],
       [then with{Label="已受理"},new("else","未受理",PortType.Exec),new("arrived","已到场",PortType.Exec),new("canceled","已取消",PortType.Exec),
        new("field.from","原角色",PortType.ObjectRef),new("field.to","目标角色",PortType.ObjectRef),new("field.caller","发起人",PortType.ObjectRef),
        new("field.reason","原因码",PortType.Number),new("field.request","请求编号",PortType.Number)]),
     "skillGate"=>([exec,slot with{Required=false,Label="限制槽"},new("objects","限制队员",PortType.ObjectSet,true),
        new("host","依附对象",PortType.ObjectSlot),duration],
       [then,created,end,bind with{Label="限制引用"},new("instance","本次编号",PortType.Number)]),
     "skillOpenGate"=>([exec,slot with{Label="限制引用"},new("instance","限定编号",PortType.Number)],
       [then with{Label="已解除"},new("else","未找到",PortType.Exec)]),
     "skillCycle"=>([exec,slot with{Required=false,Label="周期槽"},new("host","依附对象",PortType.ObjectSlot),new("clock","计时对象",PortType.ObjectSet),duration,
        new("first","首次延迟",PortType.Number),new("count","次数上限",PortType.Number),rerun,
        new("cast","随动作结束",PortType.Boolean),new("parallel","并行计时",PortType.Boolean),new("beforePlayer","角色行动前触发",PortType.Boolean),new("keepOrder","保留创建顺序",PortType.Boolean),new("interval",n.Table.Count==0?"间隔帧":"间隔 1",PortType.Number),
        ..n.Table.Select((_,i)=>new PortDef("step"+i,"间隔 "+(i+2),PortType.Number))],
       [then,pulse,end,bind with{Label="周期引用"},Read("ticks"),Read("elapsed"),Read("next")]),
     "skillHost"=>([exec,slot with{Required=false,Label="召唤物槽"},new("center","生成中心",PortType.ObjectSet),duration,rerun,new("parallel","并行实例",PortType.Boolean),new("maxHP","生命值上限",PortType.Number),new("hp","初始生命值",PortType.Number),new("memory","计作忆灵",PortType.Boolean),new("payload","创建时存值",PortType.Number),new("objectClass","分类编号",PortType.Number),new("shareClass","向队伍公开",PortType.Boolean),new("scenePickup","登记为场景拾取物",PortType.Boolean),new("elementRadius","元素受击半径",PortType.Number),new("abilityTarget","可被技能选取",PortType.Boolean),new("pullWeight","牵引重量",PortType.Number),new("vortexImmune","免疫风眼牵引",PortType.Boolean),new("worldPosition","使用世界坐标",PortType.Boolean),new("offsetX",n.SpawnWorld?"世界 X":"生成横偏移",PortType.Number),new("offsetY",n.SpawnWorld?"世界 Y":"生成纵偏移",PortType.Number),new("searchRadius","战场探测半径",PortType.Number)],
       [then,created,new("contact","元素接触时",PortType.Exec),new("order","接到指令",PortType.Exec),new("finish","退场前",PortType.Exec),end,bind with{Label="召唤物引用"}]),
     "skillRelocate" or "skillConstruct" or "skillStorePanel" or "skillLoadPanel"=>([exec,slot,new("instance","限定编号",PortType.Number),
       ..(n.Type=="skillStorePanel"?new PortDef[]{new("stored","已保存面板",PortType.StoredStats,true)}:[])],
       [then with{Label="成功"},new("else","未生效",PortType.Exec),
       ..(n.Type=="skillLoadPanel"?new PortDef[]{new("stored","已保存面板",PortType.StoredStats)}:[])]),
     "skillOrder" or "skillVitality" or "skillBodyAura"=>([exec,slot,new("instance","限定编号",PortType.Number),
      ..(n.Type=="skillVitality"?new PortDef[]{new("value","变化量",PortType.Number)}:[])],
      [then with{Label="成功"},new("else","未生效",PortType.Exec)]),
     "skillZone"=>([exec,slot with{Required=false,Label="领域槽"},new("objects","候选集合",PortType.ObjectSet,true),new("area","空间范围",PortType.Area),duration,
       rerun,new("anchor","锚点",PortType.Number),new("scan","检查间隔帧",PortType.Number),new("grace","离开宽限帧",PortType.Number),
       new("restore","驱散后补发",PortType.Boolean),new("bind","跟随父对象",PortType.Boolean)],
       [then,created,new("enter","成员进入",PortType.Exec),new("stay","成员持续",PortType.Exec),new("leave","成员离开",PortType.Exec),end,bind with{Label="领域引用"}]),
     "skillEachMember"=>([exec,slot with{Label="领域槽"}],[new("each","每位成员",PortType.Exec),then]),
     "skillStopCycle"=>([exec,slot with{Label="周期引用"}],[then with{Label="成功"},new("else","未找到",PortType.Exec)]),
     _=>([],[])
   };
 }
}
