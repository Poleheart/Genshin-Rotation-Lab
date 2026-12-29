namespace Rotation;

static partial class ReleaseCodec {
  internal static async Task<J> Proof(J plan){
    var sample=plan.Copy();
    sample["iterations"]=1;
    sample["fixedSeed"]??=90317;
    return await Bridge("release-proof",sample);
  }
  internal static J StandalonePlan(J original){
    J plan=original.Copy();
    // A sample is opt-in. No home, roster, layout or debug state is read.
    foreach(var key in new[]{"uid","account","roster","layout","breakpoints","history","result","debug"})plan.AsObject().Remove(key);
    foreach(var member in plan["team"].AsArray())foreach(var key in new[]{"uid","rosterUid","account"})member.AsObject().Remove(key);
    return plan;
  }
  internal static async Task<Obj> Example(J original,bool replay){
    var plan=StandalonePlan(original);
    if(replay&&plan["enemyBlueprint"] is Obj enemy)enemy.Remove("source");
    if(replay&&EnemyLibrary.OverlayOf(plan) is Obj overlay)overlay.Remove("source");
    plan["fixedSeed"]??=90317;
    if(plan["enemyBlueprint"]?["source"]!=null)EnemyLibrary.Unpack(plan["enemyBlueprint"]);
    if(EnemyLibrary.OverlayOf(plan)?["source"]!=null)EnemyLibrary.Unpack(EnemyLibrary.OverlayOf(plan));
    var proof=await Proof(plan);
    return new(){["plan"]=plan,["sha256"]=Digest(plan),["proof"]=proof};
  }
  internal static int FirstDifference(J before,J after){
    var a=before["frames"].AsArray();var b=after["frames"].AsArray();
    for(int i=0;i<Math.Min(a.Count,b.Count);i++)if(a[i].Str()!=b[i].Str())return i;
    return a.Count==b.Count?-1:Math.Min(a.Count,b.Count);
  }
  internal static int EffectDifference(J before,J after){
    var a=before["effects"] as Arr??[];var b=after["effects"] as Arr??[];
    for(int i=0;i<Math.Max(a.Count,b.Count);i++){
      if(i>=a.Count)return b[i][0].I();
      if(i>=b.Count)return a[i][0].I();
      if(!J.DeepEquals(a[i],b[i]))return Math.Min(a[i][0].I(),b[i][0].I());
    }
    return -1;
  }
  internal static string Difference(J before,J after){
    int frame=FirstDifference(before,after);int names=EffectDifference(before,after);
    return (before["runtime"].Str()==after["runtime"].Str()?"运行内容相同":"运行内容有变化")+"   ·   "+
      (frame<0?after["frames"].AsArray().Count+" 帧战斗数据一致":"首个差异 F"+frame+"（"+(frame/60d).ToString("0.000")+" 秒）")+
      (names<0?"":"\n增益名称或对应时长的首个差异 F"+names)+
      "\n固定种子 "+after["seed"]+"   ·   样本 1   ·   命中 "+before["hits"]+" → "+after["hits"]+
      "   ·   每秒伤害 "+F(before["dps"].D(),2)+" → "+F(after["dps"].D(),2);
  }
  static async Task ValidateExample(J example,bool replay){
    var p=example["plan"];var proof=example["proof"];
    if(p==null||Digest(p)!=example["sha256"].Str()||proof?["version"].I()!=1||proof["sample"].I()!=1||
       proof["seed"].Str()!=p["fixedSeed"].Str()||proof["iterations"].I()!=1||proof["effects"] is not Arr {Count:>0}||proof["frames"] is not Arr {Count:>0 and <=MaxPlanFrames+1} frames||
       frames.Any(x=>!Regex.IsMatch(x.Str(),"^[a-f0-9]{64}$")))
      throw new InvalidDataException("示例方案、种子或逐帧摘要无效。");
    var graphs=new[]{p["enemyBlueprint"],EnemyLibrary.OverlayOf(p)}.Where(g=>g!=null);
    if(replay&&graphs.Any(g=>g["source"]!=null))throw new InvalidDataException("仅回放包中含有敌人源图。");
    if(graphs.Any(g=>g["source"]==null)){
      // Standalone read-only enemy snapshots carry their checked program.
      if(!replay)throw new InvalidDataException("编辑用方案缺少敌人源图，请用仅回放模式。");
      await Bridge("manifest",p);
    }else await Bridge("check",p);
  }
  internal static async Task<ReleaseBundle> Open(string home,J document,J db,IProgress<string> progress=null,ReleaseActorCache actorCache=null){
    if(document?["format"].Str()!=Format){
      if(document is Obj&&document["team"]==null&&ReleaseRepair.Check(document) is {} legacy)throw legacy;
      return await Legacy(home,document,db);
    }
    if(document["version"].Str()!="1"||document["mode"].Str() is not ("editable" or "replay"))
      throw new InvalidDataException("此发布格式或版本不受支持，请使用对应版本的工作台。");
    VerifySeal(document);
    if(document["requires"] is not Arr caps||caps.Any(x=>!Capabilities.Contains(x.Str()))||!caps.Select(x=>x.Str()).ToHashSet().IsSupersetOf(Capabilities))
      throw new InvalidDataException("发布包要求的运行能力与当前工作台不匹配。");
    if(document["roots"] is not Arr roots||document["assets"] is not Arr rows||rows.Count>MaxObjects||
       roots.Count>rows.Count||roots.Select(ReleaseKey.Read).Distinct().Count()!=roots.Count)
      throw new InvalidDataException("发布包对象数量或入口清单无效。");
    bool replay=document["mode"].Str()=="replay";
    if(replay&&rows.Count>0||rows.Count==0&&document["example"]==null)throw new InvalidDataException("仅回放包须带有方案且不能注册对象。");
    if(!replay&&ReleaseRepair.Check(document) is {} repair)throw repair;
    var assets=new Dictionary<ReleaseKey,Released>();
    var notes=new List<string>();
    foreach(var (key,value) in EnvironmentId()){
      if(document["environment"]?[key].Str()!=value.Str())notes.Add("发布环境不同 · "+key+"，请核对重新试算的首个差异帧。");
    }
    foreach(var row in rows){
      var key=ReleaseKey.Read(row);
      if(assets.ContainsKey(key))throw new InvalidDataException("发布包重复声明 "+key);
      if(row["definition"] is not Obj data||Digest(data)!=row["sha256"].Str()||Digest(row["runtime"])!=row["runtimeSha256"].Str())
        throw new InvalidDataException(key+" 的源图或运行快照摘要不匹配。");
      progress?.Report("预检 "+(assets.Count+1)+" / "+rows.Count+"   "+row["name"]);
      var item=await Compile(home,data,db,actorCache:actorCache);
      if(item.Key!=key||row["name"].Str()!=item.Item.Name||row["minimum"].Str()!=Locked(item)["minimum"].Str()||
         !J.DeepEquals(item.Runtime,row["runtime"])||!J.DeepEquals(Portable(item.Item),data))
        throw new InvalidDataException(key+" 编译快照、启用状态或编号与发布清单不一致。");
      assets.Add(key,item);
    }
    ValidateClosure(assets,roots.Select(ReleaseKey.Read));
    foreach(var row in rows){
      var asset=assets[ReleaseKey.Read(row)];
      if(!J.DeepEquals(row["dependencies"],Dependencies(asset.Item,assets,notes)))
        throw new InvalidDataException(asset.Key+" 的依赖清单、版本或内容不符。");
    }
    if(document["example"] is {} example)await ValidateExample(example,replay);
    if(document["notes"] is Arr messages)foreach(var line in messages)
      if(!notes.Contains(line.Str()))notes.Add("发布说明 · "+line.Str());
    return new(document,assets,notes);
  }
}
