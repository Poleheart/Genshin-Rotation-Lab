namespace Rotation;

// Nothing in this class registers or upgrades a file. The only place a plan
// is changed is inside a new ReleaseUpgrade, on a full in-memory copy.
sealed record RevisionStudy(string Title,J Plan,J Alternate,ModEntry Prior,ModEntry Next){
 internal string Key=>(Next??Prior)?.Key;
 internal bool Uses(J input)=>Key==null||ModCatalog.PlanUses(input).Any(x=>x.Key==Key);
 internal static string Archive=>Path.Combine(Root,"examples","7.4","启玄-7.4-V2.zip");
 internal static J Example(string prefix){
  using var zip=System.IO.Compression.ZipFile.OpenRead(Archive);
  var entry=zip.Entries.Single(e=>e.Name.StartsWith(prefix,StringComparison.Ordinal)&&e.Name.EndsWith(".json",StringComparison.OrdinalIgnoreCase));
  if(entry.Length>64_000_000)throw new InvalidDataException("示例文件超过读取上限。");
  using var stream=entry.Open();return J.Parse(stream);
 }
 internal static RevisionStudy Practice(bool rotation){
  if(rotation){
   var plan=Example("05 ");
   var shorter=plan.Copy();var steps=shorter["steps"].AsArray();
   if(steps.Count<17||!Enumerable.Range(11,6).All(i=>steps[i]["who"].I()==0&&steps[i]["key"].Str()==(i%2==1?"attack":"charge")))
    throw new InvalidDataException("刻晴示例的动作顺序已变，请更新样例。");
   for(int i=0;i<6;i++)steps.RemoveAt(11);
   return new("刻晴  ·  两组与五组普攻接重击",shorter,plan,null,null);
  }
  var input=Example("02 ");
  var asset=Example("启玄 ")["assets"].AsArray().Single(x=>x["name"].Str().StartsWith("萍末 "));
  var shared=asset["definition"];var separate=shared.Copy();
  int serial=0;
  foreach(var n in separate["sources"]["innate"]["nodes"].AsArray())
   if(n["type"].Str()=="skillICD"&&n["key"].Str()=="外景 · 显化")n["key"]="显化"+(++serial);
  if(serial<2)throw new InvalidDataException("没有找到至少两个显化冷却节点。");
  var a=ReleaseCodec.Describe(Home,separate) with{Name="分开计时（假设）"};
  var b=ReleaseCodec.Describe(Home,shared) with{Name="每目标共用 90 帧"};
  return new("萍末  ·  显化附着冷却",input,null,a,b);
 }
 internal async Task<(J a,J b)> Plans(ModCatalog catalog,J db,CancellationToken token){
  token.ThrowIfCancellationRequested();
  if(Alternate!=null)return(Plan.Copy(),Alternate.Copy());
  if(Key==null||Prior!=null&&Next!=null&&Prior.Key!=Next.Key)
   throw new InvalidDataException("复测需要同一登记编号的两个修订。不同对象可以查看源图差异。");
  if(!Uses(Plan))throw new InvalidDataException("该排轴未使用选中对象。");
  async Task<J> Bind(ModEntry e){
   if(e==null)return Plan.Copy();
   var fresh=await ReleaseCodec.Compile(catalog.Folder,e.Data.Copy(),db,true);
   token.ThrowIfCancellationRequested();
   return await new ReleaseUpgrade(catalog,db).Substitute(Plan,fresh);
  }
  return(await Bind(Prior),await Bind(Next));
 }
 internal async Task<PairedComparison> Run(ModCatalog catalog,J db,int samples,long seed,CancellationToken token,Action<int> progress=null,string temp=null){
  var (a,b)=await Plans(catalog,db,token);
  return await PairedTrials.Run(Title,a,b,samples,seed,token,progress,temp);
 }
 internal async Task<(J a,J b,string type)> Sources(ModCatalog library,J db){
  if(Alternate!=null)return(Plan,Alternate,"排轴");
  if(Prior!=null&&Next!=null){
   if(Prior.Kind!=Next.Kind)throw new InvalidDataException("请选择同一种对象。");
   return(VersionInspection.Source(Prior),VersionInspection.Source(Next),"源图");
  }
  var other=Prior??Next??throw new InvalidDataException("至少选择一个候选修订。");
  var snap=ModCatalog.PlanUses(Plan).FirstOrDefault(x=>x.Key==other.Key)??throw new InvalidDataException("排轴没有引用该对象。");
  var found=library.Find(snap.Kind,snap.Id,snap.Revision);
  // Only use a stored source as an exact match if its executable snapshot
  // agrees. A revision number alone is not proof after importing a fork.
  if(found!=null&&found.Revision==snap.Revision){
   var check=await ReleaseCodec.Compile(library.Folder,found.Data.Copy(),db);
   if(J.DeepEquals(check.Runtime,snap.Value))
    return(VersionInspection.Source(Prior??found),VersionInspection.Source(Next??found),"源图");
  }
  var (a,b)=await Plans(library,db,CancellationToken.None);
  return(a,b,"排轴计算快照");
 }
}
