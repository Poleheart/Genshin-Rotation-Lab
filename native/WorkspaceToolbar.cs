namespace Rotation;

partial class MainWin {
 static readonly string[] workspaceMenus=["文件","编辑","练度库","工具","模组","帮助"];
 readonly Dictionary<string,Button> menuButtons=[];
 readonly Dictionary<string,FrameworkElement> workspaceControls=[];
 readonly StackPanel toolbar=Row(),favoriteButtons=Row(),historyButtons=Row();
 readonly TextBlock frequentCaption=T("常用",White,12);
 readonly TextBlock changedPlan=T("",Gold,12,true),sampleState=T("",Green,12,true),currentFrameText=T("",Blue,12,true);
 readonly TextBlock unofficial=T(AboutInfo.Badge,Dim,11),selectionNotice=T("",Gold,11);
 readonly TextBlock compactConnection=T("",Blue,11,true),planName=T("",White,13,true),searchCaption=T("查找命令",Dim,12);
 Button toolbarMore,undoButton,redoButton,findCommand,connectButton,favoriteList,planMenu;
 ComboBox teamTemplates;
 DockPanel commandBar;
 Border sampleStrip;
 Button footerPlan,footerSample;
 StackPanel foldedControls;
 bool Folded=>foldedControls?.Visibility==Visibility.Visible;
 string savedPlanText;
 Func<string> mcStatus;
 bool suppressHeaderUpdate;
 static TextBlock ToolGlyph(string code,string color=Dim,double size=14){
   var glyph=T(code,color,size);glyph.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
   glyph.Margin=M(2,0);glyph.HorizontalAlignment=HorizontalAlignment.Center;
   return glyph;
 }
 internal static Border ToolRule(double gap=7,double height=18)=>new(){Width=1,Height=height,Background=B(Line),Margin=M(gap,0),VerticalAlignment=VerticalAlignment.Center};
 static Button FlatTool(string text,Action action,string id,string tip=null){
   var button=StripButton(text,action,id,tip??text);
   button.Background=Brushes.Transparent;button.Padding=M(6,3);button.Margin=M(0,1);
   return button;
 }
 static Button GlyphTool(string icon,Action action,string id,string tip){
   var button=FlatTool("",action,id,tip);
   button.Content=ToolGlyph(icon);button.MinWidth=28;button.MinHeight=26;
   return button;
 }
 internal static void Display(UIElement control,bool on){
   if(control!=null)control.Visibility=on?Visibility.Visible:Visibility.Collapsed;
 }
 void BuildWorkspaceShell(){
   foreach(var menu in workspaceMenus){
     var button=FlatTool(menu,()=>OpenWorkspaceMenu(menu),"menu."+menu);
     button.ToolTip=MenuHelp(menu);
     button.Padding=M(8,5);
     menuButtons.Add(menu,button);toolbar.Children.Add(button);
   }
   toolbarMore=FlatTool("更多 ▾",OpenToolbarMore,"toolbar.more","其他菜单和常用命令");
   toolbar.Children.Add(toolbarMore);
   toolbar.Children.Add(ToolRule(9,19));
   title=WorkspaceControl(Box(""),"plan.title","当前方案名称");
   title.TextChanged+=(_,_)=>{
     if(suppressHeaderUpdate)return;
     WorkTitle(plan,title.Text);Mark();
   };
   teamTemplates=WorkspaceControl(Pick(new[]{"队伍预设"}.Concat(db["presets"].AsArray().Select(x=>x["title"].Str())),0),
     "plan.presets","选用预设将更换队伍和动作，切换布局会保留方案。");
   teamTemplates.SelectionChanged+=(_,_)=>{
     int i=teamTemplates.SelectedIndex;
     if(i<1)return;
     teamTemplates.SelectedIndex=0;
     if(!busy&&FinishWorkspaceInput()){HideWorkspacePopup();Use(WorkTemplate(i-1));}
   };
   planMenu=FlatTool("",ShowPlanOptions,"plan.options","更改方案名或选用队伍预设");
   changedPlan.Margin=M(1,0);
   planName.Margin=M(6,0);
   planMenu.Content=Row(ToolGlyph("\uE8A5",Blue),planName,changedPlan,ToolGlyph("\uE70D",Dim,10));
   workspaceControls["plan.title"]=workspaceControls["plan.presets"]=planMenu;
   Button Quick(string icon,string id,string tip){
     var button=GlyphTool(icon,()=>ExecuteWorkspaceCommand(id),id,tip);
     workspaceControls[id]=button;return button;
   }
   undoButton=Quick("\uE7A7","undo","撤销方案修改");
   redoButton=Quick("\uE7A6","redo","重做方案修改");
   historyButtons.Children.Add(ToolRule(6));historyButtons.Children.Add(undoButton);historyButtons.Children.Add(redoButton);
   findCommand=Quick("\uE721","command.find","查找命令");
   findCommand.Content=Row(ToolGlyph("\uE721",White),searchCaption);
   favoriteList=GlyphTool("\uE735",ShowPinnedMenu,"favorites","常用命令  ·  固定项优先，右键可固定或取消固定");
   favoriteList.Content=Row(ToolGlyph("\uE735",Gold),frequentCaption);
   run=StripButton("",()=>ExecuteWorkspaceCommand("run"),"run","运行模拟",true);
   run.Padding=M(12,5);run.Margin=M(6,1);run.MinHeight=29;
   workspaceControls["run"]=run;
   var actions=Row(favoriteButtons,favoriteList,findCommand);
   if(FeatureAction("OpenMcp")!=null){
     mcStatus=WorkspaceFeature("McpStatusText")?.CreateDelegate<Func<string>>(this);
     connectButton=FlatTool("",()=>ExecuteWorkspaceCommand("tools.mcp"),"tools.mcp","查看 MCP 连接与授权");
     workspaceControls["tools.mcp"]=connectButton;
     actions.Children.Add(connectButton);
     Activated+=(_,_)=>RefreshWorkspaceConnection();
     RefreshWorkspaceConnection();
   }
   actions.Children.Add(historyButtons);actions.Children.Add(run);
   commandBar=Docked(workspaceStrip,left:toolbar,right:actions);
   commandBar.LastChildFill=true;commandBar.Background=B(PanelBg);commandBar.Margin=new Thickness(6,0,0,0);
   commandBar.MinHeight=38;
   commandBar.SizeChanged+=(_,e)=>{if(e.WidthChanged)ReflowToolbar();};
   commandBar.Loaded+=(_,_)=>ReflowToolbar();
   RefreshFavorites();
   hint.MaxWidth=430;
   status.ToolTipOpening+=(_,_)=>status.ToolTip=status.Text;
   status.ToolTip=status.Text;status.Cursor=Cursors.Hand;
   status.MouseLeftButtonUp+=(_,_)=>ShowWorkspaceDiagnosis();
   selectionNotice.MaxWidth=360;
   compactConnection.MaxWidth=135;compactConnection.Visibility=Visibility.Collapsed;
   compactConnection.Cursor=Cursors.Hand;
   compactConnection.MouseLeftButtonUp+=(_,_)=>ExecuteWorkspaceCommand("tools.mcp");
   footerPlan=GlyphTool("\uE8A5",ShowPlanOptions,"plan.compact","方案与队伍预设");
   footerSample=FlatTool("结果",ShowMetricDetails,"sample.compact","查看完整结果与对比基准");
   footerSample.MaxWidth=128;footerSample.Padding=M(3,1);
   foldedControls=Row(footerPlan,footerSample);foldedControls.Visibility=Visibility.Collapsed;
   var footer=Docked(status,left:Row(foldedControls,currentFrameText,ToolRule(3,13)),right:Row(selectionNotice,hint,compactConnection,unofficial));
   footer.Background=B(PanelBg);
   footer.SizeChanged+=(_,_)=>{
     hint.MaxWidth=Math.Max(0,footer.ActualWidth*.27);
     selectionNotice.MaxWidth=Math.Max(0,footer.ActualWidth*.24);
   };
   var head=Block(commandBar,PanelBg);
   head.BorderBrush=B(Line);head.BorderThickness=new Thickness(0,0,0,1);
   sampleStrip=BuildMetricStrip();
   var shell=Docked(rootGrid,Col(head,sampleStrip),Block(footer,PanelBg,1));
   shell.SizeChanged+=(_,e)=>{
    if(!e.HeightChanged)return;
    bool fold=e.NewSize.Height>0&&UiUnits(e.NewSize.Height)<257;
    if(fold==Folded)return;
    if(areaPopup is {IsOpen:true,PlacementTarget:Button b}&&(b==planMenu||b==resultDetails||b==footerPlan||b==footerSample))HideWorkspacePopup();
    Display(sampleStrip,!fold);Display(foldedControls,fold);
    workspaceControls["plan.title"]=workspaceControls["plan.presets"]=fold?footerPlan:planMenu;
    RefreshFrameStatus();
   };
   Content=shell;
 }
 void ShowPlanOptions(){
   HideWorkspacePopup();
   if(title.Parent is StackPanel old)old.Children.Clear();
   var info=Para("队伍预设会替换当前方案的队员和动作。");
   var body=Col(T("方案名称",White,12,true),title,T("队伍预设",White,12,true),teamTemplates,info);
   body.Width=Math.Clamp(ActualWidth*.34,265,406);
   ShowWorkspacePopup(Folded?footerPlan:planMenu,body);
   areaPopup.Closed+=(_,_)=>body.Children.Clear();
 }
 void ShowWorkspaceDiagnosis(){
   if(workspace==null)return;
   var rows=Col(T("状态与诊断",Blue,13,true));
   var message=Para(status.Text);message.Width=324;rows.Children.Add(message);
   if(workspaceNotice!=""){var text=Para(workspaceNotice,Gold);text.Width=324;rows.Children.Add(text);}
   if(selectionNotice.Text!="")rows.Children.Add(Para(selectionNotice.Text,Gold));
   string[] ids=dirty?["editor.team","editor.actions","run"]:["editor.log","tools.debug","editor.rules"];
   foreach(var id in ids){
     var command=CommandList().First(c=>c.Id==id);
     rows.Children.Add(Btn(command.Title,()=>{HideWorkspacePopup();if(!RevealWorkspaceEditor(id))ExecuteWorkspaceCommand(id);}));
   }
   ShowWorkspacePopup(status,rows);
 }
 internal void RefreshWorkspaceConnection(){
   if(connectButton==null)return;
   string text=mcStatus?.Invoke()??"MCP 连接";
   connectButton.Content=text.Contains("MCP",StringComparison.OrdinalIgnoreCase)?text:"MCP · "+text;
   connectButton.ToolTip=connectButton.Content+"　·　查看连接与授权";
   connectButton.Foreground=B(text.Contains("关闭")?Dim:text.Contains("只读")?Green:Gold);
   compactConnection.Text=(string)connectButton.Content;compactConnection.ToolTip=connectButton.ToolTip;
   compactConnection.Foreground=connectButton.Foreground;
   ReflowToolbar();
 }
 void ReloadWorkspaceHeader(){
   if(title==null)return;
   savedPlanText??=plan.ToJsonString();
   suppressHeaderUpdate=true;
   try{title.Text=plan["title"].Str();}finally{suppressHeaderUpdate=false;}
   RefreshPlanStatus();
 }
 internal void MarkPlanFileClean(){savedPlanText=plan.ToJsonString();RefreshPlanStatus();}
 void RefreshPlanStatus(){
   if(run==null||plan==null)return;
   bool modified=savedPlanText!=null&&savedPlanText!=previous;
   changedPlan.Text=modified?"●":"";
   changedPlan.ToolTip=modified?"自载入或另存后有修改。自动保存用于恢复工作进度。":"当前方案";
   planName.Text=string.IsNullOrWhiteSpace(title.Text)?"未命名方案":title.Text;
   title.ToolTip=planName.Text+(modified?"　·　已修改，尚未另存":"");
   planMenu.ToolTip=title.ToolTip+"\n更改方案名称或选用队伍预设";
   if(!InLesson)Title=(AboutInfo.Portable?"原神排轴 · 便携版":"原神排轴")+"   /   "+plan["title"].Str()+(modified?"  *":"")+"   /   "+AboutInfo.Badge;
   undoButton.IsEnabled=undo.Count>0;redoButton.IsEnabled=redo.Count>0;
   teamTemplates.IsEnabled=!busy;
   LabelSample();
   sampleState.Foreground=B(busy?Blue:dirty?Gold:Green);
   sampleState.ToolTip=busy?"正在运行当前任务，切换工作区不会中止。":
     dirty?"方案已修改。当前样本来自上一次运行。":"时间轴显示当前样本，汇总指标显示本批次均值。";
   run.Background=B(busy?"#965341":"#396AA3");
   run.ToolTip=CommandHelp("run",busy?"停止模拟":"运行模拟")+"   "+ShortcutLabel("run","Ctrl+Enter");
   undoButton.ToolTip=CommandHelp("undo")+"   "+ShortcutLabel("undo","Ctrl+Z");
   redoButton.ToolTip=CommandHelp("redo")+"   "+ShortcutLabel("redo","Ctrl+Y");
   findCommand.ToolTip=CommandHelp("command.find")+"   "+ShortcutLabel("command.find","Ctrl+Shift+P");
   System.Windows.Automation.AutomationProperties.SetName(run,busy?"停止模拟":"运行模拟");
   RefreshComparisonLabels();RefreshFavoriteLabels();ReflowToolbar();
 }
 bool HasInteractiveArea=>workspace?.Leaves().Any(a=>a.Live?.Content is InteractivePane)==true;
 void LabelSample(){
   var prefix=HasInteractiveArea?"主方案 · ":"";
   sampleState.Text=prefix+(result==null?"暂无样本":"回放样本 "+(recording?.Sample??1))+(busy?" · 模拟中":dirty?" · 已过期":"");
   ReflowMetrics();
 }
 void RefreshFrameStatus(){
   var narrow=UiUnits(commandBar?.ActualWidth??1000)<475;
   bool showConnection=connectButton?.Visibility==Visibility.Collapsed&&(!Folded||!narrow||mcp?.Running==true);
   if(Folded){
    footerPlan.ToolTip=planMenu.ToolTip;
    footerSample.IsEnabled=result!=null;
    footerSample.Content=result==null?"暂无样本":(dirty?"旧样本 ":"DPS ")+PreferenceTables.Damage(result["dps"].D());
    footerSample.Foreground=B(dirty?Gold:Green);
    footerSample.ToolTip=sampleState.Text+"  ·  结果与基准";
   }
   Display(compactConnection,showConnection);
   Display(hint,commandBar?.ActualWidth>=(showConnection?935:774));
   Display(unofficial,commandBar?.ActualWidth>=1280);
   string sample=sampleState.Visibility==Visibility.Visible?"":"　"+sampleState.Text;
   currentFrameText.Text=(HasInteractiveArea?"公共帧  ":"")+$"F{current}   {current/60d:0.000} s"+sample;
   currentFrameText.ToolTip="公共播放头 · "+currentFrameText.Text;
   if(Folded&&narrow)currentFrameText.Text="F"+current;
 }
 static double UiUnits(double width)=>width/Math.Max(1,PreferenceTheme.FontRatio);
 void ReflowToolbar(){
   if(commandBar==null||commandBar.ActualWidth<=0)return;
   double width=UiUnits(commandBar.ActualWidth);
   // Space is reserved for the active layout, add button and run/stop before
   // offering direct shortcuts. Neither job state nor label lengths wrap this row.
   int count=width>=880?6:width>=758?4:width>=690?3:width>=650?2:width>=558?1:0;
   for(int i=0;i<workspaceMenus.Length;i++)Display(menuButtons[workspaceMenus[i]],i<count);
   Display(toolbarMore,count<workspaceMenus.Length);
   toolbarMore.Content=width<315?"菜单":count==0?"菜单 ▾":"更多 ▾";
   Display(connectButton,width>=1140);
   Display(historyButtons,width>=930);
   Display(findCommand,width>=565);Display(searchCaption,width>=1250);
   run.Content=busy?width<450?"■ 停止":"■  停止模拟":width<450?"▶ 运行":"▶  运行模拟";
   run.Padding=M(width<550?6:12,5);
   run.MinWidth=width<450?66:92;
   SetTabDensity(width);
   double budget=commandBar.ActualWidth-1110*Math.Max(1,PreferenceTheme.FontRatio);
   bool inline=false,pinsFit=true;
   foreach(FrameworkElement item in favoriteButtons.Children){
     Display(item,true);
     item.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
     budget-=item.DesiredSize.Width;
     if(budget<0&&item.Tag is string id&&workspaceBook.Favorites.Contains(id))pinsFit=false;
     Display(item,budget>=0);inline|=budget>=0;
   }
   // Keep a pinned group together. Recommendations can shrink one at a time.
   Display(favoriteButtons,inline&&pinsFit);
   Display(favoriteList,width>=575);Display(frequentCaption,width>=1090);
   ReflowMetrics();
   RefreshFrameStatus();
 }
 void ShowPinnedMenu(){
   var focus=CommandArea();
   var rows=Col();
   AddPinnedCommands(rows,focus);
   ShowWorkspacePopup(favoriteList,ScrollCommands(rows));
 }
 void AddPinnedCommands(StackPanel rows,Area area){
   var commands=CommandList(area).ToDictionary(c=>c.Id);
   if(workspaceBook.Favorites.Any(commands.ContainsKey))rows.Children.Add(T("已固定",Gold,12,true));
   foreach(var id in workspaceBook.Favorites)
     if(commands.TryGetValue(id,out var c))rows.Children.Add(CommandButton(c,area));
   if(rows.Children.Count>0)rows.Children.Add(MenuSeparator());
   rows.Children.Add(T(!workspaceBook.FixedCommandOrder&&workspaceBook.CommandUses.Count>0?"常用命令  ·  按使用频率":"常用命令",Blue,12,true));
   foreach(var cmd in SuggestedCommands(commands).Take(6))rows.Children.Add(CommandButton(cmd,area));
   rows.Children.Add(MenuSeparator());
   var sort=Check("按本机使用频率排序",!workspaceBook.FixedCommandOrder,on=>{
     HideWorkspacePopup();workspaceBook.FixedCommandOrder=!on;RefreshFavorites();SaveWorkspace();
   });
   sort.ToolTip="只在本机记录常用命令的调用次数。关闭后停止计数，恢复默认排序。固定项始终优先。";
   rows.Children.Add(sort);
   if(workspaceBook.CommandUses.Count>0){
    var reset=FlatTool("清除使用次数",()=>{
      HideWorkspacePopup();workspaceBook.CommandUses.Clear();RefreshFavorites();SaveWorkspace();
    },"favorites.clearCounts","恢复默认顺序，保留已固定命令和快捷键");
    reset.HorizontalAlignment=HorizontalAlignment.Left;
    rows.Children.Add(reset);
   }
 }
 void OpenToolbarMore(){
   var rows=Col();
   foreach(var menu in workspaceMenus.Where(m=>menuButtons[m].Visibility!=Visibility.Visible)){
     var button=FlatTool(menu,()=>{HideWorkspacePopup();OpenWorkspaceMenu(menu,toolbarMore);},"menu."+menu,menu);
     button.ToolTip=MenuHelp(menu);
     var row=Docked(T(menu),right:ToolGlyph("\uE76C",Dim,11));row.Background=Brushes.Transparent;row.Width=260;
     button.Content=row;rows.Children.Add(button);
   }
   var focus=CommandArea();
   if(findCommand.Visibility!=Visibility.Visible){
     rows.Children.Add(MenuSeparator());
     rows.Children.Add(CommandButton(CommandList(focus).First(c=>c.Id=="command.find"),focus));
   }
   if(favoriteList.Visibility!=Visibility.Visible){
     rows.Children.Add(MenuSeparator());
     AddPinnedCommands(rows,focus);
   }
   ShowWorkspacePopup(toolbarMore,ScrollCommands(rows));
 }
 void RefreshFavoriteLabels(){
   if(favoriteButtons.Children.Count==0||workspace==null)return;
   var commands=CommandList().ToDictionary(c=>c.Id);
   bool reflow=false;
   foreach(var button in favoriteButtons.Children.OfType<Button>()){
     if(button.Tag is not string id||!commands.TryGetValue(id,out var cmd))continue;
     var caption=FavoriteCaption(cmd);
     if((string)button.Content!=caption){button.Content=caption;reflow=true;}
     button.IsEnabled=cmd.Enabled||workspaceBook.Favorites.Contains(cmd.Id);
     button.ToolTip=FavoriteTip(cmd);
     System.Windows.Automation.AutomationProperties.SetName(button,cmd.Title);
   }
   if(reflow)ReflowToolbar();
 }
 string FavoriteTip(WorkCommand cmd)=>cmd.Tip+(workspaceBook.Favorites.Contains(cmd.Id)?"\n右键取消固定":"\n右键固定到常用栏");
 static string FavoriteCaption(WorkCommand cmd)=>cmd.Id=="inventory.import"?"导入背包…":cmd.Title;
 void RefreshFavorites(){
   if(commandBar==null)return;
   favoriteButtons.Children.Clear();
   var commands=CommandList().ToDictionary(c=>c.Id);
   // Stable while editing. Only rebuild on launch or an explicit pin/sort change.
   var pinned=workspaceBook.Favorites.Where(commands.ContainsKey).Select(id=>commands[id]).ToArray();
   var shortcuts=pinned.Concat(SuggestedCommands(commands).Take(Math.Max(0,3-pinned.Length)));
   foreach(var cmd in shortcuts){
     var id=cmd.Id;
     var b=FlatTool(FavoriteCaption(cmd),()=>ExecuteWorkspaceCommand(id),id,FavoriteTip(cmd));
     b.IsEnabled=cmd.Enabled||workspaceBook.Favorites.Contains(cmd.Id);
     b.Tag=id;b.ToolTipOpening+=(_,_)=>RefreshFavoriteLabels();
     b.MouseRightButtonUp+=(_,e)=>{e.Handled=true;PinCommand(id);};
     favoriteButtons.Children.Add(b);
   }
   ReflowToolbar();
 }
 void PinCommand(string id){
   if(!workspaceBook.Favorites.Remove(id)){
     if(workspaceBook.Favorites.Count>=12){status.Text="常用栏最多固定 12 条命令。";return;}
     workspaceBook.Favorites.Add(id);
   }
   RefreshFavorites();SaveWorkspace();
 }
 internal static ScrollViewer ScrollCommands(UIElement items)=>new(){Content=items,MaxHeight=Math.Max(180,DesktopBounds.Visible.Height*.78),
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 Button CommandButton(WorkCommand cmd,Area area){
   var button=StripButton("",()=>{HideWorkspacePopup();DispatchWorkspaceCommand(cmd.Id,area);},cmd.Id,cmd.Tip+"\n右键固定或取消固定");
   button.Background=Brushes.Transparent;button.Padding=M(6,2);button.IsEnabled=cmd.Enabled;
   string favorite=workspaceBook.Favorites.Contains(cmd.Id)?"★ ":"";
   var line=Docked(T(favorite+cmd.Title,White,13),right:T(cmd.Keys,Dim,11));
   line.Width=Math.Clamp(267*PreferenceTheme.FontRatio,258,418);line.Background=Brushes.Transparent;button.Content=line;
   button.MouseRightButtonUp+=(_,e)=>{e.Handled=true;HideWorkspacePopup();PinCommand(cmd.Id);};
   return button;
 }
 internal static Border MenuSeparator()=>new(){Height=1,Background=B(Line),Margin=M(8,4)};
 void OpenWorkspaceMenu(string menu,Button anchor=null){
   var focus=CommandArea();
   var list=Col();
   foreach(var cmd in CommandList(focus).Where(c=>c.Menu==menu&&c.Id!="inventory.workspace")){
     if(list.Children.Count>0&&cmd.Id is "file.saveAs" or "workspace.import" or "layout.undo" or "action.return" or "preferences" or
        "inventory.miyoushe" or "inventory.workspace" or "mods.publish" or "blueprint.group.delete" or "tools.analysis" or "tools.optimizer" or "tools.mcp" or "help.shortcuts" or "help.licenses")
       list.Children.Add(MenuSeparator());
     list.Children.Add(CommandButton(cmd,focus));
   }
   var origin=anchor??menuButtons[menu];
   ShowWorkspacePopup(origin,ScrollCommands(list));
   origin.Background=B(Line);var popup=areaPopup;
   popup.Closed+=(_,_)=>origin.Background=Brushes.Transparent;
   popup.Child.PreviewKeyDown+=(_,e)=>{
     if(e.Key is not (Key.Left or Key.Right))return;
     int step=e.Key==Key.Left?-1:1;
     int n=(Array.IndexOf(workspaceMenus,menu)+step+workspaceMenus.Length)%workspaceMenus.Length;
     var next=workspaceMenus[n];
     e.Handled=true;
     HideWorkspacePopup();
     OpenWorkspaceMenu(next,menuButtons[next].IsVisible?menuButtons[next]:toolbarMore);
   };
 }
 bool WorkspaceKey(KeyEventArgs e){
   if(workspace==null||e.Handled)return false;
   if(WorkspaceTabKey(e))return true;
   if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.None){
     if(!e.IsRepeat)OpenContextHelp();return e.Handled=true;
   }
   if(Keyboard.FocusedElement is TextBoxBase or ComboBox)return false;
   string id=WorkspaceMatch("command.find",e,Key.P,ModifierKeys.Control|ModifierKeys.Shift)?"command.find":
      e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control?"file.open":
      e.Key==Key.S&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)?"file.saveAs":null;
   if(id==null)return false;
   if(!e.IsRepeat)ExecuteWorkspaceCommand(id);
   return e.Handled=true;
 }
}
