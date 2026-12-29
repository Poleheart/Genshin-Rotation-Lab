namespace Rotation;

static partial class EnemyActions {
 internal static BlueprintDoc ChainTemplate(){
  // The dummy is a training example. Keeping its decision tree separate
  // avoids assigning an unmeasured attack order to a named opponent.
  var p=J.Parse("""
  [{
   "name":"试招守卫","turn":360,"speed":0,"near":0,"far":2.5,"sight":30,"leash":0,"delay":10,"moves":[
   {"node":"start","name":"落点试探","shape":"site","reach":1.4,"max":18,"lock":15,"windup":60,"active":3,"recovery":52,"first":10,"every":420,"cooldown":270},
   {"node":"strike","name":"命中后横扫","after":"start","followOn":"hit","followWindow":30,"shape":"fan","reach":4.5,"angle":165,"max":4.5,"priority":2,"lock":12,"windup":30,"active":5,"recovery":42,"first":125,"every":420,"cooldown":120},
   {"node":"dodge","name":"规避后追雷","after":"start","followOn":"evade","followWindow":30,"shape":"site","reach":1.9,"max":18,"priority":2,"lock":20,"windup":42,"active":4,"recovery":48,"element":"electro","aura":1,"reactive":true,"first":210,"every":420,"cooldown":120},
   {"node":"miss","name":"落空后直射","after":"start","followOn":"miss","followWindow":30,"shape":"shot","width":1.5,"reach":16,"max":16,"priority":2,"lock":15,"windup":33,"active":32,"recovery":25,"first":310,"every":420,"cooldown":130}
  ]}]
  """);
  return FromProfiles(p,"试招守卫 · 根据上一招的结果追击",false);
 }
 internal static BlueprintDoc Template(bool overlay=false){
  var def=J.Parse("""
    [{
     "slot":0,"name":"演练守卫","speed":3.4,"turn":270,"near":0,"far":2.5,"sight":30,"leash":25,"delay":24,
     "moves":[
       {"name":"短刀横扫","min":0,"max":3.8,"shape":"fan","angle":128,"reach":4,"element":"physical","power":1,"poise":22,"first":24,"every":420,"windup":48,"lock":27,"active":6,"hits":1,"recovery":54,"cooldown":180},
       {"name":"远距落雷","min":0,"max":18,"shape":"site","reach":2.3,"element":"electro","aura":1,"power":0.85,"poise":18,"first":198,"every":420,"windup":65,"lock":27,"active":5,"hits":1,"recovery":55,"cooldown":220,
        "field":{"name":"残留电场","element":"electro","power":0.3,"radius":2.3,"interval":48,"count":3}}
     ]}]
    """);
  return FromProfiles(def,overlay?"独立方案 · 近战与落雷":"演练守卫 · 距离选招与命中计数",overlay,true);
 }
 internal static BlueprintDoc FromProfiles(J profiles,string title,bool overlay=true,bool sample=false){
  var d=EnemyGraph.Template("empty");
  d.Name=title.Length>80?title[..80]:title;
  d.Enemy=new(){Tags=overlay?"行动方案  估算参数":"行为演练  估算参数"};
  var root=d.Nodes[0];
  if(overlay){root.Type=Overlay;root.Name="保留原敌人机制";}
  else root.Value=3000000;
  root.X=24;root.Y=24;
  d.Zoom=.68;
  Append(d,profiles,24,180,sample);
  return d;
 }
 // A row consists of ordinary nodes. The compiler never needs the catalog to
 // reopen a source graph. Wire ids and member ids survive a save and reload.
 internal static void Append(BlueprintDoc d,J profiles,double left,double top,bool sample=false){
  if(profiles is not Arr {Count:>0} list)throw new InvalidDataException("当前敌人没有可复制的招式。");
  var members=d.Nodes.Where(n=>SceneGraph.Unit(n.Type)).OrderBy(n=>n.Type=="sceneMain"?0:1).ToArray();
  int serial=0;
  string Id(){
   string id;
   do{id="behavior"+(++serial);}while(d.Nodes.Any(n=>n.Id==id)||d.Links.Any(l=>l.Id==id));
   return id;
  }
  BlueprintNode Add(string type,string name,double x,double y,J values=null){
   var n=new BlueprintNode{Id=Id(),Type=type,Name=name,X=left+x,Y=top+y,Width=type==Move?276:260};
   EnemyGraph.Init(n);n.Name=name;
   if(values!=null)foreach(var f in Fields(n)){
    if(values[f.Id]==null)continue;
    var v=values[f.Id];
    double number=f.Flag?(v.Yes()?1:0):f.Keys!=null?Array.IndexOf(f.Keys,v.Str()):v.D();
    if(!f.Accepts(number))throw new InvalidDataException(name+" · "+f.Label+"超出范围。");
    f.Set(number);
   }
   d.Nodes.Add(n);return n;
  }
  void Link(BlueprintNode a,string output,BlueprintNode b,string input)=>d.Links.Add(new(){
   Id=Id(),From=new(a.Id,output),To=new(b.Id,input)});
  void Area(J field,BlueprintNode consumer,string socket,double x,double y){
   var impact=Add(Impact,"区域伤害",x,y,field);
   var hazard=Add(Hazard,field["name"].Str(),x+334,y,field);
   Link(impact,"impact",hazard,"impact");
   Link(hazard,"field",consumer,socket);
  }
  // A copied selection predicate must remain a live check, including a
  // read of the angle at the end of a previous attack. Keep the readout,
  // threshold and comparison separately editable in the generated graph.
  void Condition(J condition,BlueprintNode move,double row){
   BlueprintNode sense=null;
   void Wire(J expr,BlueprintNode dst,string port,int depth){
    if(depth>32||d.Nodes.Count>=512||expr is not Obj)
     throw new InvalidDataException(move.Name+" · 选招条件不完整或超出蓝图容量。");
    string op=expr["op"].Str();
    if(Readouts.ContainsKey(op)){
     sense??=Add(Sense,"读取交战状态",0,row);
     Link(sense,op,dst,port);
     return;
    }
    if(op=="literal"){
     var number=Add("constant","选招阈值",0,row+548);
     number.Value=expr["value"].D();
     Link(number,"value",dst,port);
     return;
    }
    string type=op switch{"lte"=>"le","gte"=>"ge","neq"=>"ne",_=>op};
    if(!EnemyGraph.MathTypes.Contains(type)||type is "input" or "constant" or "formulaGroup")
     throw new InvalidDataException(move.Name+" · 不能复制该选招条件「"+op+"」。");
    var calc=Add(type,Blueprint.Title(type),346,row+depth*156);
    Wire(expr["a"],calc,"a",depth+1);
    Wire(expr["b"],calc,"b",depth+1);
    Link(calc,"value",dst,port);
   }
   Wire(condition,move,"when",0);
  }
  foreach(var a in list){
   int begin=d.Nodes.Count;
   string name=a["name"].Str();
   var actor=Add(Actor,name,345,116,a);
   var patrol=Add(Patrol,"移动与警戒",0,100,a);
   Link(patrol,"patrol",actor,"patrol");
   if(members.Length>0&&a["slot"].I()>0&&a["slot"].I()<=members.Length){
    var member=members[a["slot"].I()-1];
    var pick=Add("scenePick",member.Name,0,0);pick.Key=member.Key;Link(pick,"ref",actor,"member");
   }
   if(a["defeat"]!=null){actor.Y+=210;Area(a["defeat"],actor,"defeat",0,555);actor.X=700+left;}
   double lane=a["defeat"]==null?0:350;
   var moveIds=new Dictionary<string,BlueprintNode>();
   var pending=new List<(BlueprintNode node,string id)>();
   double row=0;
   foreach(var m in a["moves"].AsArray()){
    // Short columns let the input cards and candidate fit on a landscape
    // workspace at readable scale. Leave a channel above the timing data.
    var overrides=m["partPowers"] as Arr;
    int count=overrides?.Count??0;
    double right=lane+700, output=right+1000+Math.Min(3,count)*322;
    var move=Add(Move,m["name"].Str(),output,row+130);
    Link(actor,"actor",move,"actor");
    if(!string.IsNullOrEmpty(m["node"].Str())&&!moveIds.TryAdd(m["node"].Str(),move))
     throw new InvalidDataException("同一主体中的招式编号重复。");
    if(!string.IsNullOrEmpty(m["after"].Str())){
     var follow=Add(Follow,"衔接条件",right+334,row+163,m);
     Link(follow,"follow",move,"after");
     pending.Add((follow,m["after"].Str()));
    }
    // Stagger the sources so each input has its own visible wire.
    var schedule=Add(Schedule,"距离与冷却",right,row,m);
    var tempo=Add(Tempo,"前摇与收招",right,row+302,m);
    var area=Add(Geometry,"判定范围",right+334,row+371,m);
    var power=Add(Impact,"本段伤害",right+666,row+401,m);
    Link(schedule,"schedule",move,"schedule");Link(tempo,"tempo",move,"tempo");
    Link(area,"geometry",move,"geometry");
    for(int i=0;i<count;i++){
     var item=overrides[i];
     var step=Add(HitPower,$"第 {item["part"]} 段",right+988+(i%3)*322,row+401+176*(i/3),item);
     Link(power,"impact",step,"impact");power=step;
    }
    Link(power,"impact",move,"impact");
    if(m["field"]!=null)Area(m["field"],move,"field",right+332,row+691);
    if(m["when"] is {} condition)Condition(condition,move,row);
    else if(sample){
     if(row==0&&d.Nodes[0].Type!="enemyOverlay"){
      var watch=Add(Watch,"横扫命中",output+344,row+130);watch.Overrides["on"]=2;
      var counter=Add("enemyAdd","记录横扫命中",output+684,row+130);counter.Key="横扫命中";
      Link(move,"move",watch,"move");Link(watch,"then",counter,"in");
     }else if(row>0){
      var sense=Add(Sense,"前台位置",0,row);
      var test=Add("gt","距离超过 3.8 米",346,row);
      var threshold=Add("constant","近战边界",0,row+548);threshold.Value=3.8;
      Link(sense,"distance",test,"a");Link(threshold,"value",test,"b");Link(test,"value",move,"when");
     }
    }
    row+=m["field"]==null?744:1030;
   }
   foreach(var (node,id) in pending){
    if(!moveIds.TryGetValue(id,out var prior))throw new InvalidDataException("找不到同一主体的前置招式。");
    Link(prior,"move",node,"move");
   }
   EnemyArrangement.Generate(d.Nodes.Skip(begin));
   (d.Enemy??=new()).Mounts.Add(new(){Id="group_"+actor.Id,Name=name+" · 行动",Members=d.Nodes.Skip(begin).Select(n=>n.Id).ToList()});
   top=Math.Max(top+Math.Max(1100,row)+50,EnemyArrangement.Floor(d.Nodes.Skip(begin))+100);
  }
 }
}
