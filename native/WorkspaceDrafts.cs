namespace Rotation;

sealed partial class BlueprintPane {
 // An inline formula/skill draft has its own session. An open parent in another
 // tab is not enough to protect edits to this child.
 internal IEnumerable<BlueprintDoc> WorkspaceChildren(){
   if(activeChild==null)yield break;
   if(activeChild.Session.Dirty)yield return activeChild.Session.Doc;
   foreach(var child in activeChild.WorkspaceChildren())yield return child;
 }
}

partial class MainWin {
 bool LeavingDraft(IEnumerable<Area> removing)=>ConfirmWorkspaceDrafts(removing.ToHashSet(),false);
 bool ConfirmWorkspaceExit()=>workspaceBook==null||
   ConfirmWorkspaceDrafts(workspaceBook.Tabs.SelectMany(t=>t.Root.Leaves()).ToHashSet(),true);

 void KeepChildWorkspace(Area source){
   ForgetBlueprintLayouts();
   // Transfer the live editor, including the child undo stack, to an ordinary
   // independent tab. Old history entries can rebuild their shared root view.
   var saved=PreviousView(source);
   var tab=new WorkspaceTab{
     Name=UniqueTabName(workspaceBook.Tabs,"草稿 · "+blueprints.Doc.Name),Source="draft",
     Root=saved,Original=CloneTree(saved),PlanVersion=planRevision,ReportVersion=reportRevision
   };
   foreach(var owner in workspaceBook.Tabs){
     foreach(var tree in owner.Back.Concat(owner.Forward).Append(owner.Root))
       foreach(var leaf in tree.Leaves().Where(a=>a.Live==saved.Live)){
         leaf.Live=null;leaf.Views=CloneTree(leaf).Views;
       }
   }
   workspaceBook.Tabs.Add(tab);
 }
 bool ConfirmWorkspaceDrafts(HashSet<Area> gone,bool exiting,bool closingDocument=false){
   if(!closingDocument&&gone.Any(a=>a.Live?.Content is StudyWorkspace study&&!study.CanLeave(exiting)))return false;
   if(!closingDocument&&gone.Any(a=>a.Live?.Content is EnemyPane enemy&&!enemy.CanLeave()))return false;
   if(blueprints==null)return true;
   bool IsRoot(Area area)=>area.Live?.Content is BlueprintPane pane&&pane.Session==blueprints;
   bool rootDirty=blueprints.Dirty&&(closingDocument||exiting||gone.Any(IsRoot)&&
     !workspaceBook.Tabs.SelectMany(t=>t.Root.Leaves()).Except(gone).Any(IsRoot));
   var nested=gone.Where(IsRoot).Where(a=>((BlueprintPane)a.Live.Content).WorkspaceChildren().Any()).ToList();
   if(!rootDirty&&nested.Count==0)return true;
   var drafts=nested.Select(a=>(BlueprintPane)a.Live.Content).ToList();
   string folder=Path.Combine(blueprints.Folder,"retained");
   var d=Dialog(this,closingDocument?"关闭蓝图":exiting?"退出前保留蓝图修改":"蓝图有未保存的修改",536,exiting?260:210);
   var error=Para("",Gold);
   void Accept(Action apply){
     try{apply();d.DialogResult=true;}
     catch(Exception ex){error.Text=ex.Message;}
   }
   var save=Btn("保存",()=>Accept(()=>{
     foreach(var pane in drafts)
       if(!pane.ApplyChildren())throw new InvalidOperationException("子图校验未通过或外层已改变。请取消并检查子图中的提示。");
     if(blueprints.Dirty)blueprints.Save();
   }),true);
   bool canKeep=exiting||workspaceBook.Tabs.Count+nested.Count<=MaxWorkspaceTabs;
   var keep=Btn("保留草稿",()=>Accept(()=>{
     if(!exiting){
       foreach(var area in nested)KeepChildWorkspace(area);
       return;
     }
     // Recovery files never replace a published document or change its bindings.
     int i=0;string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+WorkspaceId()[..8];
     foreach(var doc in drafts.SelectMany(p=>p.WorkspaceChildren()).Prepend(blueprints.Doc)){
       var data=Blueprint.Serialize(doc,true);
       Blueprint.Parse(data);
       Atomic(Path.Combine(folder,$"{id}-{i++:00}.json"),data);
     }
     // Keep the recovery copy if a later Closing handler cancels the exit.
     var retained=blueprints;
     string snapshot=retained.Snapshot();
     Closed+=(_,_)=>{if(retained.Snapshot()==snapshot)retained.RemoveCheckpoint();};
   }));
   keep.IsEnabled=canKeep;
   string text=closingDocument?
     (nested.Count>0?"当前蓝图包含未应用的子图，是否一起保存？":"当前蓝图有修改，关闭前是否保存？")+
     "选「不保存」将放弃未保存的修改。":
     exiting?
     "保存会逐层应用子图。保留草稿会把源图和改过的子图分别写成副本，不改原件。可从蓝图的「打开 → 从文件打开」查看。\n"+folder:
     !canKeep?"工作区标签已满。请先取消并关闭其他工作区，或保存修改。":
     nested.Count>0?"保存会逐层应用子图。保留草稿会把未应用的子图移到独立标签，本次会话可继续编辑。":
     "保存会写入原蓝图文件。保留草稿可在本次会话中重新打开蓝图编辑器继续修改。";
   var cancel=Btn("取消",()=>d.DialogResult=false);cancel.IsCancel=true;
   var discard=Btn("不保存",()=>d.DialogResult=true);
   var choices=Row(save,closingDocument?discard:keep,cancel);
   choices.HorizontalAlignment=HorizontalAlignment.Right;
   d.Content=Block(Docked(Scroll(Col(T(blueprints.Doc.Name,White,16,true),Para(text),error)),
      bottom:choices),PanelBg,14);
   return d.ShowDialog()==true;
 }
}
