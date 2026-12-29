namespace Rotation;

// Source locations belong to one frozen run. A name, package id or node id
// alone never proves that the editor is showing the program that executed.
sealed class TraceSource(string key,J info,J snapshot){
 internal readonly string Key=key;
 internal string Id=>info?["id"].Str()??"";
 internal string Who=>info?["who"].Str()??"";
 internal string Slot=>info?["passive"].Str() is {Length:>0} p?p:info?["slot"].Str()??"";
 internal string Mount=>info?["mount"].Str()??"";
 internal string Name=>info?["name"].Str()??"";
 internal int Revision=>info?["revision"].I()??0;
 internal J Bound=>snapshot;
 internal Arr Overrides=>info?["overrides"] as Arr;
 // Older character snapshots were compiled to literals. Recreate the exact
 // representation stored in the trace, then compare the entire program.
 static bool PublicMarkers(J x)=>x switch {
   Obj map=>map.ContainsKey("inputId")||map.ContainsKey("settingId")||map.Any(kv=>PublicMarkers(kv.Value)),
   Arr a=>a.Any(PublicMarkers),_=>false
 };
 internal bool Setup=>info?["source"] is Arr;
 internal bool Move=>info?["kind"].Str()=="move";
 internal string Label=>Name+(Slot==""?"":" · "+Slot)+(Revision==0?"":"  r"+Revision);
 internal string Reason="未找到对应源图，显示本次执行路径";
 internal BlueprintDoc Document;
 internal Dictionary<string,CodeLocation> Marks=[];
 readonly Dictionary<string,CodeLocation> cache=[];
 internal CodeLocation Locate(string path,string node,string port,string group,string block){
   if(Document==null)return null;
   if(!cache.TryGetValue(path,out var location)){
     string test=path;
     while(test.Length>0&&!Marks.TryGetValue(test,out location)){
       int i=Math.Max(test.LastIndexOf('.'),test.LastIndexOf('['));
       if(i<0)break;
       test=test[..i];
     }
     cache[path]=location;
   }
   // An entry can point at an enclosing item while carrying a more exact
   // runtime node (e.g. command or event listener). Only accept real ids.
   if(node!=""&&node!=location?.Node&&Document.Nodes.Any(x=>x.Id==node)&&location?.Call==null&&location?.Group==null)
     return new(node,port,null,null,block);
   return location??(block!=""?new(block,port,null,group,block):null);
 }
 internal bool Accept(BlueprintDoc doc,out IrResult ir){
   ir=null;
   if(doc==null||snapshot==null)return false;
   if(Setup&&(doc.Gear==null||doc.Gear.Id!=Id||doc.Gear.Revision!=Revision))return false;
   if(Move&&doc.Kind!="skill"||(info?["kind"].Str()=="enemy")!=(doc.Kind=="enemy"))return false;
   if(!Move&&!Setup&&snapshot["id"].Str()!=doc.Id)return false;
   bool shell=Setup&&doc.Nodes.Count==0&&doc.Links.Count==0&&(doc.Kind!="modifier"||doc.Gear.Modifiers.Count>0);
   bool expose=Setup||(Move||info?["passive"]!=null)&&PublicMarkers(snapshot);
   ir=doc.Kind=="enemy"?EnemyGraph.Compile(doc):shell?new IrResult{Spec=new Obj()}:doc.Kind=="skill"?SkillIr.Compile(doc,exposeInputs:expose):BlueprintIr.Compile(doc,expose);
   if(!ir.Ok)return false;
   var body=ir.Spec;
   if(Setup){body["id"]=doc.Gear.Id;body["name"]=doc.Name;}
   return J.DeepEquals(Move?body["character"]:body,snapshot);
 }
 internal bool Match(BlueprintDoc doc){
   if(!Accept(doc,out var compiled)){
     Reason="源图版本或编译结果不匹配，保留本次执行路径";return false;
   }
   Document=doc;Marks=compiled.Sources();cache.Clear();Reason="";
   return true;
 }
 internal BlueprintDoc Graph(CodeLocation location){
   if(Document==null||location==null)return Document;
   if(location.Group!=null&&Document.Groups.FirstOrDefault(g=>g.Id==location.Group) is {} group)
     return new(){Id=group.Id,Name=group.Name,Nodes=group.Nodes,Links=group.Links,Panels=group.Panels,Kind=Document.Kind};
   if(location.Call!=null&&Document.Nodes.FirstOrDefault(n=>n.Id==location.Call)?.Formula is {} body)return body;
   return Document;
 }
}

