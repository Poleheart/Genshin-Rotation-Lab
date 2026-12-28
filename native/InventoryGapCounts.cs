namespace Rotation;

partial class MainWin {
 // Each bin answers "how many if I switch only this field?" A pinned
 // instance is an independent constraint and must survive every count.
 sealed class GapCounts {
  internal Dictionary<string,int> Sets=new(),Mains=new();
  internal int[] AtLeast=new int[21];
  internal int AnySet,AnyMain,Total;
  internal Obj Export(int slot,int selected){
   static Obj Counts(Dictionary<string,int> bins){
    var data=new Obj();foreach(var (key,count) in bins.OrderBy(b=>b.Key,StringComparer.Ordinal))data[key]=count;
    return data;
   }
   return McpObj(("slot",slot),("total",Total),("matched",selected),("anySet",AnySet),("anyMain",AnyMain),
     ("bySet",Counts(Sets)),("byMain",Counts(Mains)),("atLeast",McpArr(AtLeast.Select(i=>(J)i))));
  }
 }
 sealed partial record GapTrial {
  internal GapCounts CountsFor(int slot){
   var rule=Filters.FirstOrDefault(r=>r["slot"].I()==slot);
   string main=rule?["main"].Str()??"",set=rule?["set"].Str()??"";
   string fixedId=PinnedChoice.GetValueOrDefault(slot);
   int level=rule?["minLevel"].I()??0;
   var lens=new GapCounts();
   foreach(var (id,item) in Eligible){
    if(item["slot"].I()!=slot)continue;
    lens.Total++;
    string key=item["key"].Str(),value=item["main"].Str();
    lens.Sets.TryAdd(key,0);lens.Mains.TryAdd(value,0);
    if(fixedId!=null&&fixedId!=id)continue;
    int rank=item["level"].I();
    bool rightSet=set==""||key==set,rightMain=main==""||main==value;
    if(rightMain&&rank>=level){lens.Sets[key]++;lens.AnySet++;}
    if(rightSet&&rank>=level){lens.Mains[value]++;lens.AnyMain++;}
    if(rightMain&&rightSet)lens.AtLeast[rank]++;
   }
   for(int i=lens.AtLeast.Length-1;i>0;i--)lens.AtLeast[i-1]+=lens.AtLeast[i];
   return lens;
  }
 }
 Obj ReadGapCounts(Obj args,WorkGrant g,WorkProfile profile,bool swap){
  // Match the trial's three-section authorization before resolving actor IDs.
  var entries=WorkEquipped(profile);
  string field=swap?"swapEquipped":"fillMissing";
  WorkString(field,"背包角色编号",96,true).Check(args);
  WorkListArg("gapFilters","试配筛选",1,5).Check(args);
  var all=AllSwapParts(args,swap);
  WorkRequire(!args.ContainsKey(swap?"fillMissing":"swapEquipped")&&
    !args.ContainsKey("equippedBy")&&!args.ContainsKey("query"),
    "试补用 fillMissing，试换用 swapEquipped 和 part 或 allParts。可选 gapFilters。");
  int? part=swap&&!all?StudyInteger(args["part"],4):null;
  var entry=entries.GetValueOrDefault(args[field].Str());
  RequirePart(entry,part,all);
  var pool=CollectGapGear(profile.Bag,entry,null,-1,false,part,all).Narrow(args["gapFilters"] as Arr,profile.Original);
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",25,1,100);
  var items=McpArr(pool.Slots.Skip(offset).Take(limit).Select(slot=>{
   var row=pool.CountsFor(slot).Export(slot,pool.Available[slot].Count);
   if(all)row["locked"]=pool.Locked(slot);
   return row;
  }));
  g.Owner??=McpText(args,"_client");
  var result=McpObj(("profile",profile.Info()),("section",swap?"swapOptions":"gapOptions"),("items",items),("total",pool.Slots.Length),
    ("nextOffset",McpNextOffset(offset,items.Count,pool.Slots.Length)),
    ("combinations",pool.Combinations.ToString(CultureInfo.InvariantCulture)),
    ("hint","total 是本部位可选的空闲总数，matched 是筛选后的件数。bySet、byMain 和 atLeast[0..20] 仅替换该选项，保持其他条件。此处不判断当前队伍能否带入。"));
  if(all)result["allParts"]=true;
  return result;
 }
}
