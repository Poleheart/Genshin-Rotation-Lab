using System.IO.Compression;
using System.Security.Cryptography;
namespace Rotation;

sealed record ReleaseEdit(ModEntry Before,ModEntry After) {
  internal ModEntry Target=>After??Before;
  internal string File=>Target.File;
  internal ReleaseEdit Reverse()=>new(After,Before);
}
sealed record ReleaseBatch(string Title,List<ReleaseEdit> Edits,List<ModEntry> Reads,List<string> Notes,J Original=null,string Reverts="") {
  internal J Plan;
  internal readonly Dictionary<ReleaseKey,Released> Resolved=new();
}
sealed record ReleaseRecord(string Id,string Title,string Time,string Parent,string Reverts,int Count,List<ReleaseEdit> Edits,List<string> Notes);

// A single receipt covers exactly the registered files that will change.
// An atomic head points only at a fully committed batch. On startup any
// pending write without that head is undone, including a half-applied undo.
static class ReleaseStore {
  sealed class Gate:IDisposable {
    // Keep the original mutex for every window accessing the user's library.
    const string Registry=@"Local\RotationLab.ModRegistry.v1";
    readonly Mutex gate=new(false,Registry);
    internal Gate(){
      try{
        if(!gate.WaitOne(TimeSpan.FromSeconds(10)))throw new IOException("另一个窗口正在更新模组库，请稍后重试。");
      }catch(AbandonedMutexException){}catch{gate.Dispose();throw;}
    }
    public void Dispose(){gate.ReleaseMutex();gate.Dispose();}
  }
  // Use only around synchronous file operations, never across an await.
  internal static IDisposable Enter()=>new Gate();
  static string FileIn(string home,string name){
    string path=Path.Combine(Path.GetFullPath(home),"mod-storage","releases",name);
    ModStorage.SafePath(home,path);return path;
  }
  static string Id(string value)=>Guid.TryParseExact(value,"N",out _)?value:throw new InvalidDataException("批次编号无效。");
  static string Head(string home){
    var file=FileIn(home,"index.json");
    if(!File.Exists(file))return "";
    var index=ReleaseCodec.ReadFile(file);
    ReleaseCodec.VerifySeal(index);return Id(index["head"].Str());
  }
  static string Backup(string home,string id,ReleaseEdit edit){
    string name=Path.GetFileName(Path.GetDirectoryName(edit.File))+"_"+Path.GetFileName(edit.File);
    string path=Path.Combine(home,"mod-storage","history",Id(id)+"_"+name);
    ModStorage.SafePath(home,path);return path;
  }
  static string Stage(string home,string id,int i)=>FileIn(home,Id(id)+"-"+i+".tmp");
  internal static ModEntry ReadEntry(string home,J data){
    if(data==null)return null;
    if(data["format"].Str()!=Blueprint.Format)return ReleaseCodec.Describe(home,data);
    string key=RuleBook.Id(data);
    if(!Regex.IsMatch(key,"^bp_[a-z0-9_]{1,64}$")||data["kind"].Str() is not ("skill" or "character" or "formula"))
      throw new InvalidDataException("独立草稿的编号或类型无效。");
    return ModCatalog.Read("blueprints",Path.Combine(home,"blueprints",key+".json"),data);
  }
  static void Validate(string home,IEnumerable<ReleaseEdit> edits){
    var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var e in edits){
      if(e.Target==null||!files.Add(e.File))throw new InvalidDataException("批次目标为空或重复。");
      foreach(var item in new[]{e.Before,e.After}){
        if(item==null)continue;
        var typed=ReadEntry(home,item.Data);
        if(typed.File!=e.File||typed.Key!=item.Key||typed.Revision!=item.Revision||typed.Key!=e.Target.Key)
          throw new InvalidDataException("发布目标与预检身份不一致。");
        ModStorage.SafePath(home,e.File);
      }
    }
  }
  static bool Same(string file,ModEntry expected){
    if(expected==null)return !File.Exists(file)&&!Directory.Exists(file);
    if(!File.Exists(file))return false;
    // Compare the entire current file every time. JsonNode.DeepEquals would
    // expand both trees and keep the expected one expanded until commit.
    using var actual=ReleaseCodec.ReadDocument(file);
    using var original=JsonSerializer.SerializeToDocument(expected.Data,ReleaseVolume.Compact);
    return JsonElement.DeepEquals(actual.RootElement,original.RootElement);
  }
  static void Unchanged(string file,ModEntry expected){
    if(!Same(file,expected))throw new InvalidDataException(Path.GetFileName(file)+" 在预检后已变化，请重新预检。");
  }
  static string BackupFile(string home,string id)=>FileIn(home,Id(id)+".records.zip");
  static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
  static void SaveReceipt(string home,string id,ReleaseBatch batch){
    // Keep only slot hashes in the history index. Serializing or cloning an
    // entire character library at once costs several times its size in RAM.
    var rows=new Arr();
    var path=BackupFile(home,id);
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    string original=null;
    try{
      using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)){
        string Add(string name,J value){
          if(value==null)return null;
          var bytes=JsonSerializer.SerializeToUtf8Bytes(value,ReleaseVolume.Compact);
          using var stream=zip.CreateEntry(name,CompressionLevel.Fastest).Open();
          stream.Write(bytes);return Hash(bytes);
        }
        for(int i=0;i<batch.Edits.Count;i++){
          var edit=batch.Edits[i];
          rows.Add(new Obj{["before"]=Add(i+"-before.json",edit.Before?.Data),["after"]=Add(i+"-after.json",edit.After?.Data)});
        }
        original=Add("original.json",batch.Original);
      }
      using(var zip=ZipFile.OpenRead(path)){
        for(int i=0;i<rows.Count;i++)foreach(var field in new[]{"before","after"})
          if(rows[i][field] is {} digest)ReadBackup(zip,i+"-"+field+".json",digest.Str());
        if(original!=null)ReadBackup(zip,"original.json",original);
      }
      var receipt=new Obj{["id"]=id,["version"]=2,["time"]=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
        ["title"]=batch.Title,["parent"]=Head(home),["reverts"]=batch.Reverts,["edits"]=rows,["original"]=original,
        ["notes"]=new Arr(batch.Notes.Select(x=>(J)x).ToArray())};
      ReleaseCodec.Seal(receipt);
      Atomic(FileIn(home,id+".json"),receipt.ToJsonString(ReleaseVolume.Compact));
      Receipt(home,id,false);
    }catch{
      if(File.Exists(path))File.Delete(path);
      throw;
    }
  }
  static byte[] ReadBackup(ZipArchive zip,string name,string hash){
    var entry=zip.GetEntry(name);
    if(entry==null||entry.Length is <=0 or >268435456)throw new InvalidDataException("缺少修订原件 "+name);
    var bytes=new byte[(int)entry.Length];
    using var stream=entry.Open();stream.ReadExactly(bytes);
    if(stream.ReadByte()!=-1||Hash(bytes)!=hash)throw new InvalidDataException("修订原件校验失败 "+name);
    return bytes;
  }
  static ReleaseRecord Receipt(string home,string id,bool full=true){
    var raw=ReleaseCodec.ReadFile(FileIn(home,Id(id)+".json"));
    ReleaseCodec.VerifySeal(raw);
    int version=raw["version"].I();
    if(raw["id"].Str()!=id||version is not (1 or 2)||raw["edits"] is not Arr rows)throw new InvalidDataException("批次记录不完整。");
    var edits=new List<ReleaseEdit>();
    if(full){
      using var zip=version==2?ZipFile.OpenRead(BackupFile(home,id)):null;
      for(int i=0;i<rows.Count;i++){
        ModEntry Read(string field){
          var part=rows[i][field];
          if(part==null)return null;
          return ReadEntry(home,version==1?part:J.Parse(ReadBackup(zip,i+"-"+field+".json",part.Str()),documentOptions:new(){AllowDuplicateProperties=false}));
        }
        edits.Add(new(Read("before"),Read("after")));
      }
      Validate(home,edits);
    }
    return new(id,raw["title"].Str(),raw["time"].Str(),raw["parent"].Str(),raw["reverts"].Str(),rows.Count,edits,
      raw["notes"].AsArray().Select(x=>x.Str()).ToList());
  }
  internal static IEnumerable<ReleaseRecord> History(string home,int limit=50){
    string id=Head(home);
    var seen=new HashSet<string>();
    while(id!=""&&seen.Count<limit){
      if(!seen.Add(id))throw new InvalidDataException("批次记录存在循环。");
      var record=Receipt(home,id,false);
      yield return record;id=record.Parent;
    }
  }
  internal static ReleaseBatch Undo(string home,string id){
    using var sync=Enter();
    var record=Receipt(home,id);
    var edits=record.Edits.AsEnumerable().Reverse().Select(e=>e.Reverse()).ToList();
    foreach(var edit in edits)Unchanged(edit.File,edit.Before);
    return new("回退 · "+record.Title,edits,[],edits.Select(e=>e.Target.Name+"  "+(e.After==null?"从库移出":"恢复 "+e.After.Version)).ToList(),Reverts:id);
  }
  static void Rollback(string home,string id,List<ReleaseEdit> edits){
    for(int i=edits.Count-1;i>=0;i--){
      var e=edits[i];
      var backup=Backup(home,id,e);
      var tmp=Stage(home,id,i);
      if(File.Exists(tmp))File.Delete(tmp);
      if(Same(e.File,e.Before))continue;
      if(!Same(e.File,e.After))throw new InvalidDataException(e.Target.Name+" 在恢复期间发生变化，已保留新文件和上一个原件。");
      if(e.Before==null){
        // Keep the uncommitted addition outside the live library.
        File.Move(e.File,FileIn(home,id+"-"+i+".aborted"));
      }else{
        if(!Same(backup,e.Before))throw new InvalidDataException("原修订备份不完整，停止恢复 "+e.Before.Name);
        if(e.After==null)File.Move(backup,e.File);
        else File.Replace(backup,e.File,null,true);
      }
    }
  }
  internal static void Recover(string home){
    using var sync=Enter();
    var pending=FileIn(home,"pending.json");
    if(!File.Exists(pending))return;
    var item=ReleaseCodec.ReadFile(pending);ReleaseCodec.VerifySeal(item);
    var id=Id(item["batch"].Str());
    if(Head(home)!=id)Rollback(home,id,Receipt(home,id).Edits);
    File.Delete(pending);
  }
  internal static string Commit(string home,ReleaseBatch batch,Action<int> afterWrite=null){
    home=Path.GetFullPath(home);
    using var sync=Enter();
    Recover(home);
    var edits=batch.Edits;
    if(edits.Count==0)return "";
    Validate(home,edits);
    foreach(var item in batch.Reads)ModStorage.Verify(home,item);
    foreach(var edit in edits)Unchanged(edit.File,edit.Before);
    string id=Guid.NewGuid().ToString("N");
    SaveReceipt(home,id,batch);
    var journal=new Obj{["batch"]=id};
    ReleaseCodec.Seal(journal);
    var pending=FileIn(home,"pending.json");
    Atomic(pending,journal.ToJsonString());
    try{
      for(int i=0;i<edits.Count;i++){
        var e=edits[i];
        if(e.After==null)continue;
        var tmp=Stage(home,id,i);
        using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
          JsonSerializer.Serialize(output,e.After.Data,Pretty);output.Flush(true);
        }
        if(!Same(tmp,e.After))throw new InvalidDataException("暂存读回失败 "+e.Target.Name);
      }
      for(int i=0;i<edits.Count;i++){
        var e=edits[i];var tmp=Stage(home,id,i);
        string backup=Backup(home,id,e);
        Directory.CreateDirectory(Path.GetDirectoryName(e.File));
        if(e.Before!=null)Directory.CreateDirectory(Path.GetDirectoryName(backup));
        Unchanged(e.File,e.Before);
        if(e.Before==null)File.Move(tmp,e.File);
        else if(e.After==null)File.Move(e.File,backup);
        else File.Replace(tmp,e.File,backup,true);
        afterWrite?.Invoke(i+1);
      }
      foreach(var edit in edits)Unchanged(edit.File,edit.After);
      var index=new Obj{["version"]=1,["head"]=id};
      ReleaseCodec.Seal(index);Atomic(FileIn(home,"index.json"),index.ToJsonString());
    }catch{
      Recover(home);throw;
    }
    try{File.Delete(pending);}catch(IOException){/* committed head is authoritative */}
    return id;
  }
}
