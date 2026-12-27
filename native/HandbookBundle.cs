using System.IO.Compression;
using System.Security.Cryptography;

namespace Rotation;

sealed partial class HandbookIndex {
  sealed record Package(string Format,string Build,string Catalog,Entry[] Entries,Dictionary<string,int[]> Terms);
  internal const string BundleName="core/handbook.zh-CN.br";
  const string Format="rotation-handbook/1";
  static string Build=>typeof(HandbookIndex).Module.ModuleVersionId.ToString("N");
  static string Fingerprint(J seed)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(seed)));
  internal string Recovery {get;private set;}="";
  internal bool Prebuilt {get;private set;}
  internal void Pack(J seed,string path){
    var copy=new Package(Format,Build,Fingerprint(seed),entries,grams.ToDictionary(k=>k.Key,k=>k.Value));
    using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    using var encoder=new BrotliStream(output,CompressionLevel.Optimal);
    JsonSerializer.Serialize(encoder,copy);
  }
  // Read only a matching resource from this installation. A corrupt or stale
  // package never overrides built-in documentation. Local editor contexts are
  // added separately and are never included in Pack.
  static Package Unpack(J seed,string root){
    using var manifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"RELEASE.json")));
    var name=manifest.RootElement.GetProperty("files").EnumerateArray()
      .First(v=>v.GetProperty("path").GetString()==BundleName);
    string file=Path.Combine(root,BundleName);
    using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
    if(stream.Length>16*1024*1024||stream.Length!=name.GetProperty("bytes").GetInt64()||
      !string.Equals(Convert.ToHexString(SHA256.HashData(stream)),name.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("索引未通过发行清单校验。");
    stream.Position=0;
    using var decoder=new BrotliStream(stream,CompressionMode.Decompress);
    using var data=new MemoryStream();
    var chunk=new byte[32768];
    for(int len;(len=decoder.Read(chunk,0,chunk.Length))>0;){
      if(data.Length+len>48*1024*1024)throw new InvalidDataException("手册数据过大。");
      data.Write(chunk,0,len);
    }
    var pack=JsonSerializer.Deserialize<Package>(data.GetBuffer().AsSpan(0,(int)data.Length));
    if(pack?.Format!=Format||pack.Build!=Build||pack.Catalog!=Fingerprint(seed))throw new InvalidDataException("发行版本或图鉴和手册索引不一致。");
    if(pack.Entries==null||pack.Terms==null||pack.Entries.Length==0||pack.Terms.Count==0||
       pack.Entries.Any(e=>e?.Page?.Title==null||e.Page.Id==null||e.Page.Summary==null||e.Page.Rows==null||
         e.Page.Files==null||e.Page.Related==null||e.Page.Files.Any(s=>s==null||!s.StartsWith("examples/")||s.Contains("..")||s.Contains(':')||s.Contains('\\'))||
         e.Words==null||e.Name==null||e.Short==null||e.Alias==null)||
       pack.Terms.Any(x=>x.Value==null||x.Value.Any(j=>j<0||j>=pack.Entries.Length)))
      throw new InvalidDataException("手册条目结构有误。");
    return pack;
  }
  internal static HandbookIndex Open(J seed,IEnumerable<GuidePage> commands,string root){
    if(!File.Exists(Path.Combine(root,"RELEASE.json")))return Handbook.Create(seed,commands);
    try{
      var pack=Unpack(seed,root);
      return new HandbookIndex(commands,pack){Prebuilt=true};
    }catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or InvalidOperationException or FormatException or
      ArgumentException or KeyNotFoundException or UnauthorizedAccessException or OverflowException){
      var fresh=Handbook.Create(seed,commands);
      fresh.Recovery="随包索引过期或不可用，已在内存中按当前版本重建。";return fresh;
    }
  }
  internal static async Task<int> BuildBundle(string[] args){
    try{
      if(args.Length!=1)throw new InvalidOperationException("在空白输出目录调用 --build-manual-index。");
      var seed=await Bridge("catalog");
      var ix=Handbook.Create(seed);
      if(ix.Pages.Any(p=>string.IsNullOrWhiteSpace(p.Summary)||p.Rows.Count==0||!p.Related.All(ix.ById.ContainsKey)
        ||p.Files.Any(file=>!File.Exists(Path.Combine(Root,file)))))throw new InvalidDataException("手册条目不完整。");
      if(Handbook.NodeTypes.Any(t=>Handbook.Meaning(t)==null))throw new InvalidDataException("有新节点尚未核对说明。");
      ix.Pack(seed,Path.GetFileName(BundleName));
      return 0;
    }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
  }
}
