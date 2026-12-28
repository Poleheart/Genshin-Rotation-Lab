namespace Rotation;

partial class MainWin {
 // Separate from the exact-wear path. Every copy starts from scan values.
 // The allowed IDs stay inside the app and are never included in MCP output.
 sealed partial record GapTrial(EquippedBuild Entry,J Plan,int Who,bool Solo,Dictionary<int,List<string>> Available,Dictionary<string,J> Eligible,int? ReplacedSlot=null,bool AllParts=false){
  internal bool Swapping=>AllParts||ReplacedSlot.HasValue;
  internal bool Locked(int i)=>AllParts&&Entry.Gear[i]["pinned"].Yes();
  internal int[] Slots=>AllParts?[0,1,2,3,4]:ReplacedSlot is int slot?[slot]:Entry.Missing;
  internal J Original=>ReplacedSlot is int slot?Entry.Gear[slot]:null;
  internal string ActionName=>AllParts?"全部位单件对比":Swapping?"试换一件":"试补缺件";
  internal string Scope=>Solo?"单人普攻":"当前队伍";
  internal string Names=>string.Join("、",Slots.Select(i=>EquippedParts[i]));
  internal string Counts=>string.Join("　",Slots.Select(i=>EquippedParts[i]+" "+Available[i].Count+" 件"));
  internal string Blocked{
   get{
    var empty=Slots.Where(i=>Available[i].Count==0).ToArray();
    if(AllParts)return empty.Length==Slots.Length?"没有符合条件的空闲装备。请检查原件禁借状态或调整筛选条件。":null;
    if(empty.Length==0)return null;
    var slots=string.Join("、",empty.Select(i=>EquippedParts[i]));
    return slots+(Filters.Count==0?"没有明确空闲的可用装备。":"没有符合条件的空闲装备。请核对指定件、套装、主词条和最低等级。");
   }
  }
  internal Obj Summary(){
   var result=McpObj(("actor",Entry.Id),("solo",Solo),("who",Who),("baseline",Swapping?"equipped":"emptySlots"),
    ("slots",McpArr(Slots.Select(i=>(J)i))),("available",McpArr(Slots.Select(i=>(J)Available[i].Count))));
   if(AllParts){
    result["allParts"]=true;
    result["lockedParts"]=McpArr(Slots.Where(Locked).Select(i=>(J)i));
    result["combinations"]=Combinations.ToString(CultureInfo.InvariantCulture);
   }else if(Swapping)result["part"]=ReplacedSlot.Value;
   if(Filters.Count>0){
    result["beforeFilters"]=McpArr(Slots.Select(i=>(J)OriginalCounts[i]));
    result["filters"]=Filters.Copy();
    result["combinations"]=Combinations.ToString(CultureInfo.InvariantCulture);
   }
   return result;
  }
  internal void Configure(Obj settings){
   WorkRequire(Blocked==null,Blocked,"gap_unavailable");
   WorkRequire(!settings.ContainsKey("roles")&&!settings.ContainsKey("otherRuns")&&!settings.ContainsKey("targets")&&
    !settings["craft"].Yes()&&!settings["allowUnknown"].Yes()&&settings["borrow"].Str() is "" or "none"&&
    settings["upgrades"].Str() is "" or "none","固定配装试算只允许本人练度、现有装备和空闲圣遗物，不能另选队员、借用或升级。");
   settings["roles"]=new Arr(McpObj(("team",0),("who",Who),("slots",McpArr(Slots.Select(i=>(J)i)))));
   if(AllParts)settings["swapOriginals"]=McpStrings(Slots.Select(i=>Entry.Gear[i]["id"].Str()));
   else if(Swapping)settings["swapOriginal"]=Original["id"].Str();
   settings["gapAllowed"]=McpStrings(Available.Values.SelectMany(ids=>ids));
   settings["borrow"]="none";settings["upgrades"]="none";
   settings["goal"]??=Solo?"total":"dps";
   settings["budget"]??=AllParts?128:24;
  }
 }

