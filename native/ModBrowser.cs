namespace Rotation;

partial class MainWin {
  internal void OpenModArea(string kind)=>OpenEditorWorkspace(kind);

  sealed partial class ModManager:Border {
    readonly MainWin w;
    readonly DataGrid list=Table(("类型","Type",94),("名称","DisplayName",0),("修订","Version",54),("状态","Status",72));
    readonly StackPanel detail=Col();
    readonly TextBlock summary=T("",Dim,12),message=Para("");
    readonly TextBlock loading=T("正在读取模组…",Dim,12);
    readonly TextBox search=Box();
    readonly UniformGrid party=new(){Tag="模组队伍"};
    readonly ComboBox types,states;
    readonly Grid layout=new();
    readonly SideColumns sideColumns=new();
    internal bool ToggleSidebar(bool left){
      if(narrow)return false;
      sideColumns.Toggle(layout,left);return true;
    }
    readonly Border panel;
    readonly (string key,string label)[] filters=[("","全部状态"),("Published","已发布"),("Disabled","已停用"),("Draft","草稿"),
      ("Trash","回收站"),("History","历史版本"),("Native","内置"),("NodeSources","内置节点")];
    ModCatalog catalog;
    string kind="",state="";
    bool selectBusy,narrow;
    ModEntry Selected=>list.SelectedItem as ModEntry;
    public ModManager(MainWin owner){
      w=owner;Background=B(Back);
      types=KeyPick(ModCatalog.Kinds.Select(x=>(x.Key,x.Value)).Prepend(("","全部类型")),"",k=>{kind=k;Filter();},134);
      states=KeyPick(filters,"",k=>{state=k;Filter();},112);
      types.ToolTip="按角色、武器、套装、目标或规则等内容类型筛选。";
      states.ToolTip="按发布状态、来源或历史版本筛选。选择内置节点可查找能改编的对象。";
      search.ToolTip="按名称、编号、类型或版本搜索，空格分隔多个关键词";
      search.TextChanged+=(_,_)=>Filter();search.Tag="模组搜索";types.Tag="模组类型";states.Tag="模组状态";
      LibraryCell(list,1,"NameBrush","Name");LibraryCell(list,3,"StateBrush","Status");
      list.Columns[3].MinWidth=70;list.Columns[0].MinWidth=70;list.Columns[2].MinWidth=48;
      list.Tag="模组目录";list.SelectionChanged+=(_,_)=>{if(!selectBusy)Details();};
      list.MouseDoubleClick+=(_,e)=>{if(e.ChangedButton==MouseButton.Left&&Selected is { } item&&item.State!=ModState.Trash&&e.OriginalSource is DependencyObject o&&ItemsControl.ContainerFromElement(list,o) is DataGridRow)Edit(item,item.State==ModState.History);};
      w.DragSource(list,StartRole);
      loading.HorizontalAlignment=HorizontalAlignment.Center;
      loading.VerticalAlignment=VerticalAlignment.Center;
      loading.IsHitTestVisible=false;
      panel=Block(Scroll(detail),PanelBg,10);
      ArrangeView(false);
      Child=Docked(layout,top:Block(BrowserCommands(),Bar,4),bottom:Block(Col(party,message),Back,4));
      list.SizeChanged+=(_,e)=>{
        var width=UiUnits(e.NewSize.Width);
        list.Columns[2].Visibility=width<362?Visibility.Collapsed:Visibility.Visible;
        bool wasCompact=list.Columns[0].Visibility!=Visibility.Visible;
        list.Columns[0].Visibility=width<315?Visibility.Collapsed:Visibility.Visible;
        if(width<315)
          list.Columns[1].Width=new DataGridLength(Math.Max(110,e.NewSize.Width-list.Columns[3].ActualWidth-SystemParameters.VerticalScrollBarWidth-2));
        else if(wasCompact)list.Columns[1].Width=new DataGridLength(1,DataGridLengthUnitType.Star);
      };
      SizeChanged+=(_,e)=>{if(narrow!=(e.NewSize.Width<815))ArrangeView(e.NewSize.Width<815);};
      Loaded+=(_,_)=>{
        w.RosterChanged+=RefreshParty;RefreshParty();
        if(Window.GetWindow(this)!=w)Refresh();
        else if(IsVisible)QueueCatalog();
      };
      IsVisibleChanged+=(_,_)=>{
        if(!IsVisible)CancelCatalog();
        else if(IsLoaded&&Window.GetWindow(this)==w)QueueCatalog();
      };
      Unloaded+=(_,_)=>{w.RosterChanged-=RefreshParty;CancelCatalog();};
    }
    void ArrangeView(bool small){
      sideColumns.Reset();
      narrow=small;
      layout.Children.Clear();layout.ColumnDefinitions.Clear();layout.RowDefinitions.Clear();
      var splitter=Divider(!small);
      if(small){
        layout.RowDefinitions.Add(new(){Height=new(5,GridUnitType.Star),MinHeight=83});
        layout.RowDefinitions.Add(new(){Height=new(5)});layout.RowDefinitions.Add(new(){Height=new(4,GridUnitType.Star),MinHeight=66});
        Place(layout,list,0);Place(layout,splitter,0,1);Place(layout,panel,0,2);
      }else{
        layout.ColumnDefinitions.Add(new(){Width=new(5,GridUnitType.Star),MinWidth=360});
        layout.ColumnDefinitions.Add(new(){Width=new(5)});layout.ColumnDefinitions.Add(new(){Width=new(6,GridUnitType.Star),MinWidth=320});
        Place(layout,list,0);Place(layout,splitter,1);Place(layout,panel,2);
      }
      Place(layout,loading,0);
    }
    void Tell(string text,bool bad=false){message.Text=text;message.Foreground=B(bad?Gold:Dim);}
    async void Reload(){
      IsEnabled=false;
      try{await w.RefreshPublishedObjects();Refresh();}
      catch(Exception e){Tell(e.Message,true);}
      finally{IsEnabled=true;}
    }
    DispatcherOperation pendingCatalog;
    int catalogRevision;
    long catalogPlan;
    string retainedFile;
    (string Path,long Bytes,long Write)[] files;
    // Read metadata only on a revisit. External edits must also be noticed.
    static (string,long,long)[] CatalogFiles(){
      try{
        string[] folders=["mods","characters","blueprints","character-drafts","enemies","rules",
          ElementLibrary.Folder,"mod-storage/trash","mod-storage/history"];
        return folders.Select(f=>new DirectoryInfo(Path.Combine(Home,f))).Where(d=>d.Exists)
          .SelectMany(d=>d.EnumerateFiles("*.json")).Select(f=>(f.FullName,f.Length,f.LastWriteTimeUtc.Ticks))
          .OrderBy(f=>f.FullName,StringComparer.Ordinal).ToArray();
      }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){return null;}
    }
    void CancelCatalog(){
      pendingCatalog?.Abort();pendingCatalog=null;
    }
    internal void ReleaseCatalog(){
      if(IsVisible||catalog==null)return;
      CancelCatalog();
      retainedFile=Selected?.File;
      catalog=null;files=null;
      selectBusy=true;
      try{list.ItemsSource=null;detail.Children.Clear();}
      finally{selectBusy=false;}
      summary.Text="";Display(loading,true);
    }
    void QueueCatalog(){
      if(pendingCatalog!=null)return;
      pendingCatalog=Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
        pendingCatalog=null;
        if(!IsVisible||!IsLoaded)return;
        // A switch away may have cancelled a previous refresh. Compare with
        // the versions actually loaded, not the last visit to this layout.
        if(catalog==null||catalogPlan!=w.planRevision||catalogRevision!=w.modRevision||
           files==null||CatalogFiles() is not {} found||!files.SequenceEqual(found))Refresh();
      }));
    }
    public void Refresh(){
      CancelCatalog();
      catalogPlan=w.planRevision;catalogRevision=w.modRevision;files=CatalogFiles();
      catalog=new ModCatalog(Home,w.plan,w.db);
      Display(loading,false);
      Filter(retainedFile);retainedFile=null;
      var errors=catalog.Errors.Concat(w.actors.Errors).Concat(w.GearMods.Errors).Concat(w.EnemyBook.Errors).Distinct().ToList();
      if(errors.Count>0){Tell("有 "+errors.Count+" 条读取提示    "+errors[0],true);message.ToolTip=string.Join("\n",errors);}
      else {message.ToolTip=null;ShowHint();}
    }
    void Filter(string file=null){
      if(selectBusy||catalog==null)return;
      var rows=catalog.Search(kind,state,search.Text).ToList();
      file??=Selected?.File;
      selectBusy=true;
      try{
        list.ItemsSource=rows;list.SelectedItem=rows.FirstOrDefault(x=>x.File==file)??rows.FirstOrDefault();
        if(Selected!=null)list.ScrollIntoView(Selected);
      }finally{selectBusy=false;}
      summary.Text=$"{rows.Count} 项   ·   {catalog.Items.Count(x=>x.State==ModState.Published)} 已发布";
      Display(party,rows.Any(CanJoin));
      Details();
    }
    internal void Select(ModEntry item){
      if(catalog==null)Refresh();
      selectBusy=true;
      try{types.SelectedIndex=0;states.SelectedIndex=item==null?0:Array.FindIndex(filters,x=>x.key==item.State.ToString());search.Clear();}
      finally{selectBusy=false;}
      Filter(item?.File);
    }
    void Details(){
      detail.Children.Clear();
      if(message.ToolTip==null)ShowHint();
      if(panel.Child is ScrollViewer v)v.ScrollToHome();
      if(Selected is not {} item){
        detail.Children.Add(T("没有匹配的对象",White,16,true));
        detail.Children.Add(Para("请修改关键词，或清除筛选后重试。"));
        return;
      }
      detail.Children.Add(Wrap(T(item.Name,White,17,true),T(item.Type+"   "+item.Version,Blue),T(item.Status,item.State==ModState.Published?Green:item.Nodes is {Partial:false}?Blue:Gold)));
      var id=T(item.Id,Dim,12);id.ToolTip=item.Id;
      detail.Children.Add(Docked(id,right:Btn("复制编号",()=>Clipboard.SetText(item.Id))));
      detail.Children.Add(Para(item.Description));
      var actions=Wrap();
      if(item.Builtin)NativeActions(item,actions);
      else if(item.State!=ModState.Trash){
        if(item.State!=ModState.History)actions.Children.Add(Btn(item.State==ModState.Draft?"继续编辑":"编辑",()=>Edit(item),true));
        actions.Children.Add(Btn("复制",()=>Edit(item,true)));
        if(item.Registered)
          actions.Children.Add(Btn(item.State==ModState.Disabled?"启用":"停用",()=>Toggle(item)));
        actions.Children.Add(Btn("导出",()=>Export(item)));
      }
      if(item.Equipment&&item.Registered)actions.Children.Add(Btn("编辑蓝图",()=>w.EditGear(Blueprint.Parse(item.Source.ToJsonString()))));
      Actions(item,actions);
      TargetActions(item,actions);ElementActions(item,actions);
      detail.Children.Add(actions);
      AddEvidenceSummary(item);
      Connections(item);
      var deps=catalog.Dependencies(item).ToList();
      var used=catalog.Uses(item).ToList();
      Section("挂载与来源",deps,false);
      Section("引用位置",used,true);
      var others=catalog.Items.Where(x=>x.Key==item.Key&&x!=item&&x.State!=ModState.Trash).ToList();
      if(others.Count>0){
        var related=Wrap(T("同一编号",Blue,13,true));
        foreach(var x in others)related.Children.Add(Btn(x.Status+" "+x.Version,()=>Select(x),false,x.Name));
        detail.Children.Add(related);
      }
      void Section(string title,List<ModUse> links,bool reverse){
        if(links.Count==0)return;
        detail.Children.Add(T(title+"    "+links.Count,Blue,14,true));
        foreach(var link in links){
          var dest=reverse?link.Owner:catalog.Find(link.Kind,link.Id,link.Revision)??catalog.Find(link.Kind,link.Id);
          string label=reverse?(link.Snapshot?"当前排轴 · ":"")+link.Owner.Name+"  "+link.Owner.Version+" / "+link.Location:link.Location;
          string text=reverse?"使用 "+link.Version:link.Version+"  "+(dest==null?"独立快照":dest.Revision!=link.Revision?"库中 "+dest.Version:dest.Status);
          var button=Btn(link.Snapshot?"排轴快照":dest==null?"查看快照":reverse?"定位":"查看来源",()=>{if(dest!=null&&!link.Snapshot)Select(dest);else Snapshot(link);});
          FrameworkElement control=button;
          if(!reverse&&link.Mount&&item.Equipment&&item.Source["gear"]?["sources"]?[GearSources.Key(link.Value)] is {} local){
            control=Wrap(button,Btn("提取副本",()=>{
              try{var graph=Blueprint.Parse(local.ToJsonString());OpenGear(graph,true);}
              catch(Exception ex){Tell(ex.Message,true);}
            },false,"使用内嵌源图创建独立节点组，可保存并注册给其他对象使用"));
          }
          var part=Block(Docked(Col(Para(label,White),T(text,Dim,12)),right:control),Back,5);part.Margin=M(0,2);detail.Children.Add(part);
        }
      }
    }
    partial void Actions(ModEntry item,WrapPanel actions);
    void Snapshot(ModUse link){
      var dialog=Dialog(w,"只读快照   /   "+link.Location,760,540);
      var view=Box(link.Value.ToJsonString(Pretty));view.IsReadOnly=true;view.AcceptsReturn=true;view.TextWrapping=TextWrapping.NoWrap;
      view.VerticalScrollBarVisibility=view.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;view.VerticalContentAlignment=VerticalAlignment.Top;
      dialog.Content=Docked(view,top:Block(Para(link.Location+"   ·   "+link.Version+"   ·   "+link.Id),Bar,8),bottom:Btn("关闭",dialog.Close));
      dialog.ShowDialog();
    }
    async void NewActor(){
      try{w.EditActor(w,await ActorLibrary.Blank(),()=>{w.RefreshActors();Refresh();});}
      catch(Exception ex){Tell(ex.Message,true);}
    }
    void New(string kind)=>OpenGear(new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind=kind,Name="新"+ModCatalog.Label(kind)},false);
    void OpenGear(BlueprintDoc graph,bool copy,ModEntry draft=null){
      if(copy){
        graph.Id=Blueprint.NewObjectId();graph.Name=graph.Name[..Math.Min(57,graph.Name.Length)]+" · 副本";
        if(graph.Gear!=null){graph.Gear.Id="";graph.Gear.Revision=0;}
      }
      GearPackage result=null;
      w.GearWindow(graph,graph.Kind,null,draft,p=>result=p).ShowDialog();
      Refresh();
      if(result!=null){
        Select(catalog.Find(graph.Kind,result.Gear.Id));
        Tell("已发布 "+result.Graph.Name+" v"+result.Gear.Revision+"。当前排轴保持原版本。");
      }
    }
    internal async void Edit(ModEntry item,bool copy=false){
      try{
        if(item.Builtin){if(item.Kind is "element" or "reaction"){Tell(item.Description);return;}CopyNative(item,item.Nodes is {AttributesOnly:false}?"nodes":null);return;}
        if(ElementLibrary.Accepts(item.Kind)){
          var current=copy?ElementLibrary.CopyObject(item.Data):item.Registered?
            catalog.Items.FirstOrDefault(x=>x.State==ModState.Draft&&x.Key==item.Key&&x.Revision==item.Revision)?.Data??item.Data:item.Data;
          EditElement(item.Kind,current);return;
        }
        if(item.Equipment){
          var draft=copy?null:item.State==ModState.Draft?item:catalog.Items.Where(x=>x.State==ModState.Draft&&x.Key==item.Key&&x.Revision==item.Revision)
            .OrderByDescending(x=>File.GetLastWriteTimeUtc(x.File)).FirstOrDefault();
          OpenGear(Blueprint.Parse((draft??item).Source.ToJsonString()),copy,draft);
        }else if(item.Kind=="actor"){
          var pkg=copy?ActorLibrary.Duplicate(item.Data):item.Registered?w.actors.Draft(item.Data)??item.Data.Copy():item.Data.Copy();
          w.EditActor(w,pkg,()=>{w.RefreshActors();Refresh();});
        }else if(item.Kind=="enemy"){
          var doc=Blueprint.Parse(item.Source.ToJsonString());
          if(copy)doc=EnemyLibrary.Copy(doc);
          else if(item.Registered&&w.EnemyBook.Drafts.TryGetValue(doc.Id,out var draft))doc=draft;
          OpenTarget(doc);
        }else if(item.Kind=="rules"){
          await w.Rules.Start();
          if(copy){NewRules(item.Source);return;}
          var draft=catalog.Items.FirstOrDefault(x=>x.State==ModState.Draft&&x.Key==item.Key);
          var source=draft?.Source??item.Source;
          w.Rules.Open(source);Refresh();w.OpenModArea("战斗规则");
        }else if(item.State==ModState.Draft&&!copy){
          if(w.OpenBlueprintFile(item.File))w.OpenModArea("蓝图编辑器");
        }else w.EditGear(Blueprint.Parse(item.Source.ToJsonString()),copy);
      }catch(Exception ex){Tell(ex.Message,true);}
    }
    void Toggle(ModEntry item){
      try{
        if(item.Kind=="actor"){
          w.actors.Toggle(item.Data);w.RefreshActors();
        }else if(item.Kind is "enemy" or "rules"||ElementLibrary.Accepts(item.Kind)){
          ModStorage.SetEnabled(Home,item,item.State==ModState.Disabled);
          if(item.Kind=="enemy"){w.EnemyBook.Reload();foreach(var pane in w.EnemyPanes())pane.Paint();}
        }else w.GearMods.Toggle(w.GearMods.Find(item.Id)??throw new InvalidDataException("请先刷新。"));
        w.RefreshMods();Refresh();Select(catalog.Items.FirstOrDefault(x=>x.File==item.File));Tell("已更新对象的启用状态。已保存方案保留原版本。");
      }catch(Exception ex){Tell(ex.Message,true);}
    }
    async void Export(ModEntry item){
      var d=new Microsoft.Win32.SaveFileDialog{Filter="模组与蓝图|*.json",FileName=Path.GetFileName(item.File)};
      if(d.ShowDialog(w)!=true)return;
      try{
        var data=item.Registered&&(item.Kind is "enemy" or "rules"||ElementLibrary.Accepts(item.Kind))?RuleBook.Portable(item.Data):item.Data;
        if(item.Registered&&data?["format"].Str()==ActorLibrary.Format)data=await ActorLibrary.Portable(data);
        Atomic(d.FileName,data.ToJsonString(Pretty));Tell("已导出 "+item.Name);
      }
      catch(Exception e){Tell(e.Message,true);}
    }
    async void Import(){
      var d=new Microsoft.Win32.OpenFileDialog{Filter="模组与蓝图|*.json;*.zip"};
      if(d.ShowDialog(w)!=true)return;
      try{
        if(Path.GetExtension(d.FileName).Equals(".zip",StringComparison.OrdinalIgnoreCase)){ReleaseDialog(d.FileName);return;}
        var data=ReleaseCodec.ReadFile(d.FileName);
        if(data?["format"].Str()==ReleaseCodec.Format||data?["team"] is Arr){ReleaseDialog(d.FileName);return;}
        if(data?["format"].Str() is ElementLibrary.Format or ElementLibrary.SetFormat||data?["source"]?["format"].Str()==ElementLibrary.SetFormat){
          var file=await ElementLibrary.Import(Home,data);
          w.RefreshMods();Refresh();Select(catalog.Items.First(x=>x.File==file));
          Tell("已作为草稿导入，检查后可发布。");return;
        }
        switch(data?["format"].Str()){
          case "genshin-rotation/equipment":w.GearMods.Import(d.FileName);break;
          case ActorLibrary.Format:await w.actors.Save(data,true);w.RefreshActors();break;
          case EnemyLibrary.Format:w.EnemyBook.Import(data);break;
          case "genshin-rotation/rules":
            await w.Rules.Start();
            w.Rules.StoreDraft(catalog.Items.Any(x=>x.Kind=="rules"&&x.Id==RuleBook.Id(data))?RuleBook.CloneDefinition(data):data);
            break;
          case "genshin-rotation/blueprint":
            var doc=Blueprint.Parse(data.ToJsonString());
            if(doc.Kind=="enemy")w.EnemyBook.Open(EnemyLibrary.Copy(doc));else w.EditGear(doc,true);
            break;
          default:
            if(data?["source"]?["format"].Str()!="genshin-rotation/rules")throw new InvalidDataException("请选择角色、装备、节点组、敌人、规则发布包或蓝图。");
            await w.Rules.Start();await RuleBook.Tool("verify",binding:RuleBook.Binding(data));
            var rule=data["source"];
            if(catalog.Items.Any(x=>x.Kind=="rules"&&x.Id==RuleBook.Id(rule)))rule=RuleBook.CloneDefinition(rule);
            await w.Rules.PublishSource(rule);break;
        }
        w.RefreshMods();Refresh();Tell("已导入 "+Path.GetFileName(d.FileName));
      }catch(Exception e){Tell("导入失败，"+e.Message,true);}
    }
  }
}
