namespace Rotation;

sealed record ReleaseRevision(string Title,J Before,J After,J Baseline,J Result,List<string> Notes,List<ModEntry> Reads) {
  internal string Diff=>ReleaseCodec.Difference(Baseline,Result);
  internal static async Task<ReleaseRevision> Compare(string title,J current,ReleaseBatch preview){
    var before=current.Copy();var after=preview.Plan?.Copy()??throw new InvalidDataException("缺少可应用的方案。");
    var original=await ReleaseCodec.Proof(before);
    var revised=await ReleaseCodec.Proof(after);
    return new(title,before,after,original,revised,[..preview.Notes],[..preview.Reads]);
  }
  internal void Check(string home,J current){
    if(!J.DeepEquals(current,Before))throw new InvalidDataException("对照期间当前排轴已改变，请重新试算。");
    foreach(var item in Reads)ModStorage.Verify(home,item);
  }
  static string Folder(string home){
    string dir=Path.Combine(home,"mod-storage","revisions");ModStorage.SafePath(home,dir);return dir;
  }
  internal string Save(string home){
    var record=new Obj{["version"]=1,["format"]="genshin-rotation/revision",["title"]=Title,
      ["time"]=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),["environment"]=ReleaseCodec.EnvironmentId(),
      ["before"]=Before.Copy(),["after"]=After.Copy(),["baseline"]=Baseline.Copy(),["result"]=Result.Copy(),
      ["firstDifference"]=ReleaseCodec.FirstDifference(Baseline,Result),["effectDifference"]=ReleaseCodec.EffectDifference(Baseline,Result),["notes"]=new Arr(Notes.Select(n=>(J)n).ToArray())};
    ReleaseCodec.Seal(record);
    var file=Path.Combine(Folder(home),DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"_"+Guid.NewGuid().ToString("N")+".json");
    Atomic(file,record.ToJsonString());ReleaseCodec.VerifySeal(ReleaseCodec.ReadFile(file));return file;
  }
  internal static IEnumerable<string> Files(string home){
    var dir=Folder(home);
    return Directory.Exists(dir)?Directory.GetFiles(dir,"*.json").OrderByDescending(f=>f,StringComparer.Ordinal):[];
  }
  internal static J Read(string home,string file){
    ModStorage.SafePath(home,file);
    if(Path.GetDirectoryName(file)!=Folder(home))throw new InvalidDataException("记录不在当前修订库中。");
    var data=ReleaseCodec.ReadFile(file);ReleaseCodec.VerifySeal(data);
    if(data["format"].Str()!="genshin-rotation/revision"||data["version"].Str()!="1")throw new InvalidDataException("无法识别修订记录。");
    return data;
  }
}
