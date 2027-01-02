namespace Rotation;

partial class MainWin {
 static FrameworkElement LayoutThumbnail(Area tree){
   FrameworkElement Sketch(Area a){
     if(a.A==null){
       string color=a.MissingId!=null?"#754833":a.Kind switch{
         "战斗时间轴" or "二维战场" or "逐击伤害" or "蓝图编辑器" or "数据曲线" or "参数反演" or "逐帧调试" or "圣遗物优化" or "怪物工坊"=>"#385E84",
         "队伍与环境" or "模组管理器" or "逐帧"=>"#344350",_=>"#2B333F"
       };
       var shortName=a.Kind switch{"队伍与环境"=>"队伍","模组管理器"=>"模组","战斗时间轴"=>"战斗时间轴","元素与反应"=>"反应",_=>a.Kind};
       var title=T(a.MissingId??shortName,White,11);
       title.Margin=M(3,1);title.TextAlignment=TextAlignment.Center;
       var tile=Block(title,color);tile.Margin=M(1,1);tile.ClipToBounds=true;tile.CornerRadius=new CornerRadius(2);
       return tile;
     }
     var grid=new Grid{ClipToBounds=true};
     foreach(var part in new[]{a.Ratio,1-a.Ratio}){
       var length=new GridLength(part,GridUnitType.Star);
       if(a.Across)grid.ColumnDefinitions.Add(new(){Width=length});else grid.RowDefinitions.Add(new(){Height=length});
     }
     Place(grid,Sketch(a.A),0);Place(grid,Sketch(a.B),a.Across?1:0,a.Across?0:1);return grid;
   }
   var preview=Sketch(tree);preview.Width=223;preview.Height=95;
   return preview;
 }
 Window DirectoryWindow(string name){
   var d=Dialog(this,name,Math.Min(822,Math.Min(ActualWidth,DesktopBounds.Visible.Width)-24),
     Math.Min(657,Math.Min(ActualHeight,DesktopBounds.Visible.Height)-28));
   d.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;d.Close();}};
   return d;
 }
 void ShowWorkspaceDirectory(){
   var d=DirectoryWindow("添加工作区");
   var body=Col();var filter=Box();
   filter.ToolTip="查找工作区名称、编辑器或用途";
   var groups=editors.Select(e=>e.Group).Distinct().ToArray();
   var category=WorkspaceControl(Pick(["全部功能",..groups],0,null,139),"directory.group","按功能筛选布局");
   category.ToolTip="列出包含这类编辑器的布局。";
   var head=Docked(filter,left:Row(category,T("查找",Dim,12)));
   var cancel=Btn("关闭",d.Close);cancel.IsCancel=true;
   var footer=Docked(T("每个标签独立保存布局。切换标签沿用当前排轴和模拟。",Dim,12),
      right:Row(Btn("导入布局…",()=>{d.Close();ImportWorkspaces();}),cancel));
   void Render(){
     body.Children.Clear();
     string query=filter.Text.Trim();
     void Section(string title,IEnumerable<(string name,string hint,Area tree,Func<bool> add,Action remove)> layouts){
       var cards=Wrap();
       foreach(var item in layouts){
         if(category.SelectedIndex>0&&!item.tree.Leaves().Any(a=>editors.Any(e=>e.Title==a.Kind&&e.Group==groups[category.SelectedIndex-1])))continue;
         var types=string.Join("、",item.tree.Leaves().Select(a=>a.MissingId??a.Kind));
         if(!(item.name+item.hint+types).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
         var card=Btn("",()=>{if(item.add())d.Close();},false,item.name+"　/　"+item.hint+"\n"+types);
         card.Content=Col(LayoutThumbnail(item.tree),T(item.name,White,14,true),T(item.hint,Dim,11));
         ((StackPanel)card.Content).Width=225;
         card.Background=B(Bar);card.Margin=M(4,4);card.Padding=M(8,7);
         System.Windows.Automation.AutomationProperties.SetName(card,"添加"+item.name);
         if(item.remove==null)cards.Children.Add(card);
         else cards.Children.Add(Col(card,Btn("删除此模板",()=>{
           if(MessageBox.Show(d,"删除个人模板「"+item.name+"」？已打开的标签会保留。","删除模板",
             MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
           item.remove();SaveWorkspace();Render();
         })));
       }
       if(cards.Children.Count>0){body.Children.Add(T(title,Blue,13,true));body.Children.Add(cards);}
     }
     Section("内置模板",WorkspaceTemplates().Select(t=>(t.Name,t.Purpose,t.Create(),(Func<bool>)(()=>AddWorkspace(FromTemplate(t))),(Action)null)));
     Section("个人模板",workspaceBook.Templates.Select(t=>(t.Name,"从此模板建立独立副本",t.Root,
       (Func<bool>)(()=>AddWorkspace(new(){Name=t.Name,Source="personal",Root=CloneTree(t.Root),Original=CloneTree(t.Root)})),
       (Action)(()=>workspaceBook.Templates.Remove(t)))));
     Section("最近关闭",workspaceBook.Closed.Select(t=>(t.Name,"重新打开",t.Root,(Func<bool>)(()=>ReopenWorkspace(t)),(Action)null)));
     if(body.Children.Count==0)body.Children.Add(Para("没有匹配的布局。请尝试编辑器名称，例如“逐击伤害”。"));
   }
   d.Content=Block(Docked(Scroll(body),head,footer),PanelBg,11);
   category.SelectionChanged+=(_,_)=>Render();
   filter.TextChanged+=(_,_)=>Render();Render();d.Loaded+=(_,_)=>filter.Focus();d.ShowDialog();
 }
 string SerializeLayoutGroup(WorkspaceTab single){
   CaptureWorkspaceState();
   var group=new WorkspaceBook{Tabs=single==null?workspaceBook.Tabs:[single],Active=(single??currentTab).Id};
   // Only the layout model is serializable. No documents, live sessions, pinned
   // bitmaps, permissions, command history, or user account data are exported.
   string text=JsonSerializer.Serialize(group,WorkspaceJson);
   if(Encoding.UTF8.GetByteCount(text)>WorkspaceSizeLimit)throw new InvalidDataException("布局文件超过 8 MiB。");
   return text;
 }
 void ExportWorkspaces(WorkspaceTab single){
   var d=new Microsoft.Win32.SaveFileDialog{Title="导出工作区布局",Filter="工作区布局|*.workspaces.json",DefaultExt=".workspaces.json",
     FileName=string.Concat((single?.Name??"工作区组").Split(Path.GetInvalidFileNameChars()))+".workspaces.json",OverwritePrompt=true};
   if(d.ShowDialog(this)!=true)return;
   try{Atomic(d.FileName,SerializeLayoutGroup(single));status.Text="已导出工作区布局。";}
   catch(Exception e)when(LayoutError(e)){Warn("导出失败。"+e.Message);}
 }
 bool AppendLayouts(WorkspaceBook group){
   if(!FinishWorkspaceInput()||workspaceBook.Tabs.Count+group.Tabs.Count>MaxWorkspaceTabs)return false;
   WorkspaceTab selected=null;
   foreach(var tab in group.Tabs){
     var entry=new WorkspaceTab{Name=UniqueTabName(workspaceBook.Tabs,tab.Name),Root=CloneTree(tab.Root),
       Source="import",Original=CloneTree(tab.Root)};
     if(tab.Id==group.Active)selected=entry;
     workspaceBook.Tabs.Add(entry);
   }
   return SwitchWorkspace(selected??workspaceBook.Tabs[^1]);
 }
 void ImportWorkspaces(){
   var picker=new Microsoft.Win32.OpenFileDialog{Title="预览工作区布局",Filter="工作区布局|*.workspaces.json;*.json"};
   if(picker.ShowDialog(this)!=true)return;
   try{PreviewLayouts(ParseWorkspaceBook(ReadLayoutJson(picker.FileName),out _,true));}
   catch(Exception e)when(LayoutError(e)||e is FutureLayoutException){Warn("无法导入布局。"+e.Message);}
 }
 void PreviewLayouts(WorkspaceBook group){
   var d=DirectoryWindow("预览工作区布局");
   var cards=Wrap();
   var missing=group.Tabs.SelectMany(t=>t.Root.Leaves()).Where(a=>a.MissingId!=null).Select(a=>a.MissingId).Distinct().ToArray();
   bool fits=workspaceBook.Tabs.Count+group.Tabs.Count<=MaxWorkspaceTabs;
   foreach(var tab in group.Tabs){
     var preview=Col(LayoutThumbnail(tab.Root),T(tab.Name,White,14,true),Para(string.Join("、",tab.Root.Leaves().Select(a=>a.MissingId??a.Kind))));
     preview.Width=225;preview.Margin=M(8,7);cards.Children.Add(preview);
   }
   var top=Col(T($"将新建 {group.Tabs.Count} 个工作区",White,17,true),
     Para("只导入布局与视图选项。不会打开同名排轴、载入模组、运行模拟或更改连接授权。"));
   if(missing.Length>0)top.Children.Add(Para("以下编辑器暂不可用，原配置将保留在占位区域内。"+string.Join("、",missing),Gold));
   if(!fits)top.Children.Add(Para("工作区总数将超过 40，请先关闭部分标签。",Gold));
   var cancel=Btn("取消",d.Close);cancel.IsCancel=true;
   var ok=Btn("导入为新工作区",()=>{if(AppendLayouts(group))d.DialogResult=true;},true);ok.IsEnabled=fits;
   d.Content=Block(Docked(Scroll(cards),top,Row(ok,cancel)),PanelBg,16);
   d.ShowDialog();
 }
}
