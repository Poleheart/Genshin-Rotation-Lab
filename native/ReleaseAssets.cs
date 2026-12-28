using System.Security.Cryptography;
namespace Rotation;

readonly record struct ReleaseKey(string Kind,string Id,int Revision) {
  internal ReleaseKey(ModEntry item):this(item.Kind,item.Id,item.Revision){}
  internal ReleaseKey(string kind,J source):this(kind,source["id"].Str(),source["revision"].I()){}
  internal static ReleaseKey Read(J j)=>new(j["kind"].Str(),j);
  internal Obj Describe()=>new(){["kind"]=Kind,["id"]=Id,["revision"]=Revision};
  public override string ToString()=>Kind+"/"+Id+"@"+Revision;
}
sealed record Released(ModEntry Item,J Runtime) {
  internal ReleaseKey Key=>new(Item);
}
static partial class ReleaseCodec {
  internal const string Format="genshin-rotation/release";
  internal const string Rules="genshin-rotation/rules";
  internal const string Equipment="genshin-rotation/equipment";
  internal const int MaxObjects=2048;
  internal static readonly string[] Capabilities=["source-v2","blueprint-ir-v1","rules-v1","elements-v1","release-proof-v1"];
  static string Hex(byte[] bytes)=>Convert.ToHexStringLower(bytes);
  internal static string Digest(J value,bool omitSeal=false){
    // Keep author-defined array order. Neither formatting nor field order
    // changes the content identity of the same JSON tree.
    using var buffer=new MemoryStream();
    using(var writer=new Utf8JsonWriter(buffer)){
      void Visit(J n){
        if(n is Obj obj){
          writer.WriteStartObject();
          foreach(var (key,v) in obj.OrderBy(x=>x.Key,StringComparer.Ordinal)){
            if(omitSeal&&ReferenceEquals(n,value)&&key=="sha256")continue;
            writer.WritePropertyName(key);Visit(v);
          }
          writer.WriteEndObject();
        }else if(n is Arr a){
          writer.WriteStartArray();
          foreach(var item in a)Visit(item);
          writer.WriteEndArray();
        }else if(n==null)writer.WriteNullValue();
        else n.WriteTo(writer);
      }
      Visit(value);
    }
    return Hex(SHA256.HashData(buffer.GetBuffer().AsSpan(0,checked((int)buffer.Length))));
  }
  static string FileHash(string path){
    using var file=File.OpenRead(path);
    return Hex(SHA256.HashData(file));
  }
  internal static Obj EnvironmentId(){
    var core=new Obj();
    foreach(string path in Directory.GetFiles(Path.Combine(Root,"core")).Where(p=>Path.GetExtension(p) is ".js" or ".cjs" or ".json"))
      core[Path.GetFileName(path)]=FileHash(path);
    return new(){["engine"]=FileHash(Path.Combine(Root,"engine","gcsim.exe")),
      ["core"]=Digest(core),["desktop"]=FileHash(typeof(ReleaseCodec).Assembly.Location),
      ["node"]=FileHash(Path.Combine(Root,"engine","js","node.exe"))};
  }
  static void CheckLength(long length){
    if(length>256L*1024*1024)throw new InvalidDataException("单个发布文件超过 256 MiB，请分批导出。");
  }
  internal static J ReadFile(string path){
    CheckLength(new FileInfo(path).Length);
    return ModJson.Tree(path,unique:true)??throw new InvalidDataException("空的发布文件。");
  }
  internal static JsonDocument ReadDocument(string path){
    using var input=File.OpenRead(path);
    CheckLength(input.Length);
    JsonDocumentOptions options=new(){AllowDuplicateProperties=false};
    return ModJson.Legacy(input) is string text?JsonDocument.Parse(text,options):JsonDocument.Parse(input,options);
  }
  // Derive every destination from the typed identity. Neither an export
  // filename nor a user-supplied path is a registration target.
  internal static ModEntry Describe(string home,J data){
    string section,leaf;
    switch(data?["format"].Str()){
      case Equipment:
        section="mods";leaf=data["graph"]?["gear"]?["id"]+".json";break;
      case ActorLibrary.Format:
        section="characters";leaf=data["actor"]?["id"]+".json";break;
      case EnemyLibrary.Format:
        section="enemies";
        string boss=RuleBook.Id(data["source"]);
        if(!Regex.IsMatch(boss??"",@"\A[a-zA-Z0-9_-]{1,64}\z"))throw new InvalidDataException("怪物编号无效。");
        leaf="enemy-"+boss+".json";break;
      case ElementLibrary.Format:
        section=ElementLibrary.Folder;
        leaf=ElementLibrary.FileName(ElementLibrary.Kind(data),RuleBook.Id(data["source"]));break;
      case "" when (data["source"]?["format"].Str()==Rules):
        section="rules";
        string id=RuleBook.Id(data["source"]);
        RuleBook.DraftName(id);
        if(Regex.IsMatch(id,@"^(?:con|prn|aux|nul|com[0-9]|lpt[0-9])(?:\.|$)",RegexOptions.IgnoreCase))
          throw new InvalidDataException("规则编号与保留文件名冲突。");
        leaf=id+"."+data["source"]["revision"].I()+".rule.json";break;
      default:throw new InvalidDataException("无法识别这个发布对象，请检查文件格式和版本。");
    }
    if(Path.GetFileName(leaf)!=leaf||leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
      throw new InvalidDataException("对象编号中含有非法文件名字符。");
    var entry=ModCatalog.Read(section,Path.Combine(Path.GetFullPath(home),section,leaf),data);
    if(!entry.Registered||entry.Revision is <=0 or int.MaxValue)throw new InvalidDataException("发布修订无效。");
    if(data["enabled"] is {} state&&state.GetValueKind() is not (JsonValueKind.False or JsonValueKind.True))
      throw new InvalidDataException("对象启停状态无效。");
    return entry;
  }
  internal static J Portable(ModEntry entry){
    var body=RuleBook.Portable(entry.Data);
    if(entry.Kind=="actor"||entry.Equipment)body["enabled"]=true;
    return body;
  }
  internal static async Task<Released> Compile(string home,J data,J db,bool regenerate=false,ReleaseActorCache actorCache=null){
    var item=Describe(home,data);
    J runtime;
    try{
      if(item.Equipment){
        var gear=data.Deserialize<GearPackage>(GearDefinition.Options);
        gear.Compile(db);runtime=gear.Snapshot;
      }else if(item.Kind=="actor"){
        var member=actorCache!=null?await actorCache.Compile(data):await ActorLibrary.Compile(data);
        runtime=member["avatar"];
      }else if(item.Kind=="enemy"){
        if(regenerate){
          var compiled=EnemyLibrary.Package(Blueprint.Parse(item.Source.ToJsonString()),item.Revision);
          data["program"]=compiled["program"].Copy();
        }else EnemyLibrary.Unpack(data);
        runtime=data["program"];
      }else if(item.Kind=="rules"){
        var compiled=await RuleBook.Tool("compile",item.Source);
        if(regenerate){
          foreach(var key in new[]{"source","hash","code"})data[key]=compiled[key].Copy();
        }else await RuleBook.Tool("verify",binding:RuleBook.Binding(data));
        runtime=RuleBook.Portable(data);
      }else{
        var compiled=await ElementLibrary.Compile(data);
        if(item.Kind==ElementLibrary.Set){
          if(regenerate)foreach(var key in new[]{"source","hash","code","order"})data[key]=compiled[key].Copy();
          runtime=await ElementLibrary.Published(data);
        }else runtime=item.Source;
      }
      return new(Describe(home,data),runtime??throw new InvalidDataException("编译没有返回有效快照。"));
    }catch(Exception e){throw new InvalidDataException(item.Type+"「"+item.Name+"」"+item.Version+" · "+e.Message,e);}
  }
}
