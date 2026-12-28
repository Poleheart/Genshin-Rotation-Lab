namespace Rotation;

partial class MainWin {
 static bool WorkTimed(string key)=>key is "wait" or "returnpos";
 static int WorkMaximum(string key)=>WorkTimed(key)?MaxPlanFrames:50;
 static Arr WorkSteps(J p){
  WorkRequire(!p["custom"].Yes(),"当前使用高级脚本，请先在桌面切回分区排轴","script_mode");
  return p["steps"].AsArray();
 }
 static Arr WorkRowList(int[] rows)=>McpArr(rows.Select(i=>(J)i));
 static int[] WorkRows(Arr steps,Obj a){
  var selection=a["rows"].AsArray();
  foreach(var index in selection)WorkRequire(index?.GetValueKind()==JsonValueKind.Number&&index.D(-1)==index.I()&&index.I()>=0&&index.I()<steps.Count,"动作行超出当前排轴");
  var result=selection.Select(i=>i.I()).Order().ToArray();
  WorkRequire(result.Distinct().Count()==result.Length,"动作选区包含重复行");
  return result;
 }
 void RegisterWorkActions(Action<PlanOp> add){
  WorkArg index=WorkInt("index","动作行",0,MaxActionSteps-1,true),zoneArg=WorkInt("zone","起手 0 / 循环 1 / 收尾 2",0,2),
   gap=WorkInt("gap","插入前的行号",0,MaxActionSteps),times=WorkInt("times","动作次数或帧数",1,MaxPlanFrames),
   rows=new("rows","选中的动作行","array",true,1,MaxActionSteps,Hint:"从 0 开始，不重复，按原排轴顺序处理");
  WorkArg[] body=[WorkInt("who","队员位置",0,3),WorkString("key","动作编号",48),times,WorkString("params","动作参数",399),
   zoneArg,WorkBool("dashAfter","奈芙尔重击后闪避"),WorkBool("lateDash","奈芙尔重击第二段后闪避")];
  const string defaults="普通动作 1–50 次，等待和回位按帧。参数格式如 hold=1，见 inspect_workbench 的 actions。";
  add(new("rotation.insert","添加动作","排轴",[body[0] with{Required=true},body[1] with{Required=true},..body.Skip(2),gap],
   (p,a)=>WorkUpsertStep(p,a,false),"默认插入循环区末尾。"+defaults));
  add(new("rotation.update","编辑动作","排轴",[index,..body],(p,a)=>WorkUpsertStep(p,a,true),
   "保留未指定字段和轨道绑定。修改动作编号会重置动作参数，换分区会移至区末。"+defaults));
  add(new("rotation.count","修改次数或帧数","排轴",[index,times with{Required=true}],(p,a)=>{
   var s=WorkSteps(p).At(a["index"].I());WorkRequire(s!=null,"动作不存在");
   WorkRequire(a["times"].I()<=WorkMaximum(s["key"].Str()),"动作次数超过允许范围");
   s["times"]=a["times"].I();
  },defaults));
  add(new("rotation.remove","删除选中动作","排轴",[rows],(p,a)=>{
   var steps=WorkSteps(p);foreach(int i in WorkRows(steps,a).Reverse())steps.RemoveAt(i);
  }));
  add(new("rotation.clear","清空动作","排轴",[],(p,_)=>WorkSteps(p).Clear(),"保留队伍与模拟参数。绑定已删除动作的输入轨道会同步移除。"));
  foreach(bool copy in new[]{true,false})add(new(copy?"rotation.copy":"rotation.move",copy?"复制动作":"移动动作","排轴",
    [rows,zoneArg with{Required=true},gap],(p,a)=>{
     var steps=WorkSteps(p);int z=a["zone"].I();
     var target=new StepTarget(a["gap"].I(InsertAt(steps,z)),z);
     WorkPlaceSteps(p,WorkRows(steps,a),target,copy);
    },"gap 按操作前的边界计数，省略时为指定分区末尾。复制会同时复制绑定的走位与朝向。"));
  add(new("rotation.loop","划定循环区","排轴",[WorkInt("first","第一步",0,MaxActionSteps-1,true),
   WorkInt("last","最后一步",0,MaxActionSteps-1,true),WorkNumber("cycles","循环次数"),WorkNumber("duration","时长",false,unit:"秒")],
   (p,a)=>{
    var steps=WorkSteps(p);int first=a["first"].I(),last=a["last"].I();
    WorkRequire(first<=last&&last<steps.Count,"循环区首尾顺序错误或超出范围");
    for(int i=0;i<steps.Count;i++)steps[i]["zone"]=i<first?0:i<=last?1:2;
    foreach(string key in new[]{"cycles","duration"})if(a.ContainsKey(key))WorkSetting(p,key,a[key].Copy());
   },"包含首尾两步，其前为起手，其后为收尾。"));
 }
 J WorkActor(J member){
  string id=member["id"].Str();
  return member["avatar"]!=null?ActorCard(member):people.TryGetValue(id,out var card)?card:throw new McpException("missing_actor","队伍中有未登记的角色");
 }
 static List<ActionArgument> WorkStepHints(J card,J member,string key)=>
  WorkTimed(key)?[]:member["avatar"]?["moves"]==null?ActionArguments.Native(card,member["id"].Str(),key,member["cons"].I()):ActionArguments.Read(member["avatar"],key);
 void WorkUpsertStep(J p,Obj a,bool edit){
  var steps=WorkSteps(p);int index=a["index"].I(-1);var current=edit?steps.At(index):null;
  WorkRequire(edit?current!=null&&a.Count>1:steps.Count<MaxActionSteps,edit?"需要有效的动作行和待修改字段":$"排轴最多 {MaxActionSteps} 步");
  int who=a["who"].I(current?["who"].I()??-1),z=a["zone"].I(current==null?1:Zone(current));
  var member=p["team"].At(who);WorkRequire(member!=null,"所选队员不在队伍中");
  string key=McpText(a,"key",current?["key"].Str());var card=WorkActor(member);
  WorkRequire(!string.IsNullOrEmpty(key)&&card["actions"]?[key]!=null&&db["actions"][key]!=null&&!ActorLibrary.MissingAction(member["avatar"],key),"此角色没有可用的指定动作");
  bool sameKey=edit&&key==current["key"].Str(),sameActor=sameKey&&who==current["who"].I();
  int defaultTimes=key switch{"wait"=>30,"returnpos"=>60,_=>1};
  int times=a["times"].I(edit&&WorkTimed(key)==WorkTimed(current["key"].Str())?current["times"].I(1):defaultTimes);
  WorkRequire(times>=1&&times<=WorkMaximum(key),"次数或帧数超出范围，上限为 "+WorkMaximum(key));
  string args=McpText(a,"params",sameActor?current["params"].Str():"").Trim().Replace('，',',');
  WorkRequire(!WorkTimed(key)||args=="","等待和回位仅接受帧数");
  if(args!=""){
   WorkRequire(args.Length<400&&Regex.IsMatch(args,@"\A[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+(?:,[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+)*\z"),"参数格式示例   hold=1");
   var names=new HashSet<string>();
   foreach(var pair in args.Split(',')){
    var parts=pair.Split('=');
    WorkRequire(names.Add(parts[0])&&int.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out _),"参数重复或数值超出整数范围");
   }
   if(ActionArguments.Problem(args,WorkStepHints(card,member,key)) is {} problem)throw new McpException("invalid_argument",problem);
  }
  bool dash=McpFlag(a,"dashAfter",sameActor&&current["dashAfter"].Yes()),late=McpFlag(a,"lateDash",dash&&sameActor&&current["lateDash"].Yes());
  WorkRequire(!late||dash,"第二段后闪避须开启重击后闪避");
  WorkRequire(!dash||member["id"].Str()=="nefer"&&key=="charge","仅奈芙尔重击支持接闪避");
  WorkRequire(!late||!args.Split(',').Any(x=>x.StartsWith("early_cancel=")&&x!="early_cancel=0"),"二段后闪避与提前取消冲突，请移除 early_cancel。");
  bool sameZone=edit&&Zone(current)==z;
  int at=a["gap"].I(InsertAt(steps,z));
  if(!edit)WorkRequire(at<=steps.Count&&(at==0||Zone(steps[at-1])<=z)&&(at==steps.Count||Zone(steps[at])>=z),"插入位置不在目标分区内");
  if(edit&&!sameZone){steps.RemoveAt(index);at=InsertAt(steps,z);}
  // Keep the selected object and its stable sid so an open panel retains its insertion anchor.
  var dst=current?.AsObject()??new Obj();
  dst["who"]=who;dst["key"]=key;dst["times"]=times;dst["params"]=args;dst["zone"]=z;
  dst.Remove("dashAfter");dst.Remove("lateDash");
  if(dash)dst["dashAfter"]=true;if(late)dst["lateDash"]=true;
  if(!sameZone)steps.Insert(at,dst);
 }
 void WorkPlaceSteps(J p,int[] rows,StepTarget target,bool copy){
  var steps=WorkSteps(p);
  var chosen=PlaceSteps(steps,rows,target,copy);WorkRequire(chosen.Allowed,chosen.Problem);
  var items=rows.Select(i=>copy?steps[i].Copy():steps[i]).ToArray();
  if(copy)foreach(var step in items)InputTape.CopyStep(p,step);
  if(!copy)foreach(int i in rows.Reverse())steps.RemoveAt(i);
  for(int i=0;i<items.Length;i++){
   if(Zone(items[i])!=target.Zone)items[i]["zone"]=target.Zone;
   steps.Insert(chosen.At+i,items[i]);
  }
 }
}
