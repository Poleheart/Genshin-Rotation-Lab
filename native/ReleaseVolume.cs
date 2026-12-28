using System.IO.Compression;
using System.Security.Cryptography;
namespace Rotation;

// Each volume is a complete JSON release. The fixed archive layout allows
// checking and loading a chosen volume without extracting foreign paths.
sealed class ReleaseVolume(string path,J manifest) {
  const string Format="genshin-rotation/volumes";
  const long PartLimit=128L*1024*1024;
  internal const long Target=12L*1024*1024;
  internal static readonly JsonSerializerOptions Compact=new(Pretty){WriteIndented=false};
  internal Arr Parts=>manifest["parts"].AsArray();
  internal string Caption=>manifest["count"]+" 个发布对象    ·    "+Parts.Count+" 卷";
  static string Entry(int index)=>(index+1).ToString("D4")+".release.json";
  static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
  internal static List<List<ModEntry>> Divide(IEnumerable<ModEntry> selection,long target=Target){
    var result=new List<List<ModEntry>>();long bytes=0;
    foreach(var item in selection.DistinctBy(e=>new ReleaseKey(e)).OrderBy(e=>e.Kind,StringComparer.Ordinal).ThenBy(e=>e.Name,StringComparer.Ordinal)){
      long length=new FileInfo(item.File).Length;
      if(result.Count==0||bytes+length>target||result[^1].Count>=100){
        result.Add([]);bytes=0;
      }
      result[^1].Add(item);bytes+=length;
    }
    return result;
  }
  static void Put(ZipArchive zip,string name,byte[] body){
    var entry=zip.CreateEntry(name,CompressionLevel.Optimal);
    using var stream=entry.Open();stream.Write(body);
  }
  static byte[] Get(ZipArchive zip,string name,long max){
    var entry=zip.GetEntry(name)??throw new InvalidDataException("分卷包缺少文件 "+name);
    if(entry.Length is <=0||entry.Length>max)throw new InvalidDataException(name+" 的大小无效。");
    using var stream=entry.Open();
    var bytes=new byte[checked((int)entry.Length)];stream.ReadExactly(bytes);
    if(stream.ReadByte()!=-1)throw new InvalidDataException(name+" 解压长度不一致。");
    return bytes;
  }
  static J Parse(byte[] data)=>J.Parse(data,documentOptions:new(){AllowDuplicateProperties=false});
  static J Header(ZipArchive zip){
    var doc=Parse(Get(zip,"manifest.json",4L*1024*1024));
    ReleaseCodec.VerifySeal(doc);
    if(doc["format"].Str()!=Format||doc["version"].Str()!="1"||doc["parts"] is not Arr {Count:>0 and <=512} volumes||
       volumes.Sum(x=>x["count"].I())!=doc["count"].I()||zip.Entries.Count!=volumes.Count+1||
       zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=zip.Entries.Count)
      throw new InvalidDataException("分卷清单、文件数量或格式无效。");
    for(int i=0;i<volumes.Count;i++){
      var part=volumes[i];
      if(part["file"].Str()!=Entry(i)||part["count"].I()<=0||zip.GetEntry(Entry(i))?.Length!=part["bytes"].I()||
        part["bytes"].I() is <=0 or > (int)PartLimit)throw new InvalidDataException("分卷名称、数量或长度有误 "+Entry(i));
    }
    return doc;
  }
  internal static ReleaseVolume Inspect(string file){
    using var zip=ZipFile.OpenRead(file);
    return new(file,Header(zip));
  }
  internal static async Task<ReleaseVolume> Write(string file,ModCatalog catalog,List<List<ModEntry>> groups,J sample,J db,IProgress<string> progress=null){
    if(groups.Count is <1 or >512)throw new InvalidDataException("请选择对象，单个压缩包最多容纳 512 卷。");
    var table=new Arr();
    string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
      using(var archive=ZipFile.Open(tmp,ZipArchiveMode.Create)){
        for(int i=0;i<groups.Count;i++){
          var items=groups[i];string filename=Entry(i);
          progress?.Report("打包第 "+(i+1)+" / "+groups.Count+" 卷   ·   "+items[0].Name);
          var package=await ReleaseCodec.Build(catalog,items,i==0?sample:null,false,db);
          var bytes=JsonSerializer.SerializeToUtf8Bytes(package.Document,Compact);
          if(bytes.Length>PartLimit)throw new InvalidDataException("单卷内容超过 128 MiB，请减少本卷对象数量。");
          await Task.Run(()=>Put(archive,filename,bytes));
          table.Add(new Obj{["file"]=filename,["count"]=items.Count,["bytes"]=bytes.Length,["sha256"]=Hash(bytes),
            ["label"]=items[0].Name+(items.Count>1?" ～ "+items[^1].Name:""),["roots"]=package.Document["roots"].Copy()});
        }
        var index=new Obj{["format"]=Format,["version"]=1,["count"]=groups.Sum(g=>g.Count),["parts"]=table};
        ReleaseCodec.Seal(index);
        Put(archive,"manifest.json",JsonSerializer.SerializeToUtf8Bytes(index,Compact));
      }
      await Task.Run(()=>{
        using var archive=ZipFile.OpenRead(tmp);
        var parts=Header(archive)["parts"].AsArray();
        for(int i=0;i<parts.Count;i++){
          progress?.Report("读回验证第 "+(i+1)+" / "+parts.Count+" 卷");
          CheckPart(archive,i,parts[i]);
        }
      });
      progress?.Report("已核对全部分卷，正在保存…");
      File.Move(tmp,file,true);
      return Inspect(file);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  static J CheckPart(ZipArchive zip,int i,J header){
    var bytes=Get(zip,Entry(i),PartLimit);
    if(Hash(bytes)!=header["sha256"].Str())throw new InvalidDataException(Entry(i)+" 内容摘要不符。");
    var doc=Parse(bytes);
    if(!J.DeepEquals(header["roots"],doc["roots"])||doc["roots"].AsArray().Count!=header["count"].I())
      throw new InvalidDataException(Entry(i)+" 入口与总清单不一致。");
    ReleaseCodec.VerifySeal(doc);
    return doc;
  }
  // Open has already verified the seals, compiled every definition and
  // matched the runtime. A node taken from a row still owns its parent chain,
  // up to all the other definitions in that volume. Keep two detached, lazily
  // materialized trees per asset when collecting across volumes.
  static Released Detached(Released asset){
    static J Tree(J value)=>JsonSerializer.SerializeToNode(value,Compact);
    return new(asset.Item with{Data=Tree(asset.Item.Data)},Tree(asset.Runtime));
  }
  internal async Task<ReleaseBundle> Load(int pick,string home,J db,IProgress<string> progress=null,bool rememberActors=false){
    if(pick< -1||pick>=Parts.Count)throw new InvalidDataException("不存在所选分卷。");
    using var zip=ZipFile.OpenRead(path);
    if(!J.DeepEquals(Header(zip),manifest))throw new InvalidDataException("分卷包已变化，请重新打开。");
    var assets=new Dictionary<ReleaseKey,Released>();var notes=new List<string>();
    var seen=new HashSet<ReleaseKey>();var roots=new Arr();var rows=new Arr();J example=null;
    var actorCache=rememberActors&&pick<0?new ReleaseActorCache(ReleaseCodec.EnvironmentId()):null;
    long length=0;
    for(int i=0;i<Parts.Count;i++){
      if(pick!=-1&&pick!=i)continue;
      if((length+=Parts[i]["bytes"].I())>256L*1024*1024)throw new InvalidDataException("本次加载超过 256 MiB，请选取单卷导入。");
      progress?.Report("预检第 "+(i+1)+" / "+Parts.Count+" 卷");
      var doc=await Task.Run(()=>CheckPart(zip,i,Parts[i]));
      ReleaseBundle part;
      try{part=await ReleaseCodec.Open(home,doc,db,actorCache:actorCache);}
      catch(ReleaseRepair repair){repair.Volume=i;throw;}
      if(pick>=0)return part;
      foreach(var root in doc["roots"].AsArray())if(seen.Add(ReleaseKey.Read(root)))roots.Add(root.Copy());
      foreach(var row in doc["assets"].AsArray()){
        var key=ReleaseKey.Read(row);var asset=part.Assets[key];
        if(assets.TryGetValue(key,out var other)){
          if(!J.DeepEquals(asset.Item.Data,other.Item.Data))throw new InvalidDataException(key+" 在不同分卷中内容不一致。");
        }else{
          if(assets.Count>=ReleaseCodec.MaxObjects)throw new InvalidDataException("单批对象过多，请选择单卷导入。");
          assets[key]=Detached(asset);
          var meta=new Obj();
          foreach(var (field,value) in row.AsObject())if(field is not ("definition" or "runtime"))meta[field]=value.Copy();
          rows.Add(meta);
        }
      }
      notes.AddRange(part.Notes);
      if(doc["example"]!=null){
        if(example!=null)throw new InvalidDataException("一个分卷包只能附带一份示例。");
        example=doc["example"].Copy();
      }
    }
    ReleaseCodec.ValidateClosure(assets,roots.Select(ReleaseKey.Read));
    return new(new Obj{["roots"]=roots,["assets"]=rows,["mode"]="editable",["example"]=example,
      ["environment"]=ReleaseCodec.EnvironmentId(),["sha256"]=manifest["sha256"].Copy()},assets,notes){VerifiedActors=actorCache};
  }
}
