namespace Rotation;

// Bind stable object identities once. Runtime selectors are existing declarations,
// never a free-form integer returned by an arithmetic node.
sealed class SceneCompiler {
 readonly BlueprintDoc doc;
 readonly IrResult output;
 readonly Dictionary<string,BlueprintNode> nodes;
 readonly Dictionary<string,BlueprintNode> symbols=new();
 readonly ILookup<(string,string),LinkEnd> links;
 readonly Dictionary<string,string> actions=new();
 BlueprintNode root;
 bool Context;
 internal bool HasSubject=>Context;
 public SceneCompiler(BlueprintDoc d,IrResult result){
  doc=d;output=result;
  nodes=doc.Nodes.ToDictionary(n=>n.Id);
  links=doc.Links.ToLookup(e=>(e.To.Node,e.To.Port),e=>e.From);
 }
 static bool Valid(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=80&&s.IndexOfAny(['\n','\r','\0'])<0;
 void Error(BlueprintNode n,string text,string port=null)=>output.Issues.Add(new("scene.invalid",IssueLevel.Error,text,n?.Id,port));
 static double Fixed(Obj value){
  if(value?["op"].Str()!="literal")throw new InvalidDataException("声明、护盾系数与菜单要在编译时确定，请接常量或可提前计算的公式。");
  return value["value"].D();
 }
 string Ref(BlueprintNode n,string port="ref",bool required=true){
  var line=links[(n.Id,port)].FirstOrDefault();
  if(line==null){
   if(required)Error(n,"请连接对象或关系。",port);
   return null;
  }
  var from=nodes[line.Node];
  string id=from.Type switch{
   "sceneThis"=>"self","sceneAll"=>"all","sceneOthers"=>"others",
   "sceneMain" or "sceneUnit" or "sceneLink" or "sceneRelation" or "scenePick"=>from.Key,
   _ when from==root&&line.Port=="subject"=>"self",_=>null};
  if(id is "self" or "others"){
   if(!Context||SceneGraph.Definition(n.Type)||n==root)Error(from,"这个入口没有本次对象。请在受击、破盾、登场、击破或指定对象的计时链中读取。",line.Port);
  }else if(id!="all"){
   if(string.IsNullOrEmpty(id)||!symbols.TryGetValue(id,out var declaration)){
    Error(from,"对象或关系已被移除、禁用或尚未选定。",line.Port);return null;
   }
   if((from.Type is "sceneLink" or "sceneRelation")!=(declaration.Type=="sceneLink"))
    Error(from,"请按类型选取对象或关系，不能混用。",line.Port);
  }
  return id;
 }
 public Obj Read(BlueprintNode n,string port,Func<BlueprintNode,ParameterField,Obj> param){
  var result=new Obj{["op"]=port};
  if(n.Type is "sceneCount" or "sceneRead" or "sceneAura" or "sceneReadLink")result["ref"]=Ref(n);
  if(n.Type=="sceneReadHit"&&port=="sourceSlot"){
   if(!Context)Error(n,"此事件没有本次对象，无法读取槽位。",port);
  }else if(n.Type=="sceneReadHit"&&root?.Type is not ("sceneHit" or "sceneBreak"))
   Error(n,"请在「遭遇对象受击」或「对象破盾时」的执行链内读取本击信息。",port);
  if(n.Type=="sceneAura"){
   var choice=SceneGraph.Fields(n).Single();
   result["key"]=choice.Keys[(int)Fixed(param(n,choice))];
  }
  return result;
 }
 public void Compile(BlueprintNode main,List<(BlueprintNode root,List<BlueprintNode> chain)> chains ,
  Func<BlueprintNode,ParameterField,Obj> param,Func<BlueprintNode,string,double,Obj> input){
  var units=new Arr();var groups=new Arr();var scene=new Obj{["units"]=units,["links"]=groups};
  var events=new Arr();var current=main;
  try{
   foreach(var n in doc.Nodes.Where(n=>SceneGraph.Unit(n.Type)||n.Type=="sceneLink")){
    if(!Valid(n.Name))Error(n,"对象或关系需要有效名称，最多 80 字。");
    if(!Valid(n.Key)||n.Key is "all" or "others" or "self"||!symbols.TryAdd(n.Key,n))Error(n,"对象和关系编号必须唯一，不能用保留编号 self、all 或 others。");
   }
   if(chains.Count==0)Error(main,"请至少接通一条遭遇事件。");
   bool reach=false;
   foreach(var n in doc.Nodes.Where(n=>SceneGraph.Definition(n.Type)).OrderBy(n=>n==main?0:n.Type=="sceneLink"?2:1)){
    current=n;
    var p=new Obj{["node"]=n.Id,["id"]=n.Key,["name"]=n.Name};
    if(SceneGraph.Unit(n.Type)){
     var resistances=new Obj();
     foreach(var field in SceneGraph.Fields(n)){
      double x=Fixed(param(n,field));
      if(field.Id.StartsWith(SceneGraph.ResistancePrefix,StringComparison.Ordinal)){
       resistances[field.Id[SceneGraph.ResistancePrefix.Length..]]=x;
       continue;
      }
      switch(field.Id){
       case "role":p["role"]=field.Choices[(int)x];break;
       case "reserve":p["reserve"]=x==1;break;
       case "defeatParticles":
        if(!field.Accepts(x))Error(n,"击破产球应为 0 到 100 的整数。",field.Id);
        else if(x>0)p[field.Id]=(int)x;
        break;
       default:p[field.Id=="value"?"hp":field.Id]=x;break;
      }
     }
     if(resistances.Count>0)p["baseRes"]=resistances;
     units.Add(output.Mark(p,n.Id));
    }else if(n.Type=="sceneReach"){
     if(reach)Error(n,"同一场遭遇只能声明一组攻击触达高度。");
     var table=new Obj();
     foreach(var field in SceneGraph.Fields(n))table[field.Id]=Fixed(param(n,field));
     scene["reach"]=table;reach=true;
    }else{
     var members=new Arr();var seen=new HashSet<string>();
     for(int i=1;i<=5;i++){
      string k="member"+i;
      if(Ref(n,k,false) is not {} id)continue;
      if(!seen.Add(id))Error(n,"关系中不能重复添加同一个对象。",k);
      members.Add(id);
     }
     if(members.Count==0)Error(n,"至少需要一位关系成员。","member1");
     p["members"]=members;
     var mode=SceneGraph.Interactions[(int)Fixed(param(n,SceneGraph.Fields(n).Single()))];
     if(mode!="")p["action"]=mode;
     if(Valid(n.Key))actions[n.Key]=mode;
     groups.Add(output.Mark(p,n.Id));
    }
   }
   if(units.Count>5||groups.Count>16)Error(main,"最多支持 5 个对象与 16 组关系。");
   foreach(var (entry,chain) in chains){
    current=root=entry;
    Context=false;
    var seq=new Arr();
    var ev=new Obj{["node"]=entry.Id,["on"]=EnemyGraph.Parts[entry.Type].Op,["actions"]=seq};
    EnemyActions.ConfigureEvent(doc,entry,ev,param);
    if(entry.Type!="sceneStart"&&entry.Type!=EnemyActions.Watch&&Ref(entry,"ref",entry.Type=="sceneUse") is string target){
     ev["ref"]=target;
     if(entry.Type=="sceneUse"&&string.IsNullOrEmpty(actions.GetValueOrDefault(target)))Error(entry,"请在关系声明里选择一种交互方式。");
    }
    if(entry.Type=="sceneClock"){
     if(!Valid(entry.Key))Error(entry,"需要有效的计时编号。");
     ev["tag"]=entry.Key;
    }
    Context=entry.Type is EnemyActions.Watch or "sceneHit" or "sceneBreak" or "sceneDown" or "sceneArrive"||entry.Type=="sceneClock"&&ev["ref"]!=null;
    foreach(var n in chain){
     current=n;
     var a=new Obj{["node"]=n.Id,["op"]=EnemyGraph.Parts[n.Type].Op};
     if(!SceneGraph.NoRef(n.Type)&&Ref(n,"ref",!SceneGraph.Optional(n.Type)) is string chosen){
      a["ref"]=chosen;
      if(SceneGraph.Link(n.Type)&&string.IsNullOrEmpty(actions.GetValueOrDefault(chosen)))Error(n,"该关系没有可开启的交互。");
     }
     if(n.Type=="sceneStage"){
      if(!Valid(n.Name))Error(n,"请填写阶段名称。");
      a["name"]=n.Name;
     }
     if(SceneGraph.Timer(n.Type)||n.Type is "enemySet" or "enemyAdd"){
      if(!Valid(n.Key))Error(n,"请填写计时或计数器编号。");
      a["key"]=n.Key;
     }
     if(n.Type=="sceneShare")a["key"]=Ref(n,"owner");
     if(n.Type=="sceneHPWard")a["key"]="hp";
     var rates=new Obj();var ward=new Obj{["rates"]=rates};
     foreach(var field in EnemyGraph.Parameters(n)){
      var v=param(n,field);
      if(field.Id=="value"){a["value"]=v;continue;}
      double x=Fixed(v);
      switch(field.Id){
       case "base":a["key"]=SceneGraph.BaseElements[(int)x];break;
       case "armor":ward["armor"]=x==1;break;
       case "frozen":ward["breakFrozen"]=x==1;break;
       case "stellar":ward["stellar"]=x;break;
       default:rates[field.Id]=x;break;
      }
     }
     if(n.Type=="sceneWard")a["ward"]=ward;
     if(n.Type=="enemyRequire")a["value"]=input(n,"value",0);
     seq.Add(output.Mark(a,n.Id,"in"));
    }
    events.Add(output.Mark(ev,entry.Id,"then"));
   }
   if(!output.Issues.Any(i=>i.Level==IssueLevel.Error))output.Spec=output.Mark(new Obj{
    ["version"]=1,["id"]=doc.Id,["name"]=doc.Name,["hp"]=units[0]["hp"].Copy(),["scene"]=scene,["events"]=events},main.Id);
  }catch(Exception e)when(e is InvalidDataException or IndexOutOfRangeException or ArgumentOutOfRangeException){
   Error(current,e is InvalidDataException?e.Message:"选项已超出可用范围。");
  }
 }
}
