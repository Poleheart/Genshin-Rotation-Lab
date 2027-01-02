namespace Rotation;

// Currency values stay here and in the local window. Neither the calculator nor the
// persisted inventory receives the file, its path, its digest or its balances.
sealed record KameraFiles(Arr Files,string[] Labels,KameraWallet Wallet){
 internal static Match Part(string name)=>Regex.Match(name,@"\AgenshinData_(GOOD|obtained|currency)_(\d{4}_\d{2}_\d{2}_\d{2}_\d{2}(?:_\d{2})?)\.json\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static KameraFiles Open(string[] paths,CancellationToken token)=>
  Parse(paths,InventoryStore.ReadFiles(paths,token),token);
 internal static KameraFiles Parse(string[] paths,Arr packets,CancellationToken token){
  var labels=new List<string>();var inputs=new Arr();
  var groups=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  KameraWallet wallet=null;
  bool hasSide=false;
  for(int i=0;i<packets.Count;i++){
   token.ThrowIfCancellationRequested();
   var file=packets[i].AsObject();string name=Path.GetFileName(paths[i]);
   var tag=Part(name);
   string part=tag.Groups[1].Value.ToLowerInvariant();
   if(tag.Success){
    string batch=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(paths[i])),tag.Groups[2].Value);
    if(!groups.TryGetValue(batch,out int id)){id=groups.Count+1;groups.Add(batch,id);}
    file["kameraBatch"]=id;
    if(part=="obtained"){file["kameraPart"]="dates";hasSide=true;}
   }
   var balance=KameraWallet.Read(file["text"].Str(),part=="currency");
   if(balance!=null){
    if(wallet!=null)throw new InvalidDataException("每次只能查看一份货币文件。");
    wallet=balance;hasSide=true;continue;
   }
   inputs.Add(file.Copy());labels.Add(name);
  }
  if(hasSide&&groups.Count>1)throw new InvalidDataException("扫描批次不同。请选同一目录、同一时间导出的文件，或分开核对。");
  return new(inputs,labels.ToArray(),wallet);
 }
}
sealed class KameraWallet {
 static readonly string[] Fields=["primogems","intertwinedFate","acquaintFate","masterlessStarglitter","masterlessStardust","pullsAvailable"];
 static readonly string[] Labels=["原石","纠缠之缘","相遇之缘","无主的星辉","无主的星尘","文件估算的活动祈愿次数"];
 readonly int?[] values=new int?[Fields.Length];
 internal static KameraWallet Read(string text,bool required){
  if(!required&&!text.Contains("\"primogems\"",StringComparison.Ordinal)&&!text.Contains("\"pullsAvailable\"",StringComparison.Ordinal))return null;
  const string message="货币文件应包含原石、两种缘、星辉、星尘和估算次数。只接受非负整数或空值。";
  if(text.Length>16384){
   if(required)throw new InvalidDataException(message);
   return null;
  }
  try{
   if(J.Parse(text.TrimStart('\uFEFF'),documentOptions:new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=32}) is not Obj data){
    if(required)throw new InvalidDataException(message);
    return null;
   }
   if(!required&&(!data.ContainsKey("primogems")&&!data.ContainsKey("pullsAvailable")))return null;
   if(data.Count!=Fields.Length||Fields.Any(k=>!data.ContainsKey(k)))throw new InvalidDataException(message);
   var result=new KameraWallet();
   for(int i=0;i<Fields.Length;i++){
    var v=data[Fields[i]];
    if(v==null)continue;
    if(v is not JsonValue scalar||!scalar.TryGetValue<int>(out int n)||n<0)throw new InvalidDataException(message);
    result.values[i]=n;
   }
   return result;
  }catch(JsonException){throw new InvalidDataException(message);}
 }
 internal string Summary()=>string.Join("\n",Labels.Select((label,i)=>label+"　"+(values[i]?.ToString("N0",CultureInfo.CurrentCulture)??"未读出")));
 public override string ToString()=>"仅本机查看";
}
