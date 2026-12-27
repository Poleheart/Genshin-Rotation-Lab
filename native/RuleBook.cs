namespace Rotation;

// The source is also the portable form. The compiler validates it again on
// load. All views of the book share one history, but keep separate viewports.
sealed partial class RuleBook {
  internal static string ID(string prefix)=>prefix+Guid.NewGuid().ToString("N");
  internal static string Id(J obj)=>obj?["id"].Str()??"";
  internal static string Title(J obj)=>obj?["name"].Str()??"";
  internal static List<J> List(J obj,string name)=>(obj?[name] as Arr)?.ToList()??[];
  internal static J Find(J obj,string name,string id)=>List(obj,name).FirstOrDefault(v=>Id(v)==id);
  internal static IEnumerable<J> Nodes(J doc)=>List(doc,"groups").SelectMany(v=>List(v,"nodes"));
  internal static J Owner(J doc,string id)=>List(doc,"groups").FirstOrDefault(v=>Find(v,"nodes",id)!=null);
  internal static J Node(J doc,string id)=>Nodes(doc).FirstOrDefault(x=>Id(x)==id);
  internal static string[] Wires(J n)=>List(n,"args").Select(x=>x.Str()).ToArray();
  internal static string Ref(J n)=>n?["ref"].Str()??"";
  internal static string Op(J n)=>n?["op"].Str()??"";
  internal static J Resolve(J d,string id)=>Find(d,"groups",id)??Find(d,"ports",id)??Find(d,"attributes",id)??Node(d,id);
  internal static string SetOf(J d,string id)=>Find(d,"groups",id)!=null?"groups":Find(d,"ports",id)!=null?"ports":Find(d,"attributes",id)!=null?"attributes":"nodes";
  internal static J Step(J d)=>d?["steps"]?.At(0);
  internal static IEnumerable<J> Uses(J d,string id){
    foreach(var n in Nodes(d))
     if(Op(n)!="input"&&Ref(n)==id||RuleGraph.Edges(n).Any(e=>RuleGraph.Base(e.Source)==id))yield return n;
    foreach(var g in List(d,"groups"))if(RuleGraph.Outputs(g).Any(x=>RuleGraph.Base(x.Wire)==id))yield return g;
    var t=Step(d);if(t!=null&&(t["crit"].Str()==id||t["output"].Str()==id||t["aux"].Str()==id))yield return t;
  }
  internal static J CloneDefinition(J source){
    var d=source.Copy();
    d["name"]=Title(source)+" · 副本";d["id"]=ID("rules_");d["revision"]=1;
    var map=new Dictionary<string,string>();
    foreach(var kind in new[]{"groups","attributes","ports"}){
      foreach(var o in List(d,kind)){
        if(kind=="ports"&&o["public"].Yes())continue;
        map[Id(o)]=ID(kind[..1]);
      }
    }
    foreach(var n in Nodes(d))map[Id(n)]=ID("n");
    foreach(var g in List(d,"groups"))foreach(var e in List(g,"results"))map[Id(e)]=ID("o");
    void Replace(J obj,string field){
      if(map.TryGetValue(obj[field].Str(),out var id))obj[field]=id;
    }
    foreach(var kind in new[]{"attributes","ports"})foreach(var o in List(d,kind))Replace(o,"id");
    foreach(var g in List(d,"groups")){
      Replace(g,"id");
      RuleGraph.RemapGroup(g,map,false);
    }
    Replace(Step(d),"output");Replace(Step(d),"crit");Replace(Step(d),"aux");
    return d;
  }
  internal static Task<J> Tool(string op,J source=null,J frozen=null,J binding=null,CancellationToken token=default){
    var request=new Obj{["op"]=op};
    if(source!=null)request["source"]=source.Copy();
    if(frozen!=null)request["frozen"]=frozen.Copy();
    if(binding!=null)request["binding"]=binding.Copy();
    return Bridge("rules",null,new Obj{["request"]=request},token);
  }
  internal static J Portable(J pkg){
    var clean=pkg.Copy();clean.AsObject().Remove("enabled");return clean;
  }
  internal static Obj Binding(J pkg,string mode="compare",bool trace=true)=>
    new(){["mode"]=mode,["package"]=Portable(pkg),["trace"]=trace,["steps"]=new Arr("direct.damage")};
  readonly string dir;
  const string Pattern=@"\A[a-zA-Z_][a-zA-Z0-9_.-]{0,95}\z";
  // An imported ID such as "ice.1.rule" would collide with the published
  // file for rule "draft-ice" v1. The separator ~ is outside the ID alphabet.
  internal static string DraftName(string id){
    if(!Regex.IsMatch(id??"",Pattern))throw new InvalidDataException("规则集编号无效。");
    return "draft-"+id+(id.EndsWith(".rule",StringComparison.OrdinalIgnoreCase)?"~":"")+".json";
  }
  internal string DraftFile(string id){
    var name=DraftName(id);
    string old=Path.Combine(dir,"draft.json");
    if(File.Exists(old)){
      try{if(Id(J.Parse(File.ReadAllText(old)))==id)return old;}catch(JsonException){}
    }
    return Path.Combine(dir,name);
  }
  readonly List<string> undo=[],redo=[];
  internal J Doc {get;private set;}
  internal J Catalog {get;private set;}
  internal J Compiled {get;private set;}
  internal J Template=>Catalog?["template"];
  internal int Version{get;private set;}
  internal string Notice {get;private set;}="";
  internal bool Dirty {get;private set;}
  internal event Action Changed;
  Task startup;
  readonly CancellationToken lifetime;
  internal RuleBook(string home,CancellationToken token=default){
    lifetime=token;
    dir=Path.Combine(home,"rules");
  }
  // A replay must never replace the active rules draft or its undo stack.
  internal static RuleBook Frozen(J source,J catalog)=>new(Home){Doc=source,Catalog=catalog};
  internal Task Start()=>startup??=Initialize();
  async Task Initialize(){
    Catalog=await Tool("catalog",token:lifetime);
    J d=null;
    if(Directory.Exists(dir))foreach(var file in new DirectoryInfo(dir).EnumerateFiles("draft*.json")
       .Where(x=>x.Name=="draft.json"||x.Name.StartsWith("draft-")&&!x.Name.EndsWith(".rule.json")).OrderByDescending(x=>x.LastWriteTimeUtc)){
      try{
        var saved=J.Parse(File.ReadAllText(file.FullName));CheckShape(saved);
        if(file.Name!="draft.json"&&file.Name!=DraftName(Id(saved)))throw new InvalidDataException("草稿编号与文件名不匹配。");
        d=saved;break;
      }catch(Exception e){Notice="已跳过无法读取的草稿 "+file.Name+" · "+e.Message;}
    }
    Doc=d??CloneDefinition(Template);
    Dirty=true;
  }
  static void CheckShape(J d){
    if(!Regex.IsMatch(Id(d),Pattern)||d?["format"].Str()!="genshin-rotation/rules"||d["version"].I()!=1||d["groups"] is not Arr groups||groups.Count==0||Step(d)==null||
       d["attributes"] is not Arr||d["ports"] is not Arr||groups.Any(g=>g["nodes"] is not Arr))
       throw new InvalidDataException("规则源图不完整或版本不兼容。");
  }
  internal void SaveDraft(){
    if(Doc==null||Embedded)return;
    try{StoreDraft(Doc);}
    catch(Exception e){Notice="保存草稿失败 · "+e.Message;}
  }
  internal string StoreDraft(J source){
    CheckShape(source);var path=DraftFile(Id(source));
    if(File.Exists(path)&&Id(J.Parse(File.ReadAllText(path)))!=Id(source))
      throw new InvalidDataException("另一份规则已使用此草稿路径，请先另存副本。");
    Atomic(path,source.ToJsonString(Pretty));return path;
  }
  internal void Detached(string id){
    if(Doc==null||Id(Doc)!=id)return;
    Doc=CloneDefinition(Template);undo.Clear();redo.Clear();
    Version++;Compiled=null;Dirty=true;Notice="草稿已移入回收站。";Changed?.Invoke();
  }
  static void Push(List<string> stack,string data){if(stack.Count>=96)stack.RemoveAt(0);stack.Add(data);}
  void Notify(){
    Version++;Compiled=null;Dirty=true;Notice="";SaveDraft();Changed?.Invoke();
  }
  internal void Edit(Action update){
    var before=Doc.ToJsonString();
    try{update();}catch{Doc=J.Parse(before);throw;}
    if(before==Doc.ToJsonString())return;
    Push(undo,before);redo.Clear();Notify();
  }
  internal void Open(J source){
    CheckShape(source);Edit(()=>Doc=source.Copy());
  }
  internal void History(bool back){
    var from=back?undo:redo;var to=back?redo:undo;
    if(from.Count==0)return;
    Push(to,Doc.ToJsonString());Doc=J.Parse(from[^1]);from.RemoveAt(from.Count-1);Notify();
  }
  internal void Link(string group,string src,string to,int port){
    var g=Find(Doc,"groups",group);var target=Find(g,"nodes",to);
    if(target==null||src!=""&&Find(g,"nodes",RuleGraph.Base(src))==null||port<0||port>=FormulaNames.Arity(Op(target)))return;
    Edit(()=>{
       var a=target["args"] as Arr;
       if(a==null){a=new();target["args"]=a;}
       while(a.Count<FormulaNames.Arity(Op(target)))a.Add("");
       a[port]=src;
    });
  }
  internal void Delete(string id){
    var kind=SetOf(Doc,id);var item=Resolve(Doc,id);
    if(item==null)return;
    var parent=kind=="nodes"?Owner(Doc,id):Doc;
    if(kind=="groups"&&List(Doc,"groups").Count<2)throw new InvalidOperationException("需保留至少一个公式组。");
    Edit(()=>{
      parent[kind].AsArray().Remove(item);
      if(kind=="nodes"){
        RuleGraph.Rewrite(parent,wire=>RuleGraph.Base(wire)==id?"":wire);
        if(Op(item)=="param")foreach(var call in Nodes(Doc).Where(t=>Op(t)=="call"&&Ref(t)==Id(parent)))
          foreach(var k in new[]{"bind","defaults"})(call[k] as Obj)?.Remove(id);
      }
      // Other references remain explicitly unresolved. Names never rebind.
    });
  }
  internal void Reorder(string kind,string src,string to){
    if(src==to||kind=="nodes")return;
    var from=Find(Doc,kind,src);var target=Find(Doc,kind,to);
    if(from==null||target==null)return;
    var a=Doc[kind].AsArray();int index=a.IndexOf(target);
    Edit(()=>{a.Remove(from);a.Insert(index,from);});
  }
  internal J Duplicate(string id){
    var kind=SetOf(Doc,id);var item=Resolve(Doc,id);
    if(item==null)return null;
    var dst=item.Copy();dst["id"]=ID(kind[..1]);dst["name"]=Title(item)+" · 副本";
    var parent=kind=="nodes"?Owner(Doc,id):Doc;
    if(kind=="groups"){
      var nodes=List(dst,"nodes");var map=nodes.ToDictionary(Id,n=>ID("n"));
      foreach(var e in List(dst,"results"))map[Id(e)]=ID("o");
      RuleGraph.RemapGroup(dst,map,true);
    }
    if(kind=="nodes"){
      dst.AsObject().Remove("probe");dst["x"]=dst["x"].D()+40;dst["y"]=dst["y"].D()+120;
    }
    Edit(()=>parent[kind].AsArray().Add(dst));
    return dst;
  }
  internal async Task<J> Compile(){
    if(Compiled!=null)return Compiled;
    int v=Version;var pkg=await Tool(Embedded?"element-compile":"compile",Doc,token:lifetime);
    if(v!=Version)throw new OperationCanceledException("编译时草稿已更改，请重新校验。");
    Compiled=pkg;return pkg;
  }
  internal IEnumerable<(string Path,J Package)> Library(bool includeDisabled=false){
    if(!Directory.Exists(dir))yield break;
    foreach(var file in new DirectoryInfo(dir).EnumerateFiles("*.rule.json").OrderByDescending(f=>f.LastWriteTimeUtc)){
      J j;try{j=J.Parse(File.ReadAllText(file.FullName));CheckShape(j["source"]);}catch{continue;}
      if(includeDisabled||j["enabled"]==null||j["enabled"].Yes())yield return (file.FullName,j);
    }
  }
  internal Task<J> Publish()=>PublishSource(Doc,true);
  internal async Task<J> PublishSource(J input,bool replace=false){
    CheckShape(input);var doc=input.Copy();
    string id=Id(doc);
    int rev=Library(true).Where(x=>Id(x.Package["source"])==id).Select(x=>x.Package["source"]["revision"].I()).DefaultIfEmpty().Max();
    rev=Math.Max(rev,ModStorage.LastRevision(dir,"rules",id));
    doc["revision"]=Math.Max(checked(rev+1),doc["revision"].I(1));
    int v=Version;
    var pkg=await Tool("compile",doc,token:lifetime);
    using var releaseGate=ReleaseStore.Enter();
    if(replace&&v!=Version)throw new OperationCanceledException("草稿已修改，本次没有发布。");
    Directory.CreateDirectory(dir);
    string file=Path.Combine(dir,id+"."+doc["revision"].I()+".rule.json");
    string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{File.WriteAllText(tmp,pkg.ToJsonString(Pretty));File.Move(tmp,file);}
    finally{if(File.Exists(tmp))File.Delete(tmp);}
    if(replace){Doc=doc;Version++;Compiled=pkg;Dirty=false;SaveDraft();Changed?.Invoke();}
    return pkg;
  }
  internal async Task Import(J pkg){
    CheckShape(pkg["source"]);
    await Tool("verify",binding:Binding(pkg),token:lifetime);
    Open(pkg["source"]);
  }
}
