using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryShelf {
  // The combined list is a view only. Do not add synthetic rows to the
  // inventory snapshot, export, history, or optimizer.
  IEnumerable<InventoryLine> AccountRows(InventorySnapshot snapshot){
   var synced=roster?["characters"]?.Pairs().Where(z=>win.people.ContainsKey(z.Key)&&z.Value?["c"]?["id"].Str()==z.Key)
    .ToDictionary(z=>z.Key,z=>z.Value)??new Dictionary<string,J>();
   if(snapshot!=null)foreach(var item in snapshot.Items){
    J sync=null;
    if(item["kind"].Str()=="characters")synced.Remove(item["key"].Str(),out sync);
    yield return new InventoryLine(win,item,sync:sync);
   }
   foreach(var (id,sync) in synced){
    var c=sync["c"];
    var item=new Obj{{"kind","characters"},{"id","sync-"+id},{"key",id},{"name",win.Name(id)},{"level",c["level"].I()},
      {"cons",c["cons"].I()},{"element",win.people[id]["el"].Str()},{"updated",sync["time"].Str()},{"source",sync["source"].Str()}};
    yield return new InventoryLine(win,item,sync:sync,syncedOnly:true);
   }
  }
  bool CheckRoster(string uid){
   if(!HasSelectedUid||uid!=SelectedUid||rosterText==null||ReadSynced()!=rosterText){
    status.Text="同步记录已变化，请刷新后重新选择。";return false;
   }
   return true;
  }
  int choiceVersion;
  internal async Task EquipSyncedTeam(){
   if(quickApplying||!IsLoaded||roster==null)return;
   var uid=SelectedUid;var request=ticket;
   var revision=win.planRevision;var document=win.planDocument;var before=win.plan.ToJsonString();
   bool Current()=>IsLoaded&&uid==SelectedUid&&request==ticket;
   try{
    quickApplying=true;
    if(!CheckRoster(uid))return;
    var candidate=win.plan.Copy();int n=0,partial=0;
    for(int i=0;i<win.Team.Count;i++){
     var old=win.Team[i];string id=old["id"].Str();
     var record=roster["characters"][id];
     if(record?["c"] is not J c||c["id"].Str()!=id||ProtectedSlot(candidate,i))continue;
     if(record["count"].I()<5){partial++;continue;}
     var next=ImportedBuild(old,c);if(J.DeepEquals(next,old))continue;
     WorkPutMember(candidate,i,next);n++;
    }
    var skipped=partial>0?$"已跳过 {partial} 名缺件队员。":"";
    if(n==0){syncStatus.Text="没有可更新的同名队员。"+skipped;return;}
    syncStatus.Text="正在核对全队配装…";
    await Bridge("check",candidate);
    if(!Current())return;
    if(!CheckRoster(uid)){syncStatus.Text=status.Text;return;}
    if(revision!=win.planRevision||document!=win.planDocument||before!=win.plan.ToJsonString()){
     syncStatus.Text="排轴已变化，未带入配装。请重新核对。";return;
    }
    syncStatus.Text=$"已从同步记录更新 {n} 名同名队员。"+skipped;
    CommitTeam(candidate,syncStatus.Text);
   }catch(Exception ex){if(Current())syncStatus.Text=ex.Message;}
   finally{quickApplying=false;}
  }
  internal static bool ProtectedSlot(J p,int i,bool protectActor=true){
   var old=p["team"].At(i);
   return old!=null&&((protectActor&&old["avatar"]!=null)||old["equipment"] is Obj {Count:>0}||old["weapon"].Str()=="labblueprint"||
    old["pieces"] is Arr pieces&&pieces.Any(x=>x["set"].Str()=="labblueprintset")||
    p["blueprints"] is Arr mounts&&mounts.Any(x=>x["who"].I(-1)==i||x["who"].Str()==old["id"].Str()));
  }
  void CommitTeam(J candidate,string message,bool keepOpen=false){
   win.WorkAtomic(()=>{win.plan=candidate;win.Mark();win.Reload();});
   win.WorkPlanChanged();
   win.status.Text=status.Text=message+"  排轴已更新，可撤销。";
   if(!keepOpen)close?.Invoke();
  }
  int PreferredSlot(string id){
   var same=Enumerable.Range(0,win.Team.Count).FirstOrDefault(i=>win.Team[i]["id"].Str()==id,-1);
   if(same>=0)return same;
   if(targetSlot>=0&&targetSlot<4&&targetSlot<=win.Team.Count)return targetSlot;
   return win.Team.Count<4?win.Team.Count:-1;
  }
  string BlockReason(J candidate,int slot,string id,EquippedBuild build,bool synced){
   if(slot<0||slot>win.Team.Count||slot>=4)return "队伍已满，请选要替换的队员。";
   if(ProtectedSlot(candidate,slot))return "该位置使用了自定义角色或装备，请先在工坊核对。";
   if(win.Team.Where((_,i)=>i!=slot).Any(x=>GearOwner(x["id"].Str())==GearOwner(id)))return "队内已有该角色或另一元素的旅行者。";
   if(synced)return null;
   if(build==null||!build.Ready)return build?.Summary??"档案缺少可用的配装。";
   return build.Reserved(candidate);
  }
  internal async Task<bool> QuickEquip(InventoryLine row,int slot,bool synced,bool keepOpen=false){
   if(quickApplying||!IsLoaded||Selected==null||TableView.SelectedItem!=row||row.Type!="characters")return false;
   if(win.busy||!win.FinishWorkspaceInput()){QuickNotice("当前排轴暂不能调整，请稍后再试。");return false;}
   var snapshot=Snapshot;var uid=SelectedUid;int request=ticket,choice=choiceVersion;
   var revision=win.planRevision;var document=win.planDocument;var before=win.plan.ToJsonString();
   bool Current()=>IsLoaded&&choiceVersion==choice&&ticket==request&&Snapshot==snapshot&&SelectedUid==uid&&TableView.SelectedItem==row;
   bool Fresh(){
    if(!Current())return false;
    if(win.busy){QuickNotice("模拟正在运行，未改变队伍。");return false;}
    if(revision!=win.planRevision||document!=win.planDocument||before!=win.plan.ToJsonString()){
     status.Text="排轴已变化，请重新选择队员。";return false;
    }
    if(synced)return CheckRoster(uid);
    if(snapshot!=null&&InventoryStore.Unchanged(snapshot.Profile))return true;
    status.Text="背包已变化，请刷新后重新选择。";return false;
   }
   try{
    quickApplying=true;
    if(!Fresh())return false;
    var candidate=win.plan.Copy();
    string id=row.Item["key"].Str();
    var build=equipment?.GetValueOrDefault(id);
    string why=BlockReason(candidate,slot,id,build,synced);
    if(why!=null){QuickNotice(why);return false;}
    var old=win.Team.At(slot);
    bool replace=old!=null&&old["id"].Str()!=id;
    if(synced){
     if(row.Sync?["c"] is not J c||c["id"].Str()!=id)return false;
     WorkPutMember(candidate,slot,ImportedBuild(old,c));
    }else if(replace){
     WorkPutMember(candidate,slot,build.Member);
    }else UseEquipped(candidate,equipment,[(slot,id)]);
    if(J.DeepEquals(candidate,win.plan)){QuickNotice("该角色配装已与排轴一致。");return false;}
    QuickNotice("正在核对 "+row.Name+" 的配装…");
    await Bridge("check",candidate);
    if(!Fresh())return false;
    CommitTeam(candidate,$"已将{row.Name}的{(synced?"同步":"背包")}配装带入第 {slot+1} 位。",keepOpen);
    return true;
   }catch(Exception ex){if(Current())status.Text=ex.Message;return false;}
   finally{quickApplying=false;}
  }
  readonly UniformGrid partyStrip=new();
  bool showingSync;
  void RefreshParty(){
   if(TableView.SelectedItem is InventoryLine {Type:"characters"} row)ShowCharacter(row,showingSync);
  }
  RoleDrag StartRole(){
   if(quickApplying||Selected==null||TableView.SelectedItem is not InventoryLine {Type:"characters"} row)return null;
   var version=choiceVersion;var request=ticket;var revision=win.planRevision;
   bool sync=showingSync;
   string id=row.Item["key"].Str();
   string Why(int slot)=>!IsLoaded||request!=ticket||choiceVersion!=version||TableView.SelectedItem!=row||
    revision!=win.planRevision?"档案、配装或队伍已变化，请重新拖动。":
    BlockReason(win.plan,slot,id,equipment?.GetValueOrDefault(id),sync);
   async Task Apply(int slot){
    if(Why(slot) is string warning){QuickNotice(warning);return;}
    await QuickEquip(row,slot,sync,keepOpen:true);
   }
   return new RoleDrag(row.Name,-1,Why,Apply,QuickNotice);
  }
  void ShowCharacter(InventoryLine row,bool synced){
   if(TableView.SelectedItem!=row)return;
   showingSync=synced;
   win.FillTeamStrip(partyStrip);partyTargets.Visibility=Visibility.Visible;
   void Changed(){
    choiceVersion++;
    if(quickMessage!=null&&status.Text==quickMessage)status.Text=accountHint.Text;
    quickMessage=null;
   }
   Changed();
   CancelPanel();
   details.Children.Clear();info.ScrollToTop();
   string id=row.Item["key"].Str();
   // The list is hidden in the compact detail view. Keep the current build
   // draggable from here without requiring a return to the grid.
   var title=Docked(T(row.Name,win.people.ContainsKey(id)?win.ColorOf(id):Gold,16,true),
    right:T("拖入队伍",Dim,11));
   title.Background=Brushes.Transparent;title.Cursor=Cursors.SizeAll;
   title.ToolTip="拖动 "+row.Name+" 到下方或主窗口的队伍位置，可添加、替换或更新配装。";
   win.DragSource(title,StartRole);
   details.Children.Add(title);
   if(row.Sync!=null&&!row.SyncedOnly){
    details.Children.Add(Wrap(Btn("背包配装",()=>ShowCharacter(row,false),!synced),
     Btn("同步配装",()=>ShowCharacter(row,true),synced)));
   }
   var build=equipment?.GetValueOrDefault(id);
   var team=win.Team;
   int target=PreferredSlot(id);
   var c=row.Sync?["c"];
   var origin=synced?row.Sync["source"].Str():row.Source=="Inventory_Kamera"?"Kamera":row.Source;
   details.Children.Add(Para(origin+"  ·  "+(synced?Day(row.Sync["time"]):row.Time),Dim));
   var pos=Pick(team.Select((m,i)=>(i+1)+"  "+win.Name(m["id"].Str())).Concat(team.Count<4?new[]{"＋ 添加到队伍"}:Array.Empty<string>()),target,null,162);
   var action=Btn("加入队伍",async()=>await QuickEquip(row,pos.SelectedIndex,synced),true,"只带入上面选中的这套配装。原始记录保持不变，可在排轴中撤销。");
   var reason=Para("",Gold);
   void Update(){
    int slot=pos.SelectedIndex;
    string why=BlockReason(win.plan,slot,id,build,synced);
    if(why==null&&team.At(slot) is J current&&current["id"].Str()==id&&
       J.DeepEquals(current,synced?ImportedBuild(current,c):EquippedMember(win.plan,slot,build)))why="已与排轴一致";
    action.Content=slot<0?"选择队员":slot==team.Count?"加入队伍":team.At(slot)?["id"].Str()==id?"更新配装":"替换 "+win.Name(team[slot]["id"].Str());
    if(why==null&&synced&&row.Sync["count"].I()<5)action.Content+="（有缺件）";
    action.IsEnabled=why==null;
    reason.Text=why??(!synced?"背包配装齐全":row.Sync["count"].I()<5?"同步记录有缺件，请核对后再载入。":"");
    reason.Foreground=B(why==null&&!synced?Green:Gold);
    reason.Visibility=reason.Text==""?Visibility.Collapsed:Visibility.Visible;
   }
   pos.SelectionChanged+=(_,_)=>{Changed();Update();};Update();
   details.Children.Add(Wrap(T("位置",Dim,12),pos));
   details.Children.Add(reason);
   action.MinHeight=32;
   details.Children.Add(action);
   if(!synced)details.Children.Add(Btn("核对已装备配装",()=>Equipped(id),false,"核对逐件差异、试算，或检查缺件。"));
   if(!synced){
    details.Children.Add(Para($"{row.Value}    {row.Who}\n基础天赋   "+string.Join(" / ",row.Item["talents"].AsArray().Select(n=>n.Str()))));
    if(build?.Gear[5] is J weapon)details.Children.Add(Para($"{weapon["name"]}   Lv.{weapon["level"]}   精{weapon["refine"]}"));
    CharacterPanel(build?.Member??build?.GapBaseline,null,build?.Missing.Length>0,build?.Summary);
    if(build!=null)foreach(var part in build.Gear.Take(5).Where(x=>x!=null)){
     var item=new InventoryLine(win,part);
     details.Children.Add(Para(item.Name+"  "+item.Value,Blue));
    }
    details.Children.Add(new Expander{Header="来源与练度明细",Foreground=B(Dim),Content=Para(win.InventoryDetail(row.Item),White),Margin=M(4,6)});
    return;
   }
   var description="Lv."+c["level"]+"   "+c["cons"]+" 命\n"+win.db["weapons"][c["weapon"].Str()]["name"]+
    "   Lv."+c["wl"]+"   精"+c["refine"]+"\n天赋   "+string.Join(" / ",c["talents"].AsArray().Select(x=>x.Str()));
   details.Children.Add(Para(description));
   CharacterPanel(c,row.Sync["panel"],row.Sync["count"].I()<5||row.Sync["notes"].AsArray().Any(n=>n.Str().Contains("未识别")||n.Str().Contains("未知套装")));
   var equipmentText=string.Join("\n",c["pieces"].AsArray().Select((a,i)=>win.db["parts"][i]+"   "+(win.db["sets"][a["set"].Str()].Str() is {Length:>0} s?s:"散件")+
    "\n"+win.InventStat(a["main"].Str(),a["value"])))+"\n\n"+string.Join("  ",row.Sync["notes"].AsArray().Select(n=>n.Str()));
   var text=Para("");BattleColors.Highlight(text.Inlines,equipmentText.TrimEnd());details.Children.Add(text);
  }
 }
}
