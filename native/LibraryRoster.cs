namespace Rotation;

partial class MainWin {
 // A plan may pin an older version of this ID in the character picker.
 // Dragging a publication must use the selected registration, not that pin.
 J PublishedMember(string id,int slot,ModCatalog catalog=null){
   var next=ReleaseInputs.NewMember(actors.Members[id].Copy());
   var old=Team.At(slot);
   if(old?["id"].Str()!=id)return next;
   var updated=old.Copy();
   new ReleaseUpgrade(catalog??new ModCatalog(Home),db).PreserveActor(old["avatar"],next["avatar"],next["avatar"]["name"].Str());
   updated["avatar"]=next["avatar"].Copy();
   return updated;
 }
 RoleDrag LibraryRole(string id,string name,int revision,Func<bool> valid,Action<string> notice,ModCatalog catalog=null){
   var version=planRevision;
   bool builtin=revision==0;
   string Why(int slot){
     if(!valid()||version!=planRevision)return "队伍或选择已变化，请重新拖动。";
     if(slot<0||slot>Team.Count||slot>=4)return "请选择有效的队伍位置。";
     if(Team.Where((_,i)=>i!=slot).Any(m=>GearOwner(m["id"].Str())==GearOwner(id)))return "队内已有该角色或其他元素的旅行者。";
     if(!builtin&&(!actors.Packages.TryGetValue(id,out var pkg)||!pkg["enabled"].Yes()||
       pkg["actor"]["revision"].I()!=revision||!actors.Members.ContainsKey(id)))return "角色版本已变化或停用，请刷新后再选。";
     if(builtin&&(!people.TryGetValue(id,out var card)||card["default"]==null))return "找不到内置角色的默认配装。";
     var old=Team.At(slot);
     if(old?["id"].Str()==id){
       if(builtin)return "该位置已有此角色，原配装保留。";
       if(old["avatar"]?["revision"].I()>=revision)return "队内已有相同或更新的版本，保留原配装。";
       if(old["avatar"]?["type"].Str()!=actors.Members[id]["avatar"]["type"].Str())return "武器类型已改变，请先调整配装。";
     }else if(InventoryShelf.ProtectedSlot(plan,slot,protectActor:false))
       return "该位置有自定义装备或挂载，请先在工坊核对。";
     return null;
   }
   Task Assign(int slot){
     if(!busy&&FinishWorkspaceInput()&&Why(slot)==null){
       var member=builtin?people[id]["default"]:PublishedMember(id,slot,catalog);
       if(SetMember(slot,member))notice($"已将{name}放到 {slot+1} 号位，可撤销。");
     }
     return Task.CompletedTask;
   }
   return new RoleDrag(name,-1,Why,Assign,notice);
 }

 sealed partial class ModManager {
   static bool CanJoin(ModEntry entry)=>entry is {Kind:"actor",State:ModState.Native or ModState.Published};
   void RefreshParty()=>w.FillTeamStrip(party);
   void ShowHint(){
     if(Selected is not {Kind:"actor"} actor){Tell("双击编辑对象，已入队的角色保留原版本。");return;}
     Tell(actor.State switch{
       ModState.Native=>"拖到队伍位置加入或替换，使用默认配装。双击创建副本。",
       ModState.Published=>"拖到队伍位置加入或替换，拖到同名旧版可更新并保留配装。",
       ModState.Disabled=>"该角色已停用，启用后可拖入队伍。",
       ModState.Draft=>"草稿需保存并注册后才能拖入队伍。",
       _=>"请选择已发布的角色版本入队。"
     });
   }
   internal RoleDrag StartRole(){
     var item=Selected;
     if(!CanJoin(item)){ShowHint();return null;}
     return w.LibraryRole(item.Id,item.Name,item.Revision,
       ()=>IsLoaded&&IsEnabled&&ReferenceEquals(item,Selected),text=>Tell(text),catalog);
   }
 }
}
