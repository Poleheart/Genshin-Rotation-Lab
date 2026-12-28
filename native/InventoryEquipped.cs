namespace Rotation;

partial class MainWin {
 // Equipment is attached to an owner, levels and talents to an exact incarnation.
 // Keep this rule in sync with ownerKey() in inventory-read.cjs.
 static string GearOwner(string id)=>Regex.IsMatch(id??"",@"\A(?:aether|lumine|traveler)(?:anemo|geo|electro|dendro|hydro|pyro|cryo)?\z")?"traveler":id;
 IEnumerable<string> OwnAuraChanges(J left,J right,J before,J after){
  if(before==null&&after==null)yield break;
  for(int i=0;i<left["team"].AsArray().Count;i++){
    var actor=left["team"][i]["id"].Str();
    if(right["team"].At(i)?["id"].Str()!=actor)continue;
    var a=before?.At(i);var b=after?.At(i);
    foreach(string el in new[]{"火","水","雷","冰","草"}){
      int old=a?[el].I()??0,now=b?[el].I()??0;
      if(old==now)continue;
      string who=people.ContainsKey(actor)?Name(actor):"队员 "+(i+1);
      yield return $"{who} · 自身{el}元素附着 {old} → {now} 帧";
    }
  }
 }
 static readonly string[] EquippedParts=["生之花","死之羽","时之沙","空之杯","理之冠","武器"];
 sealed class EquippedBuild(string id,string title,J actor){
  internal readonly string Id=id,Title=title;
  internal readonly J Actor=actor;
  internal readonly J[] Gear=new J[6];
  internal readonly List<string> Issues=[];
  internal J Member,GapBaseline;
  internal int[] Missing=[];
  internal bool Ready=>Member!=null;
  internal int Count=>Gear.Count(x=>x!=null);
  internal int Locked=>Gear.Count(x=>x?["lock"].Yes()==true);
  internal int Pinned=>Gear.Count(x=>x?["pinned"].Yes()==true);
  // A missing slot is not a level-zero item. Plan pieces alone do not
  // carry enhancement levels. Use only explicit observations from the bag.
  internal IEnumerable<int> ObservedSlots=>Enumerable.Range(0,5).Where(i=>Gear[i] is {} item&&
    StatInteger(item["star"],1,5)&&StatInteger(item["level"],0,20));
  internal int Unleveled=>ObservedSlots.Count(i=>Gear[i]["level"].I()==0);
  internal int Inactive=>Gear.Take(5).Sum(x=>(x?["unactivated"] as Arr)?.Count??0);
  internal string Summary=>Ready?"配装齐全":string.Join("，",Issues);
  internal string Reserved(J p){
   var blocked=Enumerable.Range(0,6).Where(i=>Gear[i]?["reserve"].Str() is {Length:>0} name&&name!=p["title"].Str()).ToArray();
   return blocked.Length==0?null:string.Join("、",blocked.Select(i=>EquippedParts[i]))+"已预留给其他队伍";
  }
 }

 sealed record EquippedChoice(int Slot,string Key,string Name,EquippedBuild Build,string Problem,bool Same){
  internal bool Allowed=>Problem==null&&!Same;
  internal string Note=>Problem??(Same?"已与排轴一致":Slot<0?"没有空位":"可以带入");
 }
 EquippedChoice MatchEquipped(J source,int slot,string key,EquippedBuild build){
  var old=source["team"].At(slot);
  string name=build?.Title??(people.ContainsKey(key)?Name(key):key);
  string why=old?["avatar"]!=null?"自定义角色请在工坊调整":build==null?"档案没有此角色的练度":
   !build.Ready?build.Summary:slot<0?"队伍已满，请先换人或留出空位":EquipmentBlock(source,slot,build);
  return new(slot,key,name,build,why,why==null&&old!=null&&J.DeepEquals(old,EquippedMember(source,slot,build)));
 }

