using static Rotation.RuleBook;
namespace Rotation;

// Every library record carries its authoring graph. A reaction also carries
// the exact custom elements needed to recompile it without the original PC.
static class ElementLibrary {
 internal const string Format="genshin-rotation/element-object",SetFormat="genshin-rotation/element-set";
 internal const string Set="elementRules",Element="element",Reaction="reaction",Folder="elements";
 internal static readonly string[] Paths=["reaction.amplify","reaction.add","reaction.strike","reaction.product"];
 internal static readonly string[] Native=["native.amplify","native.catalyze","native.transform","native.direct","native.special"];
 internal static readonly Dictionary<string,string> Builtins=new(){
   ["pyro"]="火",["hydro"]="水",["dendro"]="草",["electro"]="雷",["cryo"]="冰",["anemo"]="风",["geo"]="岩",["physical"]="物理"};
 internal static string ReactionSummary(J r,IEnumerable<J> elements){
   string Name(string k)=>Builtins.GetValueOrDefault(k)??Title(elements.FirstOrDefault(e=>Id(e)==k)) switch{""=>k,var s=>s};
   string a=Name(r["trigger"].Str()),b=Name(r["aura"].Str());
   return a+(r["reverse"].Yes()?" ↔ ":" → ")+b+"   ·   优先级 "+r["priority"]+"   ·   "+(r["formula"]==null?"未挂载公式":Title(r["formula"]));
 }
 internal static bool Accepts(string k)=>k is Set or Element or Reaction;
 internal static J Source(J d)=>d?["source"];
 internal static string Kind(J d)=>d?["kind"].Str()??"";
 internal static J SetOfPlan(J p)=>p?["elementRules"]?["package"]?["source"];
 internal static string NewId(string kind)=>ID(kind switch{Set=>"matrix_",Element=>"element_",_=>"reaction_"});
 internal static bool ValidId(string s)=>Regex.IsMatch(s??"",@"\A[a-zA-Z_][a-zA-Z0-9_.-]{0,95}\z");
 internal static string Color(J e)=>Regex.IsMatch(e?["color"].Str()??"",@"\A#[A-Fa-f0-9]{6}\z")?e["color"].Str():Blue;
 internal static string FileName(string kind,string id,bool draft=false){
   if(!Accepts(kind)||!ValidId(id))throw new InvalidDataException("元素库对象的类型或编号无效。");
   return (draft?"draft-":"object-")+kind+"-"+id+".json";
 }
 internal static string FileOf(string home,J d,bool draft=false)=>Path.Combine(home,Folder,FileName(Kind(d),Id(Source(d)),draft));
 internal static Task<J> Tool(string op,string key=null,J data=null,J inputs=null){
   var req=new Obj{["op"]=op};
   if(key!=null)req[key]=data.Copy();
   if(inputs!=null)req["inputs"]=inputs.Copy();
   return Bridge("rules",null,new Obj{["request"]=req});
 }
 static Task<J> catalog;
 internal static async Task<J> Catalog(){
   catalog??=Tool("element-catalog");
   try{return await catalog;}catch{catalog=null;throw;}
 }
 internal static J Template(J tools,string path)=>tools["templates"][path]?.Copy()??throw new InvalidDataException("没有匹配的公式模板。");
 internal static string Caption(J tools,string path)=>tools?["specs"]?[path]?["name"].Str()??path;
 internal static J Wrap(string kind,J source,IEnumerable<J> dependencies=null)=>new Obj{
   ["format"]=Format,["version"]=1,["kind"]=kind,["source"]=source.Copy(),
   ["elements"]=new Arr((dependencies??[]).Select(x=>x.Copy()).ToArray())};
 internal static J BlankSet(J tools)=>new Obj{
   ["id"]=NewId(Set),["name"]="新元素规则集",["format"]=SetFormat,["version"]=1,["revision"]=1,["budget"]=512,
   ["elements"]=new Arr(),["reactions"]=new Arr(),["routes"]=new Arr(),["native"]=new Arr(),["flow"]=tools["matrixFirst"].Copy()};
 internal static J Create(string home,J tools,string kind){
   var local=new ModCatalog(home).Items;
   var elems=local.Where(e=>e.Kind==Element&&e.State==ModState.Published).Select(e=>e.Source).ToList();
   if(kind is "example" or "original"){
     var example=Wrap(Set,tools[kind]);
     return local.Any(e=>e.Kind==Set&&e.Id==Id(Source(example)))?CopyObject(example):example;
   }
   if(kind==Set)return Wrap(Set,BlankSet(tools));
   if(kind==Element)return Wrap(Element,NewElement(elems));
   if(kind!=Reaction)throw new InvalidDataException("未知的对象类型。");
   var r=NewReaction("pyro",elems.Count>0?Id(elems[0]):"hydro");
   return Wrap(Reaction,r,elems.Take(1));
 }
 internal static int NextCode(IEnumerable<J> existing){
   var used=existing.Select(x=>x["code"].I()).ToHashSet();
   return Enumerable.Range(100,9900).First(n=>!used.Contains(n));
 }
 internal static J NewElement(IEnumerable<J> existing)=>new Obj{
   ["id"]=NewId(Element),["name"]="新元素",["revision"]=1,["color"]="#7ADACD",["code"]=NextCode(existing),
   ["resistance"]=.1,["cooldown"]=0};
 internal static J NewReaction(string trigger,string aura,int priority=10)=>new Obj{
   ["id"]=NewId(Reaction),["name"]="新反应",["revision"]=1,["trigger"]=trigger,["aura"]=aura,["priority"]=priority,
   ["reverse"]=false,["path"]=Paths[0]};
 internal static void SwitchFormula(J r,string path,J tools){
   if(!Paths.Contains(path))throw new InvalidDataException("请选择已支持的反应结算类型。");
   if(r["path"].Str()==path)return;
   r["path"]=path;
   if(path is "reaction.strike" or "reaction.product")r["damage"]??=r["trigger"].Str();
   else r.AsObject().Remove("damage");
   if(path=="reaction.product")r["delay"]=30;else r.AsObject().Remove("delay");
   if(r["formula"]!=null)r["formula"]=Template(tools,path);
 }
 internal static IEnumerable<string> Uses(J r)=>new[]{r["trigger"].Str(),r["aura"].Str(),r["damage"].Str()}.Where(x=>x!="").Distinct();
 internal static J CopyObject(J data){
   var result=Wrap(Kind(data),Source(data),List(data,"elements"));
   var o=Source(result);o["id"]=NewId(Kind(result));o["revision"]=1;
   string s=Title(o);o["name"]=s[..Math.Min(85,s.Length)]+" · 副本";
   return result;
 }
 internal static void Check(J data){
   var k=Kind(data);var src=Source(data);
   if(!Accepts(k)||data?["format"].Str()!=Format||data["version"].I()!=1||!ValidId(Id(src))||src["revision"].I()<1)
     throw new InvalidDataException("元素库包不完整或版本不兼容。");
   if(k==Set&&(src["format"].Str()!=SetFormat||src["version"].I()!=1||new[]{"elements","reactions","routes","native","flow"}.Any(key=>src[key] is not Arr)))
     throw new InvalidDataException("元素规则集缺少对象表或战斗流程。");
   if(k==Set&&src["original"] is {} original&&(original is not Obj||new[]{"elements","reactions","products"}.Any(key=>original[key] is not Arr)))
     throw new InvalidDataException("原版规则缺少元素、反应或产物表。");
   if(k==Reaction&&data["elements"] is not Arr)throw new InvalidDataException("反应缺少依赖快照。");
 }
 internal static J AsSet(J data,J tools){
   Check(data);var src=Source(data);
   if(Kind(data)==Set)return src.Copy();
   var result=BlankSet(tools);result["id"]="validation."+Id(src)[..Math.Min(Id(src).Length,80)];
   if(Kind(data)==Element)result["elements"].AsArray().Add(src.Copy());
   else{
     result["elements"]=data["elements"].Copy();
     result["reactions"].AsArray().Add(src.Copy());
   }
   return result;
 }
 internal static async Task<J> Compile(J data){
   var set=AsSet(data,await Catalog());
   return await Tool("element-pack","set",set);
 }
 internal static J Binding(J pkg,string mode,bool trace=true)=>new Obj{
   ["mode"]=mode,["trace"]=trace,["package"]=pkg.Copy()};
 internal static async Task<J> Published(J data){
   Check(data);
   if(Kind(data)!=Set)throw new InvalidDataException("请将元素和反应挂入元素规则集后再应用。");
   var pkg=new Obj{["source"]=Source(data).Copy(),["hash"]=data["hash"].Copy(),["order"]=data["order"].Copy(),["code"]=data["code"].Copy()};
   await Tool("element-verify","elements",Binding(pkg,"local"));
   return pkg;
 }
 internal static string SaveDraft(string home,J data){
   Check(data);
   var draft=Wrap(Kind(data),Source(data),List(data,"elements"));
   var file=FileOf(home,draft,true);
   if(File.Exists(file)&&Id(Source(J.Parse(File.ReadAllText(file))))!=Id(Source(draft)))throw new InvalidDataException("编号与现有草稿文件冲突。");
   Directory.CreateDirectory(Path.GetDirectoryName(file));Atomic(file,draft.ToJsonString(Pretty));return file;
 }
 internal static async Task<ModEntry> Publish(string home,J data){
   Check(data);
   var k=Kind(data);var src=Source(data);
   var file=FileOf(home,data);
   var prior=File.Exists(file)?ModCatalog.Read(Folder,file,J.Parse(File.ReadAllText(file))):null;
   if(prior!=null&&(prior.Id!=Id(src)||prior.Revision!=src["revision"].I()))
     throw new InvalidDataException("库中已存在其他修订，请刷新并选择继续编辑或保存副本。");
   var next=Wrap(k,src,List(data,"elements"));
   string dir=Path.GetDirectoryName(file);
   int last=Math.Max(prior?.Revision??0,ModStorage.LastRevision(dir,k,Id(src)));
   Source(next)["revision"]=Math.Max(checked(last+1),src["revision"].I());
   var compiled=await Compile(next);
   if(k==Set){
    next["source"]=compiled["source"].Copy();
    foreach(var key in new[]{"hash","code","order"})next[key]=compiled[key].Copy();
   }
   using var releaseGate=ReleaseStore.Enter();
   if(prior!=null){
    ModStorage.Verify(home,prior);
    if(prior.State==ModState.Disabled)next["enabled"]=false;
   }else if(File.Exists(file))throw new InvalidDataException("对象已在其他窗口发布，请刷新。");
   Directory.CreateDirectory(dir);
   ModStorage.Publish(file,next.ToJsonString(Pretty));
   ModStorage.ArchiveElementDraft(home,data);
   return ModCatalog.Read(Folder,file,next);
 }
 internal static async Task<string> Import(string home,J data){
   if(data?["format"].Str()==SetFormat)data=Wrap(Set,data);
   else if(data?["format"]==null&&data?["source"]?["format"].Str()==SetFormat){
      await Tool("element-verify","elements",Binding(data,"local"));data=Wrap(Set,data["source"]);
   }
   Check(data);
   if(Kind(data)==Set&&data["hash"]!=null)await Published(data);
   await Compile(data);
   if(new ModCatalog(home).Items.Any(e=>e.Kind==Kind(data)&&e.Id==Id(Source(data))))data=CopyObject(data);
   return SaveDraft(home,data);
 }
}
