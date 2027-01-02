namespace Rotation;

partial class MainWin {
 long planRevision,reportRevision;
 bool switchingWorkspace;
 TextComposition composing;
 WeakReference<FrameworkElement> compositionOwner;
 string inputWarning,priorStatus;
 Brush priorStatusColor;
 bool RejectWorkspaceInput(string reason){
   if(inputWarning==null||status.Text!=inputWarning){
     priorStatus=status.Text;priorStatusColor=status.Foreground;
   }
   status.Text=inputWarning=reason;status.Foreground=B(Gold);return false;
 }
 void ClearWorkspaceInputWarning(){
   // A simulation or another task may have posted a newer diagnostic.
   if(inputWarning!=null&&status.Text==inputWarning){
     status.Text=priorStatus;status.Foreground=priorStatusColor;
   }
   inputWarning=priorStatus=null;priorStatusColor=null;
 }
 static T WorkspaceParent<T>(DependencyObject source) where T:DependencyObject {
   for(var p=source;p!=null;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p))
     if(p is T value)return value;
   return null;
 }
 void WatchWorkspaceInput(){
   rootGrid.Focusable=true;rootGrid.FocusVisualStyle=null;
   KeyboardNavigation.SetIsTabStop(rootGrid,false);
   // Blank canvas and title regions do not normally receive keyboard focus.
   // A plain click there should leave text editing just as a button click does.
   rootGrid.MouseDown+=(_,e)=>{
     if(e.ChangedButton!=MouseButton.Left||Keyboard.FocusedElement is not TextBoxBase {IsReadOnly:false} text||
        e.OriginalSource is not DependencyObject hit||WorkspaceParent<TextBoxBase>(hit)!=null||
        WorkspaceParent<ComboBox>(hit)!=null||WorkspaceParent<ScrollBar>(hit)!=null)return;
     if(FinishWorkspaceInput()&&text.IsKeyboardFocused)rootGrid.Focus();
   };
   rootGrid.AddHandler(Keyboard.GotKeyboardFocusEvent,new KeyboardFocusChangedEventHandler((_,e)=>{
     if(currentTab!=null&&e.NewFocus is FrameworkElement target&&target.IsVisible){
       var numeric=WorkspaceParent<NumericField>(target);
       currentTab.Focus=new(numeric??target);
     }
   }),true);
   TextCompositionManager.AddPreviewTextInputStartHandler(this,(_,e)=>{
     if(Keyboard.FocusedElement is TextBoxBase editor){
       compositionOwner=new(editor);composing=e.TextComposition;
     }
   });
   AddHandler(TextCompositionManager.PreviewTextInputEvent,new TextCompositionEventHandler((_,e)=>{
     if(composing==e.TextComposition){composing=null;ClearWorkspaceInputWarning();}
   }),true);
   PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Escape){composing=null;ClearWorkspaceInputWarning();}};
   PreviewMouseDown+=(_,e)=>{
     if(e.OriginalSource is DependencyObject source&&WorkspaceParent<Button>(source) is {} b&&IsWorkspaceButton(b)&&!FinishWorkspaceInput())e.Handled=true;
   };
   PreviewLostKeyboardFocus+=(_,e)=>{
     if(e.NewFocus is Button b&&IsWorkspaceButton(b)&&!FinishWorkspaceInput())e.Handled=true;
   };
 }
 static bool IsWorkspaceButton(Button b)=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("workspace:",StringComparison.Ordinal);
 static T WorkspaceControl<T>(T element,string id,string name) where T:FrameworkElement {
   System.Windows.Automation.AutomationProperties.SetAutomationId(element,"workspace:"+id);
   System.Windows.Automation.AutomationProperties.SetName(element,name);
   element.ToolTip??=name;
   return element;
 }
 bool FinishWorkspaceInput(){
   if(Keyboard.FocusedElement is not FrameworkElement focus){ClearWorkspaceInputWarning();return true;}
   if(composing!=null&&compositionOwner?.TryGetTarget(out var target)==true&&focus==target){
     return RejectWorkspaceInput("请先完成中文输入，再切换工作区。");
   }
   if(WorkspaceParent<NumericField>(focus) is {} n&&!n.CommitWorkspaceInput()){
     return RejectWorkspaceInput("输入的数字格式或范围无效。请更正或按 Esc 取消输入。");
   }
   if(Validation.GetHasError(focus)){
     focus.BringIntoView();return RejectWorkspaceInput("请先更正标出的输入。");
   }
   ClearWorkspaceInputWarning();return true;
 }
 void RestoreWorkspaceFocus(WorkspaceTab tab){
   if(tab.Focus?.TryGetTarget(out var target)!=true)return;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     if(tab==currentTab&&target.IsVisible&&target.IsEnabled&&Window.GetWindow(target)==this&&IsActive)
       target.Focus();
   }));
 }
 bool SwitchWorkspace(WorkspaceTab next){
   if(next==null||!workspaceBook.Tabs.Contains(next)||switchingWorkspace||dragArea!=null||!FinishWorkspaceInput())return false;
   if(currentTab==next)return true;
   var previous=currentTab;
   switchingWorkspace=true;
   try{
     if(areaPopup!=null)areaPopup.IsOpen=false;
     CaptureWorkspaceState();
     currentTab.PlanVersion=planRevision;currentTab.ReportVersion=reportRevision;
     ParkWorkspace();
     foreach(var leaf in workspace.Leaves()){
       if(leaf.Live?.Content is BattlefieldPane map)map.Pause();
       leaf.Panel=null;
     }
     maximized=null;showAllCompact=false;
     currentTab=next;workspaceBook.Active=next.Id;
     bool resumed=next.Root.Leaves().Any(a=>a.Live!=null);
     DrawWorkspace();
     if(ParkedLimit==0)ReleaseReportViews(previous);
     if(resumed&&next.PlanVersion!=planRevision){
       // Editors built against an older plan must not keep a callback to its
       // team, steps, or a replaced JsonNode after an undo in another tab.
       // Rebind only the editors in this tab. Recreating the primary action
       // table while it is parked in another tab detaches its saved focus.
       foreach(var host in sidePanels)DrawSide(host);
       foreach(var host in actionPanels)DrawEditor(host,-1);
       if(next.Root.Leaves().Any(a=>a.Live?.Content==side))DrawSide(side);
       if(next.Root.Leaves().Any(a=>a.Live?.Content==editHost))DrawEditor(editHost,-1);
       foreach(var pane in EnemyPanes())pane.Paint();
       foreach(var pane in AddPanels())pane.Refresh();
       foreach(var opt in Optimizers().Where(o=>!optTasks.ContainsKey(o)))opt.RefreshPlan();
     }
     if(resumed&&next.ReportVersion!=reportRevision){RefreshPanelData();SyncSelectedHit();}
     var activeEditor=next.Root.Leaves().Select(a=>a.Live?.Content).OfType<Border>().FirstOrDefault(b=>b==editHost||actionPanels.Contains(b));
     if(activeEditor?.Tag is DataGrid activeGrid)stepsGrid=activeGrid;
     RefreshWorkspaceStrip();RestoreWorkspaceFocus(next);
     SaveAfterSwitch();
     return true;
   }finally{switchingWorkspace=false;}
 }
 bool ActivateWorkspace(string source){
   var tab=workspaceBook.Tabs.FirstOrDefault(t=>t.Source==source);
   if(tab!=null)return SwitchWorkspace(tab);
   var template=WorkspaceTemplates().FirstOrDefault(t=>t.Id==source);
   return template!=null&&AddWorkspace(FromTemplate(template));
 }
 bool AddWorkspace(WorkspaceTab tab,int? index=null){
   if(workspaceBook.Tabs.Count>=MaxWorkspaceTabs){status.Text="已打开 40 个工作区，请先关闭一个。";return false;}
   if(!FinishWorkspaceInput())return false;
   tab.Name=UniqueTabName(workspaceBook.Tabs,tab.Name);
   workspaceBook.Tabs.Insert(index??workspaceBook.Tabs.Count,tab);
   if(SwitchWorkspace(tab))return true;
   workspaceBook.Tabs.Remove(tab);return false;
 }
 bool DuplicateWorkspace(WorkspaceTab tab){
   CaptureWorkspaceState();
   return AddWorkspace(tab.Copy(tab.Name+" 副本"),workspaceBook.Tabs.IndexOf(tab)+1);
 }
 bool MoveWorkspace(WorkspaceTab tab,int index){
   int old=workspaceBook.Tabs.IndexOf(tab);
   if(old<0||old==index||index<0||index>=workspaceBook.Tabs.Count||!FinishWorkspaceInput())return false;
   workspaceBook.Tabs.RemoveAt(old);workspaceBook.Tabs.Insert(index,tab);
   RefreshWorkspaceStrip();SaveWorkspace();return true;
 }
 bool CloseWorkspace(WorkspaceTab tab){
   int index=workspaceBook.Tabs.IndexOf(tab);
   if(index<0||workspaceBook.Tabs.Count<=1||!FinishWorkspaceInput())return false;
   if(tab.Root.Leaves().Any(a=>a.Live?.Content is StudyWorkspace {Busy:true}||a.Live?.Content is Border b&&optTasks.ContainsKey(b))){
     status.Text="此工作区仍有运行中的任务。可以切换标签，或先停止任务再关闭。";return false;
   }
   if(!LeavingDraft(tab.Root.Leaves()))return false;
   if(tab==currentTab&&!SwitchWorkspace(workspaceBook.Tabs[index+1<workspaceBook.Tabs.Count?index+1:index-1]))return false;
   workspaceBook.Tabs.RemoveAt(index);
   if(parked.FirstOrDefault(p=>p.Tab==tab) is {} layer)DiscardLayer(layer);
   tab.Back.Clear();tab.Forward.Clear();tab.Focus=null;tab.CompactLeaf=null;
   foreach(var a in tab.Root.Leaves()){
     if(a.Live?.Content is StudyWorkspace study)study.Release();
     a.Live=null;a.Panel=null;a.Frozen=null;
   }
   workspaceBook.Closed.Insert(0,tab);
   if(workspaceBook.Closed.Count>12)workspaceBook.Closed.RemoveAt(12);
   RefreshWorkspaceStrip();SaveWorkspace();return true;
 }
 bool ReopenWorkspace(WorkspaceTab tab){
   if(tab==null||!workspaceBook.Closed.Remove(tab))return false;
   if(AddWorkspace(tab))return true;
   workspaceBook.Closed.Insert(0,tab);return false;
 }
 void SetStartupGroup(bool save){
   CaptureWorkspaceState();
   workspaceBook.Startup=save?workspaceBook.Tabs.Select(t=>t.Copy(t.Name,true)).ToList():[];
   workspaceBook.StartAt=save?workspaceBook.Startup[workspaceBook.Tabs.IndexOf(currentTab)].Id:null;
   status.Text=save?"已固定本次启动组。后续布局调整不会自动改写此组。":"下次启动将继续使用退出时的工作区。";
   SaveWorkspace();RefreshWorkspaceStrip();
 }
}
