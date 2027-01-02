using System.IO.Compression;
namespace Rotation;

// 目录、快照和版本标识均在本机生成，导入的编号不参与路径构造。
sealed record InventoryProfile(string Id,string Uid,string Name,string Revision,string Head,int Count,string Updated);
sealed record InventorySnapshot(InventoryProfile Profile,Obj State,Arr History,Obj Batch,bool Pending=false){
 public Arr Items=>State["items"].AsArray();
 public Obj ForBridge()=>State.Copy().AsObject();
}
static class InventoryStore {
 public const int Version=1;
 static string Folder=>Path.Combine(Home,"inventory");
 static string NewId()=>Guid.NewGuid().ToString("N");
 static string KnownId(string id)=>Regex.IsMatch(id??"",@"\A[a-f0-9]{32}\z")?id:throw new InvalidDataException("本机背包编号无效。");
 static string DirectoryOf(string id)=>Path.Combine(Folder,KnownId(id));
 static string Header(string id)=>Path.Combine(DirectoryOf(id),"profile.json");
 static string SnapshotPath(string id,string head)=>Path.Combine(DirectoryOf(id),KnownId(head)+".json.gz");
 static void Local(string path){
  if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("背包记录不能指向链接目录或文件。");
 }
 static FileStream Lock(){
  Local(Folder);Directory.CreateDirectory(Folder);
  var file=Path.Combine(Folder,".lock");Local(file);
  try{return new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
  catch(IOException e){throw new IOException("背包正在写入，请稍后重新预检。",e);}
 }
 static InventoryProfile Profile(Obj m){
  var id=KnownId(m["id"].Str());var uid=m["uid"].Str();var head=m["head"].Str();
  if(m["version"].I()!=Version||uid!=""&&!Regex.IsMatch(uid,@"\A[0-9]{9,10}\z")||m["history"] is not Arr history||head!=(history.LastOrDefault()?["id"].Str()??""))
    throw new InvalidDataException("背包版本、档案或历史不匹配。");
  if(head!="")KnownId(head);
  return new(id,uid,m["name"].Str(),KnownId(m["revision"].Str()),head,m["count"].I(),m["updated"].Str());
 }
 static Obj ReadHeader(string id){
  Local(Folder);Local(DirectoryOf(id));Local(Header(id));
  var header=J.Parse(File.ReadAllText(Header(id),Encoding.UTF8))?.AsObject()??throw new InvalidDataException("背包档案为空。");
  if(Profile(header).Id!=id)throw new InvalidDataException("背包编号与本机目录不匹配。");
  return header;
 }
 static Obj Current(InventoryProfile expected){
  var m=ReadHeader(expected.Id);
  if(Profile(m)!=expected)throw new InvalidOperationException("背包自预览后已有变化，请重新选择档案并预检。");
  return m;
 }
 public static bool Unchanged(InventoryProfile expected){
  try{return Profile(ReadHeader(expected.Id))==expected;}catch{return false;}
 }
 static Obj Blank()=>new(){{"items",new Arr()},{"receipts",new Arr()},{"updates",new Obj()}};
 static Obj ReadSnapshot(string id,string head){
  if(head=="")return new(){{"state",Blank()}};
  var path=SnapshotPath(id,head);Local(path);
  using var input=File.OpenRead(path);
  using var zip=new GZipStream(input,CompressionMode.Decompress);
  var doc=J.Parse(zip)?.AsObject();
  if(doc?["version"].I()!=Version||doc["profile"].Str()!=id||doc["id"].Str()!=head||doc["state"]?["items"] is not Arr rows||doc["batch"] is not Obj)
    throw new InvalidDataException("批次与背包档案不匹配。");
  var known=new HashSet<string>();
  foreach(var item in rows){
    if(!known.Add(KnownId(item["id"].Str()))||item["kind"].Str() is not ("characters" or "weapons" or "artifacts" or "materials"))
      throw new InvalidDataException("批次含无效或重复的本地实例。");
  }
  return doc;
 }
 static InventorySnapshot Read(Obj header){
  var profile=Profile(header);
  var doc=ReadSnapshot(profile.Id,profile.Head);
  var data=doc["state"].AsObject();
  if(data["items"].AsArray().Count!=profile.Count)throw new InvalidDataException("背包清单与记录数不符。");
  // Availability is derived from the installed simulation catalog. Keep the
  // archived document and previous batch reports intact, including rollback.
  foreach(var item in data["items"].AsArray()){
    if(item["kind"].Str()!="artifacts"||item["usable"]?.Yes()!=false)continue;
    string key=item["key"].Str();
    int star=item["star"].I(),slot=item["slot"].I(-1);
    if(slot is >=0 and <=4 &&
       (EarlySets.ThreeStar(key)&&star is >=1 and <=3 ||
        (key=="tinymiracle"||EarlySets.Crown(key)&&slot==4)&&star is 3 or 4))
      item["usable"]=true;
  }
  return new(profile,data,header["history"].AsArray(),doc["batch"] as Obj);
 }
 public static InventorySnapshot Load(string id)=>Read(ReadHeader(id));
 public static Obj History(InventoryProfile profile,string head){
  var h=Current(profile);
  if(!h["history"].AsArray().Any(row=>row["id"].Str()==head))throw new InvalidDataException("当前档案没有这次导入。");
  return ReadSnapshot(profile.Id,head);
 }
 public static List<InventoryProfile> List(Action<string> problem=null){
  var result=new List<InventoryProfile>();
  Local(Folder);if(!Directory.Exists(Folder))return result;
  foreach(var dir in Directory.EnumerateDirectories(Folder)){
    var id=Path.GetFileName(dir);
    if(!Regex.IsMatch(id,@"\A[a-f0-9]{32}\z")||!File.Exists(Header(id)))continue;
    try{result.Add(Profile(ReadHeader(id)));}
    catch(Exception e){if(problem==null)throw;problem("一个本机档案无法打开。"+e.Message);}
  }
  return result.OrderBy(p=>p.Uid).ThenBy(p=>p.Name).ThenBy(p=>p.Id).ToList();
 }
 static Obj EmptyHeader(string id,string uid,string name,string revision)=>new(){{"version",Version},{"id",id},{"uid",uid},{"name",name},{"revision",revision},{"head",""},{"count",0},{"history",new Arr()}};
 // A showcase-only account gets a bag only once its first batch is ready.
 internal static InventorySnapshot PendingBag(string uid){
  if(!Regex.IsMatch(uid??"",@"\A[0-9]{9,10}\z"))throw new InvalidDataException("请先选择有效的展柜 UID。");
  return Read(EmptyHeader(NewId(),uid,"",NewId())) with {Pending=true};
 }
 public static InventorySnapshot Create(string uid,string name){
  uid=uid?.Trim()??"";name=name?.Trim()??"";
  if(uid!=""&&!Regex.IsMatch(uid,@"\A[0-9]{9,10}\z"))throw new InvalidDataException("请输入 9 或 10 位 UID，离线档案请留空。");
  if(name.Length>42||name.Any(char.IsControl))throw new InvalidDataException("档案备注最多 42 字，不含换行或控制字符。");
  if(uid==""&&name=="")throw new InvalidDataException("请为离线档案填写一个本机名称。");
  using var gate=Lock();
  if(uid!=""&&List().Any(p=>p.Uid==uid))throw new InvalidOperationException("此 UID 已有背包，请手工选择已有档案。");
  var id=NewId();var m=EmptyHeader(id,uid,name,NewId());
  Directory.CreateDirectory(DirectoryOf(id));Atomic(Header(id),m.ToJsonString());
  return Read(m);
 }
 public static InventoryProfile Bind(InventoryProfile original,string uid){
  uid=uid?.Trim()??"";
  if(original.Uid!=""||!Regex.IsMatch(uid,@"\A[0-9]{9,10}\z"))throw new InvalidDataException("仅支持将离线档案绑定到 9 或 10 位 UID。");
  using var gate=Lock();
  var header=Current(original);
  if(List().Any(p=>p.Uid==uid))throw new InvalidOperationException("此 UID 已有背包，不能覆盖。请直接选用已有档案。");
  header["uid"]=uid;header["revision"]=NewId();header["updated"]=Time();
  Atomic(Header(original.Id),header.ToJsonString());
  return Profile(header);
 }
 static string Time()=>DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture);
 public static async Task<J> Preview(InventorySnapshot source,Arr files,Obj options,CancellationToken token){
   var opts=options.Copy().AsObject();opts["uid"]=source.Profile.Uid;
   var result=await Bridge("inventory",extra:new Obj{{"op","preview"},{"state",source.ForBridge()},{"files",files.Copy()},{"options",opts},{"time",Time()}},token:token);
   result["profile"]=source.Profile.Id;result["revision"]=source.Profile.Revision;return result;
 }
 internal static string LocalInput(string path){
   var full=Path.GetFullPath(path);
   if(!Regex.IsMatch(full,@"\A[A-Za-z]:\\")||new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Network)
     throw new InvalidDataException("请先将导出文件保存在本地磁盘。");
   // 从盘符向下逐层检查，避免通过目录链接间接访问网络共享。
   var ancestors=new Stack<string>();
   for(var dir=Path.GetDirectoryName(full);dir!=null;dir=Path.GetDirectoryName(dir))ancestors.Push(dir);
   foreach(var dir in ancestors)Local(dir);
   Local(full);
   return full;
 }
 public static Arr ReadFiles(string[] paths,CancellationToken token){
  if(paths.Length is <1 or >16)throw new InvalidDataException("一次请选择 1 至 16 个 JSON 或 CSV 文件。");
  var files=new Arr();long total=0;
  foreach(var path in paths){
   token.ThrowIfCancellationRequested();
   var full=LocalInput(path);
   if(Path.GetExtension(full).ToLowerInvariant() is not (".json" or ".csv"))throw new InvalidDataException("请选择扫描器导出的 GOOD、莫娜、原魔或材料 JSON，或使用材料 CSV。");
   using var s=new FileStream(full,FileMode.Open,FileAccess.Read,FileShare.Read);
   total+=s.Length;
   if(s.Length>16*1024*1024||total>32*1024*1024)throw new InvalidDataException("每个文件上限 16 MiB，单批总计上限 32 MiB。");
   using var text=new StreamReader(s,new UTF8Encoding(false,true),false);
   files.Add(new Obj{{"text",text.ReadToEnd()}});
  }
  return files;
 }
 // 快照写入并校验完成后才原子替换头文件，中途失败不会暴露部分批次。
 public static InventorySnapshot Commit(InventorySnapshot original,J preview,string operation="导入",CancellationToken token=default,Action beforePublish=null){
  if(preview?["state"] is not Obj state||state["items"] is not Arr items||preview["batch"]?["changes"] is not Arr changes||changes.Count==0)
    throw new InvalidOperationException("没有可提交的变化。");
  if(preview["profile"].Str()!=original.Profile.Id||preview["revision"].Str()!=original.Profile.Revision)throw new InvalidOperationException("预览与当前档案或版本不符，请重新预检。");
  token.ThrowIfCancellationRequested();
  using var gate=Lock();
  var profile=original.Profile;
  Obj m;
  if(original.Pending){
   if(profile.Uid==""||profile.Head!=""||Directory.Exists(DirectoryOf(profile.Id))||List().Any(p=>p.Uid==profile.Uid))
    throw new InvalidOperationException("该 UID 已有背包，请刷新后重新导入。");
   m=EmptyHeader(profile.Id,profile.Uid,profile.Name,profile.Revision);
  }else m=Current(profile);
  var head=NewId();var stamp=Time();var file=SnapshotPath(profile.Id,head);
  var batch=preview["batch"].Copy().AsObject();
  batch["files"]=preview["files"].Copy();batch["counts"]=preview["counts"].Copy();batch["reviewCount"]=preview["reviewCount"].I();
  var doc=new Obj{{"version",Version},{"id",head},{"profile",profile.Id},{"previous",profile.Head},{"time",stamp},
      {"state",state.Copy()},{"batch",batch}};
  var history=m["history"].AsArray();
  history.Add(new Obj{{"id",head},{"time",stamp},{"operation",operation},{"changed",changes.Count},{"review",preview["reviewCount"].I()},
    {"count",items.Count},{"sources",string.Join("、",(preview["files"] as Arr??new Arr()).Select(f=>f["source"].Str()).Distinct())}});
  m["revision"]=NewId();m["head"]=head;m["count"]=items.Count;m["updated"]=stamp;
  bool published=false,created=false;
  try{
   if(original.Pending)Directory.CreateDirectory(DirectoryOf(profile.Id));
   using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;
     using(var zip=new GZipStream(output,CompressionLevel.Fastest,true))JsonSerializer.Serialize(zip,doc);
     output.Flush(true);
   }
   var verified=Read(m);
   beforePublish?.Invoke();
   token.ThrowIfCancellationRequested();
   Atomic(Header(profile.Id),m.ToJsonString());
   published=true;
   return verified;
  }finally{
   if(created&&!published&&File.Exists(file))File.Delete(file);
   if(original.Pending&&!published&&Directory.Exists(DirectoryOf(profile.Id)))
    try{Directory.Delete(DirectoryOf(profile.Id),false);}catch(IOException){}
  }
 }
 public static InventorySnapshot Undo(InventorySnapshot current){
  using var gate=Lock();
  var h=Current(current.Profile);var history=h["history"].AsArray();
  if(history.Count==0)throw new InvalidOperationException("没有可以回退的批次。");
  history.RemoveAt(history.Count-1);
  var last=history.LastOrDefault();
  h["head"]=last?["id"].Str()??"";h["revision"]=NewId();h["count"]=last?["count"].I()??0;h["updated"]=Time();
  var prior=Read(h);
  Atomic(Header(current.Profile.Id),h.ToJsonString());
  return prior;
 }
 public static InventorySnapshot Reserve(InventorySnapshot current,string id,bool pinned,string team){
   if(team.Length>32||team.Any(char.IsControl))throw new InvalidDataException("预留队伍名最多 32 字，不能换行。");
   var state=current.ForBridge();var item=state["items"].AsArray().SingleOrDefault(x=>x["id"].Str()==id);
   if(item==null||item["kind"].Str() is not ("artifacts" or "weapons"))throw new InvalidOperationException("请选择一件已入库装备。");
   if(item["pinned"].Yes()==pinned&&item["reserve"].Str()==team)throw new InvalidOperationException("预留条件没有变化。");
   item["pinned"]=pinned;item["reserve"]=team;item["updated"]=Time();
   var edit=new Obj{{"id",id},{"status","调整预留"}};
   return Commit(current,new Obj{{"profile",current.Profile.Id},{"revision",current.Profile.Revision},{"state",state},{"batch",new Obj{{"changes",new Arr(edit)}}}},"调整预留");
 }
 public static void Delete(InventoryProfile expected){
   using var gate=Lock();Current(expected);
   var dir=DirectoryOf(expected.Id);
   // 只清理本程序生成的批次文件，未知内容原样留在本机。
   var files=Directory.EnumerateFiles(dir).Where(f=>Regex.IsMatch(Path.GetFileName(f),@"\A[a-f0-9]{32}\.json\.gz\z")).ToList();
   foreach(var file in files)Local(file);
   File.Delete(Header(expected.Id));
   foreach(var file in files)File.Delete(file);
   if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
 }
}
