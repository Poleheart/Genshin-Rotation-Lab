namespace Rotation;

static partial class SceneGraph {
 internal static readonly (int id,string name)[] Examples=[
  (77,"穆什特希尔"),(47,"异色三连星"),(38,"深谷之剑"),(39,"双生妖精骑士"),(37,"赤璋巡岳府君"),(54,"战羊与铁爪"),(83,"喧闹兽众")];
 internal static readonly string[] Leaders=["瓦尔瓦拉","斯塔夫罗金","维尔霍文斯基"];
 internal static bool Known(J plan)=>plan?["monster"] is {} monster&&Examples.Any(e=>e.id==monster["id"].I(-1));
 internal static async Task<J> Template(int id,J plan=null,int first=0,bool table=false)
  =>await Bridge("scene",plan,new Obj{["id"]=id,["options"]=new Obj{["first"]=first,["data"]=table?"table":"video"}});
 internal static BlueprintDoc Empty(){
  var d=EnemyLayout.New("自建遭遇");
  var n=d.Nodes.Single();n.Type="sceneMain";n.Name="主目标";n.Value=10000;n.Key="primary";n.OffsetY=3;
  var entry=new BlueprintNode{Type="sceneStart",Id="start",Name="战斗开始",X=420,Y=56};
  var change=new BlueprintNode{Type="sceneStage",Id="first",Name="常态",X=760,Y=56,Value=1};
  d.Nodes.AddRange([entry,change]);
  d.Links.Add(new(){From=new(entry.Id,"then"),To=new(change.Id,"in"),Id="go"});
  return d;
 }

