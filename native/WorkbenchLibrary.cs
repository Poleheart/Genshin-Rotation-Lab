namespace Rotation;

partial class MainWin {
 // The desktop picks a single profile. Only the in-memory aliases cross the
 // bridge. Never pass the profile header, source batches, notes or roster uid.
 sealed class WorkProfile {
  readonly string uid,labelUid;
  internal readonly InventorySnapshot Bag;
  internal readonly Obj Roster;
  internal readonly string Id=McpId();
  internal readonly HashSet<string> Scope;
  internal readonly Dictionary<string,string> Items;
  internal readonly Dictionary<string,string> Originals=new();
  internal string Caption=>(labelUid==""?"离线背包":"UID "+InventoryUid(labelUid))+" · "+string.Join("、",Scope.Select(KindLabel));
  internal static string KindLabel(string key)=>key=="roster"?"练度与配装":InventoryView.Label(key);
  internal WorkProfile(string uid,InventorySnapshot bag,IEnumerable<string> scope=null){
   var requested=scope?.ToHashSet();
   Scope=new[]{"roster"}.Concat(InventoryView.Kinds)
    .Where(k=>(requested==null||requested.Contains(k))&&(k=="roster"?uid!="":bag!=null)).ToHashSet();
   WorkRequire(Scope.Count>0,"请勾选至少一项可用内容。");
   labelUid=uid;this.uid=Scope.Contains("roster")?uid:"";
   Roster=this.uid==""?new Obj():ReadRoster(this.uid)["characters"].AsObject();
   if(bag!=null&&Scope.Any(k=>k!="roster")){
    WorkRequire(uid==bag.Profile.Uid,"练度和背包不属于同一档案。");
    // Never expose the unselected items or receipt/history to a study, including
    // indirectly via budget figures, ownership, aliases or counts.
    var items=McpArr(bag.Items.Where(x=>Scope.Contains(x["kind"].Str())).Select(x=>{
     var copy=x.Copy().AsObject();copy.Remove("obtained");return copy;
    }));
    Bag=new(bag.Profile,new Obj{["items"]=items},[],null);
   }
   Items=Bag?.Items.ToDictionary(t=>t["id"].Str(),t=>"i"+McpId())??new();
  }
  internal void RequireSection(string key)=>WorkRequire(Scope.Contains(key),"本次未共享"+KindLabel(key)+"。请在桌面选择相应栏目。","section_not_shared");
  internal bool Fresh(){
   try{return (Bag==null||InventoryStore.Unchanged(Bag.Profile))&&(uid==""||J.DeepEquals(Roster,ReadRoster(uid)["characters"]));}
   catch{return false;}
  }
  internal string Original(string alias){
   if(Originals.Count==0)foreach(var (k,v) in Items)Originals.Add(v,k);
   return Originals.TryGetValue(alias,out var id)?id:throw new McpException("unknown_item","只接受所选档案本次返回的物品编号");
  }
  internal Obj Info()=>McpObj(("profileId",Id),("characters",Roster.Count),("items",Items.Count),("hasInventory",Bag!=null),("sections",McpStrings(Scope.Order())));
 }
 void SelectWorkProfile(WorkGrant g,WorkProfile selected){
  WorkRequire(g!=null&&g==workGrant&&mcp.Running,"工作台授权已变化，请关闭后重新选择","permission_denied");
  if(g.Profile!=null){
   string client=g.Owner;
   SetWorkMode(g.Mode);workGrant.Owner=client;
  }
  workGrant.Profile=selected;mcp.Notify();
 }
 void ChooseWorkProfile(){
  var g=workGrant;if(g==null)return;
  var profiles=InventoryStore.List();var folder=Path.Combine(Home,"roster");
  var rows=profiles.Select(p=>(uid:p.Uid,bag:p,label:InventoryProfileText(p)+" · 背包 "+p.Count)).ToList();
  if(Directory.Exists(folder))foreach(var key in Directory.EnumerateFiles(folder,"*.json").Select(Path.GetFileNameWithoutExtension)
    .Where(k=>Regex.IsMatch(k,@"\A[0-9]{9,10}\z")&&!profiles.Any(p=>p.Uid==k)).Order())
   rows.Add((key,null,"UID "+InventoryUid(key)+" · 仅本机练度"));
  if(rows.Count==0&&g.Profile==null){Warn("请先在「练度与背包」导入练度或背包。");return;}
  var d=Dialog(mcpWindow,"本次连接使用的练度与背包",655,430);
  var list=new ListBox{ItemsSource=rows.Select(x=>x.label).ToList(),Background=B(PanelBg),Foreground=B(White)};
  var info=Para("仅授权本次连接。勾选的内容可以交给模型，未勾选的栏目不参与背包试配。账号、原始文件和登录信息不传出。"+(g.Profile!=null?"更换或取消选择会清除本次连接的临时任务和提案。":""),Gold);
  var boxes=new[]{"roster"}.Concat(InventoryView.Kinds).ToDictionary(k=>k,k=>Check(k=="roster"?"练度库（含成套配装）":"背包 · "+InventoryView.Label(k),false,_=>{}));
  var sectionPanel=Wrap(boxes.Values.ToArray());
  void ShowAvailable(){
   foreach(var (key,b) in boxes){
    b.IsEnabled=list.SelectedIndex>=0&&(key=="roster"?rows[list.SelectedIndex].uid!="":rows[list.SelectedIndex].bag!=null);
    b.IsChecked=false;
   }
  }
  list.SelectionChanged+=(_,_)=>ShowAvailable();ShowAvailable();
  var sections=Col(Docked(T("允许读取的栏目",Blue,13,true),right:Btn("全部勾选",()=>{foreach(var check in boxes.Values)check.IsChecked=check.IsEnabled;})),sectionPanel);
  void PickProfile(bool clear){
   try{
    if(!clear&&list.SelectedIndex<0){info.Text="请先选中一个档案。";return;}
    WorkProfile next=null;
    if(!clear){
     var row=rows[list.SelectedIndex];
     var chosen=boxes.Where(p=>p.Value.IsEnabled&&p.Value.IsChecked==true).Select(p=>p.Key).ToArray();
     if(chosen.Length==0){info.Text="请先勾选本次允许读取的栏目。";return;}
     next=new(row.uid,row.bag==null||!chosen.Any(k=>k!="roster")?null:InventoryStore.Load(row.bag.Id),chosen);
    }
    SelectWorkProfile(g,next);d.DialogResult=true;
   }catch(Exception ex){info.Text=ex.Message;}
  }
  var buttons=Wrap(Btn("使用所选档案",()=>PickProfile(false),true),Btn("取消",d.Close));
  if(g.Profile!=null)buttons.Children.Add(Btn("停止共享这份档案",()=>PickProfile(true)));
  d.Content=Block(Docked(list,top:info,bottom:Col(sections,buttons)),Bar,12);d.ShowDialog();
 }
 static WorkProfile WorkSelected(WorkGrant grant,string id=null,bool inventory=false){
  var s=grant?.Profile;
  WorkRequire(s!=null&&(id==null||s.Id==id),"请先在桌面「AI 连接」中选择要使用的练度与背包，再读 get_context.workbench.profile","profile_required");
  WorkRequire(!inventory||s.Bag!=null,"所选档案没有背包","profile_required");
  WorkRequire(s.Fresh(),"练度或背包已更新，请在桌面重新选择该档案","profile_changed");
  return s;
 }
 static Obj WorkSubset(J item,params string[] keys){
  var obj=new Obj();foreach(var key in keys)if(item[key]!=null)obj[key]=item[key].Copy();return obj;
 }
 static Obj WorkBuild(J build){
  var safe=WorkSubset(build,"id","level","cap","cons","talents","weapon","wl","wcap","refine");
  if(build["pieces"] is Arr parts)safe["pieces"]=McpArr(parts.Select(t=>WorkSubset(t,"set","main","value","subs")));
  return safe;
 }
 Dictionary<string,EquippedBuild> WorkEquipped(WorkProfile target){
  // Matching depends on all three sections. Even a count would reveal unshared gear.
  foreach(string kind in new[]{"characters","weapons","artifacts"})target.RequireSection(kind);
  return EquippedIndex(target.Bag);
 }
 Obj ReadWorkLibrary(Obj args){
  var g=RequireWork(args);
  var s=WorkSelected(g,McpText(args,"profileId"));
  var kind=McpText(args,"section");
  if(args.ContainsKey("unleveledOnly")){
   WorkRequire(kind=="equipped","含 +0 筛选仅用于已装备配装。");
   WorkBool("unleveledOnly","只显示穿戴 +0 圣遗物的角色").Check(args);
  }
  if(kind is "gapOptions" or "swapOptions")return ReadGapCounts(args,g,s,kind=="swapOptions");
  WorkRequire(!args.ContainsKey("fillMissing")&&!args.ContainsKey("swapEquipped")&&!args.ContainsKey("allParts")&&!args.ContainsKey("gapFilters"),"请在 gapOptions 或 swapOptions 栏目查询可用数量。");
  WorkRequire(kind is "roster" or "equipped"||InventoryView.Kinds.Contains(kind),"请选择练度、已装备配装、角色、武器、圣遗物或材料");
  if(kind!="equipped")s.RequireSection(kind);
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",25,1,100);
  string query=McpText(args,"query").Trim(),owner=McpText(args,"equippedBy");int slot=McpReadInt(args,"part",-1);
  WorkRequire(kind is "weapons" or "artifacts"||!args.ContainsKey("equippedBy"),"只有武器和圣遗物可按装备者筛选");
  WorkRequire(kind=="artifacts"||!args.ContainsKey("part"),"只有圣遗物可筛选部位");
  bool Match(string key,string name)=>query==""||(key+" "+name).Contains(query,StringComparison.OrdinalIgnoreCase);
  var equipped=kind=="equipped"?WorkEquipped(s):null;
  var matched=new Dictionary<string,EquippedChoice>();
  if(equipped!=null)for(int i=0;i<Team.Count;i++){
   var id=Team[i]["id"].Str();
   matched[id]=MatchEquipped(plan,i,id,equipped.GetValueOrDefault(id));
  }
  IEnumerable<Obj> Entries(){
   if(equipped!=null){
    foreach(var entry in equipped.Values.OrderBy(x=>x.Id,StringComparer.Ordinal)){
     if(!Match(entry.Id,entry.Title)||args["unleveledOnly"].Yes()&&entry.Unleveled==0)continue;
     var inTeam=matched.TryGetValue(entry.Id,out var row);
     row??=MatchEquipped(plan,Team.Count<4?Team.Count:-1,entry.Id,entry);
     yield return McpObj(("id",entry.Id),("name",entry.Title),("ready",entry.Ready),("inTeam",inTeam),("slot",row.Slot),
      ("allowed",row.Allowed),("unchanged",row.Same),("note",row.Note),("issues",McpStrings(entry.Issues)),
      ("count",entry.Count),("locked",entry.Locked),("pinned",entry.Pinned),("inactive",entry.Inactive),
      ("artifactLevels",McpArr(entry.ObservedSlots.Select(i=>McpObj(("slot",i),("star",entry.Gear[i]["star"].I()),("level",entry.Gear[i]["level"].I()))))),
      ("missingSlots",McpArr(entry.Missing.Select(i=>(J)i))),("build",entry.Ready?WorkBuild(entry.Member):null));
    }
    yield break;
   }
   if(kind=="roster"){
    foreach(var (key,value) in s.Roster){
     if(!people.ContainsKey(key)||value?["c"] is not Obj c||!Match(key,Name(key)))continue;
     var row=WorkBuild(c);row["name"]=Name(key);yield return row;
    }
    yield break;
   }
   if(s.Bag==null)yield break;
   foreach(var item in s.Bag.Items){
    if(item["kind"].Str()!=kind||!Match(item["key"].Str(),item["name"].Str())||slot>=0&&item["slot"].I()!=slot)continue;
    if(args.ContainsKey("equippedBy")&&(item["location"]==null||item["location"].Str()!=owner))continue;
    var row=WorkSubset(item,"kind","key","name","star","type","element","level","cap","cons","talents","refine","slot","main","value","subs",
     "initial","rollCounts","totalRolls","location","lock","usable","omit","pinned","missing","state","count","unit");
    row["itemId"]=s.Items[item["id"].Str()];row["reserved"]=item["reserve"].Str()!="";
    yield return row;
   }
  }
  int count=0;var selected=new Arr();
  foreach(var entry in Entries())if(count++>=offset&&selected.Count<limit)selected.Add(entry);
  g.Owner??=McpText(args,"_client");
  var answer=McpObj(("profile",s.Info()),("section",kind),("items",selected),("total",count),("nextOffset",McpNextOffset(offset,selected.Count,count)));
  if(equipped!=null){
   answer["revision"]=planRevision;
   answer["team"]=McpArr(matched.Values.Select(t=>McpObj(("slot",t.Slot),("id",t.Key),("allowed",t.Allowed),("note",t.Note))));
   answer["hint"]="team 是当前队伍，items 是背包匹配结果。可将 team 中允许带入的 slot 和 id 列入 library.equipped 的 members。队外角色只能单独加入下一空位。";
  }
  return answer;
 }
 void RegisterWorkLibrary(Action<PlanOp> add){
  var profile=WorkString("profileId","本次所选档案",96,true);
  add(new("library.equipped","带入背包已装备配装","练度库",[profile,
   new("members","要带入的队员","array",true,1,4,Hint:"每项都需 slot（从 0 开始）和 id（角色编号）。从 read_workbench_library 的 equipped 栏目选择。")],(p,a)=>{
    var index=WorkEquipped(WorkSelected(workGrant,a["profileId"].Str()));
    var requests=a["members"].AsArray().Select(item=>{
     WorkCheck(item as Obj,WorkInt("slot","队伍位置",0,3,true),WorkString("id","角色编号",96,true));
     return (item["slot"].I(),item["id"].Str());
    });
    UseEquipped(p,index,requests);
   },"仅带入本人已装备的武器、五件圣遗物和角色练度。需要三栏授权。只允许同名队员或下一空位，缺件、冲突或占用限制会取消整批。"));
  add(new("library.member","选用练度库角色","练度库",[profile,WorkInt("slot","队伍位置",0,3,true),WorkString("id","角色编号",96,true)],(p,a)=>{
   var s=WorkSelected(workGrant,a["profileId"].Str());s.RequireSection("roster");string id=a["id"].Str();int slot=a["slot"].I();
   var c=s.Roster[id]?["c"];WorkRequire(c!=null&&c["id"].Str()==id&&people.ContainsKey(id),"所选练度库没有此角色","character_not_found");
   WorkPutMember(p,slot,ImportedBuild(p["team"].At(slot),c));
  },"沿用桌面载入规则，同一角色保留初始生命值、能量和角色参数。"));
  add(new("library.team","更新同名队员练度","练度库",[profile],(p,a)=>{
   var s=WorkSelected(workGrant,a["profileId"].Str());s.RequireSection("roster");var team=p["team"].AsArray();int count=0;
   for(int i=0;i<team.Count;i++){
    string key=team[i]["id"].Str();var c=s.Roster[key]?["c"];
    if(c==null||c["id"].Str()!=key||!people.ContainsKey(key))continue;
    team[i]=ImportedBuild(team[i],c);count++;
   }
   WorkRequire(count>0,"所选练度库没有队内角色","character_not_found");
  }));
 }
}