 // One pass over the selected profile. This path never calls the optimizer and
 // never resolves missing equipment against defaults, a second profile or a stash.
 Dictionary<string,EquippedBuild> EquippedIndex(InventorySnapshot snapshot){
  var parts=new Dictionary<(string owner,int part),List<J>>();
  var actors=new Dictionary<string,List<J>>();
  var owners=new HashSet<string>();
  var invalid=new HashSet<string>();
  foreach(var x in snapshot.Items){
   if(x["kind"].Str()=="characters"){
    string id=x["key"].Str();
    if(!actors.TryGetValue(id,out var matches))actors.Add(id,matches=[]);
    matches.Add(x);continue;
   }
   string owner=GearOwner(x["location"].Str());
   if(owner==""||x["missing"].Yes()||x["kind"].Str() is not ("weapons" or "artifacts"))continue;
   owners.Add(owner);
   int slot=5;
   if(x["kind"].Str()=="artifacts"){
    if(!StatInteger(x["slot"],0,4)){invalid.Add(owner);continue;}
    slot=x["slot"].I();
   }
   if(!parts.TryGetValue((owner,slot),out var group))parts.Add((owner,slot),group=[]);
   group.Add(x);
  }
  // A scanner can export only gear. Surface the orphan owner and the missing
  // character instead of inventing talents or falling back to roster data.
  owners.ExceptWith(actors.Keys.Select(GearOwner));
  foreach(string owner in owners)actors[owner]=[];
  var index=new Dictionary<string,EquippedBuild>();
  foreach(var (id,records) in actors){
   string owner=GearOwner(id);
   var live=records.Where(x=>!x["missing"].Yes()).ToList();
   var c=live.Count==1?live[0]:null;
   bool known=people.TryGetValue(id,out var card)&&card["default"]?["avatar"]==null;
   var entry=new EquippedBuild(id,known?Name(id):InventoryOwner(id),c);
   index.Add(id,entry);
   var errors=entry.Issues;
   if(live.Count>1)errors.Add("角色记录重复");
   if(live.Count==0)errors.Add(records.Count==0?"缺少角色练度":"角色已标为未找到");
   if(c!=null){
    if(!known)errors.Add("角色尚未支持");
    else if(c["element"].Str()!=card["el"].Str())errors.Add("角色元素不符");
    if(!ValidAscension(c,true))errors.Add("角色等级与突破不符");
    if(!StatInteger(c["cons"],0,6))errors.Add("命之座无效");
    int[] limit=[1,1,2,4,6,8,10];
    if(c["talents"] is not Arr {Count:3} t||t.Any(n=>!StatInteger(n,1,limit[Math.Clamp(c["ascension"].I(),0,6)])))errors.Add("请核对基础天赋等级");
   }
   if(invalid.Contains(owner))errors.Add("圣遗物部位无效");
   var missing=new List<string>();
   for(int i=5;i>=0;i--){
    var part=EquippedParts[i];
    if(!parts.TryGetValue((owner,i),out var same)){missing.Insert(0,part);continue;}
    if(same.Count!=1){errors.Add(part+"重复占用");continue;}
    var gear=entry.Gear[i]=same[0];
    var key=gear["key"].Str();
    if(gear["omit"].Yes()){errors.Add(part+"已忽略");continue;}
    if(i==5){
     J w=db["weapons"][key];
     if(w==null||key=="labblueprint"||gear["usable"]?.Yes()==false)errors.Add("武器暂不支持");
     else if(gear["type"].Str()!=w["type"].Str()||known&&w["type"].Str()!=card["type"].Str())errors.Add("武器类型不匹配");
     else if(!ValidAscension(gear,false)||w["star"].I()!=gear["star"].I()||
      !StatInteger(gear["refine"],1,w["star"].I()<=2?1:5))errors.Add("武器等级、突破或精炼无效");
    }else if(EquippedArtifactIssue(gear,i) is string issue)errors.Add(part+issue);
   }
   // Only genuinely absent artifact slots qualify. Duplicate or broken rows
   // still block the entire preview, even if another slot is also missing.
   bool gaps=errors.Count==0&&entry.Gear[5]!=null&&missing.Count>0;
   if(missing.Count>0)errors.Insert(0,"缺"+string.Join("、",missing));
   if(errors.Count!=0&&!gaps)continue;

   var weapon=entry.Gear[5];
   var pieces=new Arr();
   for(int i=0;i<5;i++){
    var gear=entry.Gear[i];
    if(gear==null){
     // The plan format requires five entries, even for a slot worth zero.
     // Neither these placeholders nor the resulting member enter Member.
     var blank=new Arr();for(int j=0;j<4;j++)blank.Add(new Arr("",0));
     pieces.Add(McpObj(("set",""),("main",db["mains"][i][0].Str()),("value",0),("subs",blank)));
     continue;
    }
    var subs=gear["subs"].Copy().AsArray();
    while(subs.Count<4)subs.Add(new Arr("",0));
    pieces.Add(McpObj(("set",gear["key"].Str()),("main",gear["main"].Str()),("value",gear["value"].Copy()),("subs",subs)));
   }
   // Only the values consumed by the engine enter a plan. Never copy a source,
   // item identifier, acquisition date or inactive roll, even for local use.
   var built=McpObj(("id",id),("level",c["level"].I()),("cap",c["cap"].I()),("cons",c["cons"].I()),("talents",c["talents"].Copy()),
    ("weapon",weapon["key"].Str()),("wl",weapon["level"].I()),("wcap",weapon["cap"].I()),("refine",weapon["refine"].I()),
    ("pieces",pieces),("hp",100),("energy",-1),("params",""),("wp",""));
   if(gaps){
    entry.GapBaseline=built;
    entry.Missing=Enumerable.Range(0,5).Where(i=>entry.Gear[i]==null).ToArray();
   }else entry.Member=built;
  }
  return index;
 }
 static bool StatInteger(J v,int min,int max)=>v?.GetValueKind()==JsonValueKind.Number&&v.D(-1)>=min&&v.D(-1)<=max&&v.D()==v.I();
 static bool ValidAscension(J x,bool actor){
  int[] caps=[20,40,50,60,70,80,90];
  if(!StatInteger(x["ascension"],0,!actor&&x["star"].I()<=2?4:6))return false;
  int stage=x["ascension"].I(),level=x["level"].I();
  int cap=actor&&stage==6&&level>90?(level>95?100:95):caps[stage];
  return StatInteger(x["cap"],cap,cap)&&StatInteger(x["level"],stage==0?1:caps[stage-1],cap);
 }
 string EquippedArtifactIssue(J gear,int slot){
  var key=gear["key"].Str();
  if(!gear["usable"].Yes()||key is "" or "labblueprintset"||db["sets"][key]==null)return "套装仅存档";
  if(EarlySets.Crown(key)&&slot!=4)return "使用了仅限理之冠的套装";
  if(db["setStars"]?[key] is Arr stars&&!stars.Any(star=>star.I()==gear["star"].I()))return "套装星级不符";
  return ValidStats(gear,slot)?null:"词条无效";
 }
 bool ValidStats(J piece,int part){
  static bool Positive(J n)=>n?.GetValueKind()==JsonValueKind.Number&&n.D() is >0 and <=99999;
  var key=piece["main"].Str();
  if(!db["mains"][part].AsArray().Any(x=>x.Str()==key)||!Positive(piece["value"])||piece["subs"] is not Arr {Count:<=4} stats)return false;
  var seen=new HashSet<string>{key};
  return stats.All(s=>s is Arr {Count:2}&&seen.Add(s[0].Str())&&db["subKeys"].AsArray().Any(x=>x.Str()==s[0].Str())&&Positive(s[1]));
 }
 static string EquipmentBlock(J p,int slot,EquippedBuild entry,bool gaps=false){
  var team=p["team"].AsArray();
  if(slot<0||slot>=4||slot>team.Count)return "只能选择原队员或下一空位";
  var old=team.At(slot);
  if(old?["avatar"]!=null)return "自定义角色请在角色工坊调整";
  if(old!=null&&old["id"].Str()!=entry.Id)return "该位置与背包角色不一致，请先更换队员";
  if(old?["equipment"] is Obj {Count:>0}||old?["weapon"].Str()=="labblueprint"||
     old?["pieces"] is Arr pieces&&pieces.Any(x=>x["set"].Str()=="labblueprintset")||
     p["blueprints"] is Arr mounts&&mounts.Any(x=>x["who"].I(-1)==slot||x["who"].Str()==entry.Id))return "该位置挂载了自定义装备，请先核对或卸下";
  if(team.Where((_,i)=>i!=slot).Any(x=>GearOwner(x["id"].Str())==GearOwner(entry.Id)))return "队内已有该角色或另一元素的旅行者";
  if(!entry.Ready&&!(gaps&&entry.GapBaseline!=null))return entry.Summary;
  return entry.Reserved(p);
 }
 static J EquippedMember(J p,int slot,EquippedBuild entry){
  var block=EquipmentBlock(p,slot,entry);
  WorkRequire(block==null,block,"equipped_unavailable");
  return WithScannedBuild(p["team"].At(slot),entry.Member);
 }
 static J WithScannedBuild(J old,J member){
  if(old==null)return member.Copy();
  // Preserve unrelated character options and the original action stream.
  var next=old.Copy();
  foreach(string k in new[]{"level","cap","cons","talents","weapon","wl","wcap","refine","pieces"})next[k]=member[k].Copy();
  if(old["weapon"].Str()!=next["weapon"].Str())next["wp"]="";
  return next;
 }
 // Validate the entire selection before changing even the caller's scratch plan.
 static void UseEquipped(J p,Dictionary<string,EquippedBuild> source,IEnumerable<(int Slot,string Id)> request){
  var selected=request.ToArray();
  WorkRequire(selected.Length is >=1 and <=4&&selected.Select(v=>v.Slot).Distinct().Count()==selected.Length&&
   selected.Select(v=>GearOwner(v.Id)).Distinct().Count()==selected.Length,"请选择不重复的队员与位置");
  var pending=new List<(int Slot,J Member)>();
  foreach(var (slot,id) in selected){
   WorkRequire(source.TryGetValue(id,out var entry),"所选背包没有此角色","character_not_found");
   pending.Add((slot,EquippedMember(p,slot,entry)));
  }
  foreach(var (slot,member) in pending)WorkPutMember(p,slot,member);
 }
}