 // Recreate ordinary nodes, typed references and arithmetic. The generated
 // document can be registered, detached, edited and compiled without scenes.cjs.
 internal static BlueprintDoc FromTemplate(J data,bool unique=true,bool actions=false){
  var g=data["program"];var world=g["scene"];
  var d=new BlueprintDoc{Id=unique?Blueprint.NewObjectId():g["id"].Str(),Kind="enemy",Name=g["name"].Str(),
   Enemy=new(){Tags="多目标  遭遇  近似参数",Environment=EnemyLayout.Settings(data["environment"])},Zoom=.76};
  var symbols=new Dictionary<string,BlueprintNode>();int serial=0;
  string Id()=>"sample"+(++serial).ToString();
  BlueprintNode Node(string key,string t,string label,double x,double y){
   var n=new BlueprintNode{Id=key??Id(),Type=t,X=x,Y=y,Name=label??Blueprint.Title(t)};
   EnemyGraph.Init(n);
   if(label!=null)n.Name=label;
   d.Nodes.Add(n);return n;
  }
  void Wire(BlueprintNode from,string source,BlueprintNode to,string port)
   =>d.Links.Add(new(){Id=Id(),From=new(from.Id,source),To=new(to.Id,port)});
  double yy=32;
  int count=0;
  foreach(var u in world["units"].AsArray()){
   var node=Node(u["node"].Str(),count==0?"sceneMain":"sceneUnit",u["name"].Str(),30+count*298,yy);
   node.Key=u["id"].Str();node.Value=u["hp"].D();node.OffsetX=u["x"].D();node.OffsetY=u["y"].D();
   node.Overrides["radius"]=u["radius"].D();node.Overrides["height"]=u["height"].D();
   node.Overrides["role"]=Math.Max(0,Array.IndexOf(Roles,u["role"].Str()));
   if(u["defeatParticles"] is J drops){
    double countValue=drops.D(double.NaN);
    if(!double.IsFinite(countValue)||countValue is <0 or >100||Math.Truncate(countValue)!=countValue)
     throw new InvalidDataException(node.Name+" 的击破产球应为 0 到 100 的整数。");
    if(countValue>0)node.Overrides["defeatParticles"]=countValue;
   }
   if(u["baseRes"] is Obj resistances){
    foreach(var (key,value) in resistances){
     double resistance=value.D(double.NaN);
     if(!ResistanceIds.Contains(key)||!double.IsFinite(resistance)||resistance is < -200 or > 500)
      throw new InvalidDataException(node.Name+" 的基础抗性无效。");
     node.Overrides[ResistancePrefix+key]=resistance;
    }
   }
   if(count>0)node.Overrides["reserve"]=u["reserve"].Yes()?1:0;
   symbols.Add(node.Key,node);count++;
  }
  if(world["reach"] is Obj heights){
   var reach=Node("heights","sceneReach","攻击触达（近似）",30+count*298,yy);
   foreach(var (k,v) in heights)reach.Overrides[k]=v.D();
  }
  yy+=300;
  if(world["links"] is Arr allLinks){
   int j=0;double x=30;
   foreach(var l in allLinks){
    int size=l["members"].AsArray().Count;
    var relation=Node(l["node"].Str(),"sceneLink",l["name"].Str(),x+296,yy);
    relation.Key=l["id"].Str();relation.Overrides["mode"]=Math.Max(0,Array.IndexOf(Interactions,l["action"].Str()));
    symbols.Add(relation.Key,relation);
    int i=0;
    foreach(var member in l["members"].AsArray()){
     var target=symbols[member.Str()];var pick=Node(null,"scenePick",target.Name,x,yy+i*75);pick.Key=target.Key;
     Wire(pick,"ref",relation,"member"+(++i));
    }
    j=Math.Max(j,size);x+=610;
   }
   if(j>0)yy+=Math.Max(240,j*75+60);
  }
  string SelectName(string id)=>id switch{"self"=>"本次对象","others"=>"其余对象","all"=>"全体",_=>symbols[id].Name};
  string Kind(string op,J step)=>op switch{
   "ward" when step["key"].Str()=="hp"=>"sceneHPWard",
   "require"=>"enemyRequire","set"=>"enemySet","add"=>"enemyAdd",
   _=>Parts.First(x=>x.Value.Op==op).Key};
  BlueprintNode PickRef(string id,double x,double y){
   var t=id switch{
    "self"=>"sceneThis","others"=>"sceneOthers","all"=>"sceneAll",_=>symbols[id].Type=="sceneLink"?"sceneRelation":"scenePick"};
   var n=Node(null,t,SelectName(id),x,y);n.Key=id;return n;
  }
  void Target(BlueprintNode dest,string id,string input,double x,double y){
   if(string.IsNullOrEmpty(id))return;
   var src=PickRef(id,x,y);
   Wire(src,src.Type is "sceneAll" or "sceneOthers"||src.Type=="sceneRelation"&&!Link(dest.Type)?"members":"ref",dest,input);
  }
  // Pure expression trees are laid out from right to left below their consumer.
  double Formula(J expr,BlueprintNode dest,string port,double x,double y){
   var op=expr["op"].Str();
   if(expr["a"]!=null){
    var t=op switch{"gte"=>"ge","lte"=>"le","neq"=>"ne",_=>op};
    var math=Node(null,t,null,x,y);
    Wire(math,t switch{"add"=>"sum","multiply"=>"product",_=>"value"},dest,port);
    double after=Formula(expr["a"],math,"a",x-288,y);
    return Math.Max(y+136,Formula(expr["b"],math,"b",x-288,after));
   }
   if(op is "literal" or "counter"){
    var n=Node(null,op=="literal"?"constant":"enemyCounter",op=="literal"?"常量":expr["key"].Str(),x,y);
    n.Key=expr["key"].Str();n.Value=expr["value"].D();
    Wire(n,"value",dest,port);return y+120;
   }
   string type=Status.ContainsKey(op)?"sceneRead":Counts.ContainsKey(op)?"sceneCount":
    Impact.ContainsKey(op)?"sceneReadHit":Clock.ContainsKey(op)?"sceneReadClock":op=="aura"?"sceneAura":"sceneReadLink";
   var read=Node(null,type,null,x,y);
   if(type=="sceneAura")read.Overrides["auraEle"]=Array.IndexOf([..BaseElements,"frozen","quicken"],expr["key"].Str());
   if(expr["ref"]!=null)Target(read,expr["ref"].Str(),"ref",x-278,y);
   Wire(read,op,dest,port);return y+Math.Max(124,Blueprint.Rows(read)*24+68);
  }
  foreach(var ev in g["events"].AsArray()){
   int from=d.Nodes.Count;
   string mode=ev["on"].Str(),purpose=ev["tag"].Str(),refId=ev["ref"].Str();
   string t=Kind(mode,ev);
   string title=Parts[t].Title+(purpose!=""?" · "+purpose:"")+(refId!=""?" · "+SelectName(refId):"");
   var entry=Node(ev["node"].Str(),t,purpose!=""?purpose:refId!=""?SelectName(refId):null,330,yy);
   entry.Key=purpose;
   Target(entry,refId,"ref",30,yy);
   var prev=entry;double x=entry.X, bottom=yy+165;
   foreach(var a in ev["actions"].AsArray()){
    string op=a["op"].Str(),key=a["key"].Str();
    string type=Kind(op,a);
    string label=op=="stage"?a["name"].Str():op=="share"?"共用屏障":Timer(type)||type is "enemyAdd" or "enemySet"?key:
     a["ref"]!=null?SelectName(a["ref"].Str()):null;
    var n=Node(a["node"].Str(),type,label,x+=342,yy);
    Wire(prev,"then",n,"in");prev=n;
    n.Key=key;
    Target(n,a["ref"].Str(),"ref",x-57,yy+190+Math.Max(0,Blueprint.Rows(n)-4)*23);
    if(op=="share")Target(n,key,"owner",x-57,yy+275);
    bottom=Math.Max(bottom,yy+302+Math.Max(0,Blueprint.Rows(n)-4)*23);
    if(type=="sceneWard"){
     var ward=a["ward"];
     n.Overrides["base"]=Array.IndexOf(BaseElements,key);
     n.Overrides["frozen"]=ward["breakFrozen"].Yes()?1:0;
     n.Overrides["armor"]=ward["armor"].Yes()?1:0;
     n.Overrides["stellar"]=ward["stellar"].D();
     foreach(var element in Elements)n.Overrides[element]=ward["rates"][element].D();
    }
    if(a["value"] is {} expr){
     if(expr["op"].Str()=="literal"&&op!="require")n.Value=expr["value"].D();
     else bottom=Formula(expr,n,"value",x-306,bottom);
    }
   }
   d.Enemy.Mounts.Add(new(){Name=title,Id="part_"+entry.Id,Members=d.Nodes.Skip(from).Select(n=>n.Id).ToList()});
   yy=bottom+110;
  }
  EnemyArrangement.Generate(d.Nodes);
  if(actions&&data["profiles"] is Arr profiles)
   EnemyActions.Append(d,profiles,30,d.Nodes.Max(n=>n.Y+Blueprint.NodeHeight(n))+148);
  return d;
 }
}