 static void RequireVacancies(EquippedBuild entry)=>
  WorkRequire(entry?.GapBaseline!=null,entry==null?"档案没有此角色":entry.Ready?"已穿戴齐全，请使用普通试配。":"请先核对角色、武器及已穿戴的装备。","gap_unavailable");
 static void RequirePart(EquippedBuild entry,int? replace,bool allParts=false){
  if(allParts){
   WorkRequire(replace==null&&entry?.Ready==true,"全部位单件对比需要已穿满的角色，不能再选择单个部位。","swap_unavailable");
   return;
  }
  if(replace is not int part){RequireVacancies(entry);return;}
  WorkRequire(part is >=0 and <5&&entry?.Ready==true,"试换一件需要已穿戴齐全的角色和一个圣遗物部位。缺件时请先试补。","swap_unavailable");
  WorkRequire(!entry.Gear[part]["pinned"].Yes(),"该部位的原件已禁止拆借，请保留原件。","swap_unavailable");
 }
 GapTrial PrepareGaps(InventorySnapshot snapshot,EquippedBuild entry,J p,bool solo,int? replace=null,bool allParts=false){
  RequirePart(entry,replace,allParts);
  bool swap=replace.HasValue||allParts;
  var baseline=swap?entry.Member:entry.GapBaseline;
  string action=swap?"试换":"试补";
  int who=0;
  J next;
  if(solo){
   next=db["presets"][1].Copy();
   next["title"]=entry.Title+" · 单人普攻"+action;next["duration"]=8;next["iterations"]=1;next["fixedSeed"]=7441;
   next["cycles"]=1;next["team"]=new Arr(baseline.Copy());
   next["steps"]=new Arr(McpObj(("who",0),("key","attack"),("times",1),("params","")));
   WorkRequire(entry.Gear.All(g=>string.IsNullOrEmpty(g?["reserve"].Str())),"已装备的物品有预留，单人"+action+"不可用。","gap_unavailable");
  }else{
   WorkRequire(p!=null&&!p["custom"].Yes(),"当前队伍"+action+"需要结构化排轴。","gap_unavailable");
   who=p["team"].AsArray().ToList().FindIndex(x=>x["id"].Str()==entry.Id);
   WorkRequire(who>=0,"该角色未在当前队伍。可改用单人普攻"+action+"。","gap_unavailable");
   var block=EquipmentBlock(p,who,entry,true);
   WorkRequire(block==null,block,"gap_unavailable");
   next=p.Copy();next["team"][who]=WithScannedBuild(next["team"][who],baseline);
  }
  return CollectGapGear(snapshot,entry,next,who,solo,replace,allParts);
 }
 GapTrial CollectGapGear(InventorySnapshot snapshot,EquippedBuild entry,J next,int who,bool solo,int? replace=null,bool allParts=false){
  int[] slots=allParts?[0,1,2,3,4]:replace is int slot?[slot]:entry.Missing;
  var available=slots.ToDictionary(i=>i,_=>new List<string>());
  var eligible=new Dictionary<string,J>();
  foreach(var item in IdlePieces(snapshot,slots.Where(i=>!allParts||!entry.Gear[i]["pinned"].Yes()))){
   var id=item["id"].Str();
   available[item["slot"].I()].Add(id);eligible.Add(id,item);
  }
  return new(entry,next,who,solo,available,eligible,replace,allParts);
 }
 IEnumerable<J> IdlePieces(InventorySnapshot snapshot,IEnumerable<int> slots){
  var selected=slots.ToHashSet();
  foreach(var item in snapshot.Items){
   if(item["kind"].Str()!="artifacts"||item["missing"].Yes()||item["omit"].Yes()||item["pinned"].Yes()||
      item["location"]?.GetValueKind()!=JsonValueKind.String||item["location"].Str()!=""||item["reserve"].Str()!=""||
      !StatInteger(item["slot"],0,4)||!selected.Contains(item["slot"].I()))continue;
   if(EquippedArtifactIssue(item,item["slot"].I())!=null)continue;
   yield return item;
  }
 }
}
