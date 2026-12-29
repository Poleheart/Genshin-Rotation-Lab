namespace Rotation;

partial class MainWin {
 static readonly string[] WorkAuraElements=["","hydro","pyro","cryo","electro","dendro"];
 static void WorkWritePlacement(J p,Arr coords){
  WorkRequire(p["monster"]==null&&p["enemyBlueprint"]==null,"独立位置仅适用于训练木桩，请先切回训练目标");
  if(coords==null||coords.Count==0){ClearLayout(p);return;}
  WorkRequire(!p["custom"].Yes()&&coords.Count<=5,"独立位置需要分区排轴，最多 5 根木桩");
  var positions=CheckPlacement(p,coords);
  InputTape.Prepare(p);ClearLayout(p);p["targets"]=positions.Count;p["interactive"]["placement"]=positions;
  if(p["hurtEnemy"].I()>positions.Count)p["hurtEnemy"]=0;
 }
 static Arr CheckPlacement(J p,Arr coords){
  WorkRequire(coords!=null&&coords.Count is >=1 and <=5,"木桩数量须为 1 至 5。");
  var positions=new Arr();
  foreach(var item in coords){
   WorkRequire(item is Obj,"每个目标都需要坐标。");
   WorkCheck(item as Obj,new WorkArg("x","横坐标","number",true,-200,200,"米"),new WorkArg("y","纵坐标","number",true,-200,200,"米"),WorkNumber("radius","半径",false,unit:"米"));
   positions.Add(McpObj(("x",item["x"].Copy()),("y",item["y"].Copy()),("radius",(item["radius"]??p["radius"]).Copy())));
  }
  return positions;
 }
 static void WorkWriteMonster(J p,J profile){
  EnemyLibrary.RemoveOverlay(p);
  p.AsObject().Remove("enemyBlueprint");
  if(profile==null){
   p.AsObject().Remove("monster");p["overrides"]=new Obj();p["res"]=10;p["freeze"]=0;
   p["targets"]=1;p["enemy"]=100;p["radius"]=2;p["distance"]=2.4;
  }else foreach(var (key,value) in profile.Pairs())p[key]=value.Copy();
  ClearLayout(p);
  p["hurtEnemy"]=0;p["pullWeight"]=0;
 }
 static void WorkEnvironmentField(J p,string key,J value){
  if(key=="petrify"){
   if(value.Str()=="auto")p.AsObject().Remove("petrifyImmune");else p["petrifyImmune"]=value.Str()=="immune";
  }else if(key=="polestarFrames"&&value.I()==360||key=="polestarPulseFrames"&&value.I()==240)
   p.AsObject().Remove(key);
  else p[key]=value.Copy();
 }
 static void WorkMonsterField(J m,string key,J value){
  m[key]=value.Copy();
  if(key=="hp"&&m["targetHP"] is Arr {Count:>0} hp)hp[0]=value.Copy();
 }
 static void WorkResistance(J p,string element,J value){
  p["overrides"]??=new Obj();
  if(value==null)p["overrides"].AsObject().Remove(element);else p["overrides"][element]=value.Copy();
 }
 static void WorkSetAura(J p,int i,Obj input){
  WorkRequire(p["monster"]==null&&p["enemyBlueprint"]?["program"]?["scene"]==null&&i<p["targets"].I(),"木桩位置无效或当前遭遇不支持木桩附着");
  p["dummyAuras"]??=new Arr();var list=p["dummyAuras"].AsArray();
  while(list.Count<=i)list.Add(McpObj(("element",""),("units",1),("fixed",false)));
  foreach(var (key,value) in input)if(key!="index")list[i][key]=value.Copy();
 }
 void RegisterWorkEnvironment(Action<PlanOp> add){
  var elements=db["elements"].Pairs().Select(x=>x.Key).ToArray();
  add(new("enemy.dummy","切回训练目标","敌人",[],(p,_)=>WorkWriteMonster(p,null),"恢复单木桩、100 级、10% 基础抗性。"));
  add(new("enemy.select","选择图鉴敌人","敌人",[WorkInt("id","图鉴编号",0,db["monsters"].AsArray().Count-1,true),
   WorkString("difficulty","难度",8,true,["N5","N6","W9"])],(p,a)=>{
    var profile=db["monsters"][a["id"].I()]["modes"][a["difficulty"].Str()];
    WorkRequire(profile!=null,"这名敌人不支持所选难度，请按图鉴选择 N5、N6 或 W9");WorkWriteMonster(p,profile);
   }));
  add(new("enemy.bind","应用已注册的敌人、遭遇或独立行动方案","敌人",[WorkString("id","敌人蓝图编号",64,true)],(p,a)=>{
   if(!EnemyBook.Registered.TryGetValue(a["id"].Str(),out var pkg)||!EnemyLibrary.Active(pkg))
    throw new McpException("missing_enemy","敌人或遭遇不存在或已停用");
   EnemyLibrary.Bind(p,pkg);
  }));
  add(new("enemy.restore","恢复绑定前的目标","敌人",[],(p,_)=>{
   WorkRequire(p["enemyBlueprint"]!=null||EnemyLibrary.OverlayOf(p)!=null,"没有已绑定的敌人蓝图或行动方案");EnemyLibrary.Restore(p);
  }));
  add(new("enemy.behavior","敌人行动与规避判定","敌人",[
   WorkString("mode","行动方式",12,choices:["legacy","fixed","auto"]),
   new("damage","敌方攻击基数，0 仅判定","number",false,0,999999),
   WorkInt("dashStart","闪避起效帧",0,60),WorkInt("dashFrames","闪避持续帧",0,120),
   WorkInt("burstFrames","元素爆发无敌帧，−1 自动",-1,600)],
   (p,a)=>{
    WorkRequire(a.Count>0,"请指定行动模式或受击参数");
    p["enemyBehavior"]??=new Obj();
    foreach(var (key,value) in a)p["enemyBehavior"][key]=value.Copy();
   },"legacy 仅触发机制，fixed 按固定轴出招，auto 自主走位和选招。伤害基数默认为 2200，0 仍可触发命中事件。独立于环境中的周期受击。"));
  add(new("enemy.configure","调整战斗环境","敌人",[
   WorkNumber("enemy","敌人等级"),WorkNumber("targets","目标数"),WorkNumber("radius","目标半径",false,unit:"米"),
   WorkNumber("distance","距离",false,unit:"米"),WorkNumber("res","基础抗性",false,unit:"%"),WorkNumber("freeze","冻结抗性",unit:"%"),
   WorkNumber("pullWeight","牵引重量"),WorkNumber("particles","无色微粒间隔",false,unit:"秒"),WorkNumber("hurt","受击伤害"),
   WorkNumber("hurtEvery","受击间隔",false,unit:"秒"),WorkNumber("hurtPoise","削韧值",false),WorkInt("hurtEnemy","受击来源，0 为环境，6 仅限冲鸭机关",0,6),
   WorkString("hurtElement","受击元素",24,choices:elements),WorkString("petrify","石化",16,choices:["auto","immune","allow"]),
   WorkInt("polestarFrames","极星辉域持续帧",1,10800),WorkInt("polestarPulseFrames","结算间隔帧",1,10800)],
   (p,a)=>{
    WorkRequire(a.Count>0,"至少指定一个环境参数");
    if(p["monster"]?["id"].I()==9){
     PrepareBossFields(p);
     WorkRequire(!a.ContainsKey("targets")||a["targets"].D()==6,"重拳出击鸭固定使用 1 个本体和 5 个机关槽");
    }
    if(a.Any(kv=>kv.Key is "targets" or "radius" or "distance")){
     WorkRequire(p["enemyBlueprint"]?["program"]?["scene"]==null,"遭遇对象的坐标由遭遇蓝图控制");
     WorkRequire(PlacementOf(p)==null,"已指定独立位置，请用 enemy.layout 调整或清空");
    }
    foreach(var (key,value) in a)WorkEnvironmentField(p,key,value);
    if(!a.ContainsKey("hurtEnemy")&&p["hurtEnemy"].I()>p["targets"].I())p["hurtEnemy"]=0;
   }));
  add(new("enemy.resistance","单独元素抗性","敌人",[WorkString("element","元素",24,true,elements),new WorkArg("value","抗性","number",false,-200,500,"%")],
   (p,a)=>WorkResistance(p,a["element"].Str(),a["value"]),"省略 value 时恢复基础抗性。"));
  add(new("enemy.aura","木桩元素附着","敌人",[WorkInt("index","木桩",0,4,true),WorkString("element","附着元素，空串为清除",16,choices:WorkAuraElements),
   WorkNumber("units","元素量",false,unit:"U"),WorkBool("fixed","持续附着")],(p,a)=>{
    WorkRequire(a.Count>1,"请选择附着设置");WorkSetAura(p,a["index"].I(),a);
   }));
  add(new("enemy.layout","训练木桩布局","敌人",[WorkString("preset","布局",24,true,[..LayoutPresets.Keys,"custom","clear"]),
   new WorkArg("positions","按编号给定坐标与半径","array",false,1,5,Hint:"custom 时使用 [{x,y,radius}]，+Y 向前，单位米")],
   (p,a)=>ApplyLayout(p,a["preset"].Str(),a["positions"] as Arr),
   "保留原有输入模式、循环和随机种子。single 单桩、group 聚怪、split 分离、flank 前后、cross 五桩、range 射程边界、custom 自定义、clear 恢复自动排列，#1 为主目标。"));
  add(new("enemy.positions","布置木桩位置","敌人",[new WorkArg("positions","木桩坐标","array",true,0,5,Hint:"按编号列出 {x,y,radius}，坐标 ±200 米，半径 0.1 至 10 米，空列表恢复默认布置")],
   (p,a)=>WorkWritePlacement(p,a["positions"].AsArray()),"启动交互轨道并补充固定种子。首项是主目标。"));
  add(new("enemy.mechanic","图鉴敌人机制与生命值","敌人",[WorkNumber("hp","首个目标生命值"),WorkNumber("gate","阶段阈值",false),
   WorkNumber("armor","额外抗性",false),WorkNumber("weak","瘫痪减抗",false),WorkNumber("back","反噬系数",false),
   WorkNumber("start","首次启动",false,unit:"秒"),WorkNumber("window","输出窗口",false,unit:"秒"),WorkNumber("period","阶段时长",false,unit:"秒"),
   WorkNumber("hurt","反击伤害基数"),WorkString("manual","交互时刻，逗号分隔的秒数",390)],(p,a)=>{
    var monster=p["monster"];WorkRequire(monster!=null&&a.Count>0,"请先选中图鉴敌人并指定机制参数");
    PrepareBossFields(p);
    foreach(var (key,value) in a)WorkMonsterField(monster,key,value);
   }));
  add(new("enemy.hp","指定单个目标生命值","敌人",[WorkInt("index","目标，下标 5 仅限冲鸭机关",0,5,true),WorkNumber("hp","生命值",required:true)],(p,a)=>{
   PrepareBossFields(p);int index=a["index"].I();var m=p["monster"];WorkRequire(m!=null&&index<p["targets"].I(),"请选择图鉴敌人的有效目标");
   if(index==0)WorkMonsterField(m,"hp",a["hp"]);
   else{WorkRequire(m["targetHP"].At(index)!=null,"当前敌人没有独立生命值设置");m["targetHP"][index]=a["hp"].Copy();}
  }));
  add(new("plan.template","使用队伍预设","方案",[WorkInt("index","预设编号",0,db["presets"].AsArray().Count-1,true)],(p,a)=>{
   var selected=WorkTemplate(a["index"].I());p.AsObject().Clear();
   foreach(var (key,value) in selected.Pairs())p[key]=value.Copy();
  },"替换方案中的队伍、环境与动作，可整批撤销。"));
  add(new("plan.rename","修改方案名","方案",[WorkString("title","方案名称",60,true)],(p,a)=>WorkTitle(p,a["title"].Str())));
 }
 static void WorkTitle(J p,string value)=>p["title"]=value;
 J WorkTemplate(int index)=>db["presets"][index];
}