sealed class TraceSources {
 internal readonly Dictionary<string,TraceSource> Assets=[];
 internal readonly RuleBook Formula;
 readonly Dictionary<string,BlueprintDoc> projections=[];
 internal TraceSources(J plan,J trace,J catalog,J definitions=null){
   if(plan["rules"]?["package"]?["source"] is J rules&&trace["ruleHash"].Str()!="")
     Formula=RuleBook.Frozen(rules,catalog);
   foreach(var (key,info) in trace["assets"].Pairs()){
     if(definitions!=null){
       var frozen=definitions[key];
       var entry=new TraceSource(key,info,frozen?["program"]);
       if(frozen?["graph"] is J graph){
         try{entry.Match(Blueprint.Parse(graph.ToJsonString()));}
         catch(Exception){entry.Reason="源图与当前编辑器不兼容，保留已记录的执行路径";}
       }
       Assets.Add(key,entry);continue;
     }
     if(info["kind"].Str()=="enemy"){
       var act=EnemyLibrary.OverlayOf(plan);
       var pkg=act?["program"]?["id"].Str()==info["id"].Str()?act:plan["enemyBlueprint"];
       var target=Assets[key]=new(key,info,pkg?["program"]);
       try{if(pkg?["source"] is J source)target.Match(Blueprint.Parse(source.ToJsonString()));}
       catch(Exception){target.Reason="敌人图不兼容，显示本次执行路径";}
       continue;
     }
     var avatar=plan["team"].AsArray().FirstOrDefault(v=>v["id"].Str()==info["who"].Str())?["avatar"];
     J spec=null;
     if(info["source"] is Arr parts){
       J gear=plan;
       foreach(var part in parts)gear=gear is Arr?gear.At(part.I()):gear?[part.Str()];
       spec=gear?["spec"];
     }else if(info["passive"] is J slot)spec=avatar?["passives"]?[slot.Str()];
     else if(info["kind"].Str()=="move"){
       string id=info["slot"].Str();
       spec=avatar?["moves"]?[id]?["graph"]??avatar?["traits"]?[id];
     }else spec=(plan["blueprints"] as Arr)?.FirstOrDefault(x=>x["who"].Str()==info["who"].Str()&&x["kind"].Str()==info["kind"].Str())?["spec"];
     Assets[key]=new(key,info,spec);
   }
 }
 internal BlueprintDoc RuleDoc(string group){
   if(Formula==null||group=="")return null;
   if(!projections.TryGetValue(group,out var doc)&&RuleBook.Find(Formula.Doc,"groups",group) is {} definition){
     doc=new RuleGraph(Formula,definition).Project();
     projections.Add(group,doc);
   }
   return doc;
 }
 internal void Inspect(J document){
   if(document is not Obj)return;
   var format=document["format"].Str();
   if(format==ActorLibrary.Format){
     var actor=document["actor"];
     foreach(var source in Assets.Values.Where(t=>t.Document==null&&t.Who==actor?["id"].Str()&&(t.Move||t.Key.StartsWith("item/")&&!t.Setup))){
       if(document["sources"]?[source.Slot] is not J raw)continue;
       if(source.Revision>0&&source.Revision!=actor["revision"].I()){
         source.Reason="角色包修订不一致，保留本次执行路径";continue;
       }
       source.Match(Blueprint.Parse(raw.ToJsonString()));
     }
     return;
   }
   var graph=format=="genshin-rotation/equipment"?document["graph"]:document;
   if(graph?["format"].Str()!=Blueprint.Format)return;
   foreach(var source in Assets.Values.Where(t=>!t.Move&&t.Document==null)){
     if(source.Setup?graph["gear"]?["id"].Str()!=source.Id:graph["id"].Str()!=source.Bound?["id"].Str())continue;
     source.Match(Blueprint.Parse(graph.ToJsonString()));
   }
 }
 internal void Load(string draft,CancellationToken token){
   if(Assets.Count==0)return;
   if(draft!=null)try{Inspect(J.Parse(draft));}catch(Exception e){Debug.WriteLine(e.Message);}
   // Look in the local source libraries and bundled examples only. Never
   // follow paths supplied by a combat plan or execute imported commands.
   foreach(string folder in new[]{Path.Combine(Home,"characters"),Path.Combine(Home,"mods"),Path.Combine(Home,"blueprints"),
        Path.Combine(Root,"examples","03F"),Path.Combine(Root,"examples","03G"),Path.Combine(Root,"examples","03H"),Path.Combine(Root,"examples","接口"),Path.Combine(Root,"examples","04"),Path.Combine(Root,"examples","05A"),Path.Combine(Root,"examples","05B"),Path.Combine(Root,"examples","05B1"),Path.Combine(Root,"examples","05C1"),Path.Combine(Root,"examples","05D"),Path.Combine(Root,"examples","05E1"),Path.Combine(Root,"examples","05E"),Path.Combine(Root,"examples","05F"),Path.Combine(Root,"examples","05G"),Path.Combine(Root,"examples","07"),Path.Combine(Root,"examples","修正与状态")}){
     if(!Directory.Exists(folder))continue;
     string[] files;
     try{files=Directory.GetFiles(folder,"*.json");}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
     foreach(var file in files.Order()){
       token.ThrowIfCancellationRequested();
       if(Assets.Values.All(t=>t.Document!=null))return;
       try{
         var f=new FileInfo(file);
         if(f.Length<=16777216&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint))Inspect(J.Parse(File.ReadAllText(file)));
       }catch(Exception e){Debug.WriteLine(file+" · "+e.Message);}
     }
   }
 }
}
