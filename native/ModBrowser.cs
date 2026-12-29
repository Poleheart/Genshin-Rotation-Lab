namespace Rotation;

partial class MainWin {
  internal void OpenModArea(string kind){
    var area=workspace.Leaves().FirstOrDefault(a=>a.Kind==kind)??maximized??workspace.Leaves().Last();
    var previous=maximized;maximized=area;
    if(area.Kind==kind)DrawWorkspace();else ChangeArea(area,kind);
    if(area.Kind!=kind)maximized=previous;
  }

  sealed partial class ModManager:Border {
    readonly MainWin w;
    readonly DataGrid list=Table(("类型","Type",94),("名称","DisplayName",0),("修订","Version",54),("状态","Status",72));
    readonly StackPanel detail=Col();
    readonly TextBlock summary=T("",Dim,12),message=Para("");
    readonly TextBox search=Box("",176);
    readonly ComboBox types,states;
    readonly Grid layout=new();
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
      search.ToolTip="按名称、编号、类型或版本搜索，空格分隔多个关键词";
      search.TextChanged+=(_,_)=>Filter();search.Tag="模组搜索";types.Tag="模组类型";states.Tag="模组状态";
      void Cell(int index,string brush,string tooltip){
        var style=new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new Binding(brush)));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
        style.Setters.Add(new Setter(ToolTipProperty,new Binding(tooltip)));
        ((DataGridTextColumn)list.Columns[index]).ElementStyle=style;
      }
      Cell(1,"NameBrush","Name");Cell(3,"StateBrush","Status");
      list.Tag="模组目录";list.SelectionChanged+=(_,_)=>{if(!selectBusy)Details();};
      list.MouseDoubleClick+=(_,e)=>{if(Selected is { } item&&item.State!=ModState.Trash&&e.OriginalSource is DependencyObject o&&ItemsControl.ContainerFromElement(list,o) is DataGridRow)Edit(item,item.State==ModState.History);};
      var header=Wrap(T("模组管理器",White,16,true),Btn("新建角色",NewActor,true),Btn("新建武器",()=>New("weapon")),Btn("新建套装",()=>New("set")),
        Btn("新建节点组",()=>New("modifier")),Btn("精通组模板",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Modifier)),false,"在蓝图编辑器打开可调元素精通示例"),
        Btn("新建目标",()=>OpenTarget(EnemyLayout.New("新目标"))),Btn("新建规则集",()=>NewRules()),Btn("内置对象",()=>{Select(null);states.SelectedIndex=Array.FindIndex(filters,x=>x.key=="Native");}),
        Btn("内置节点",()=>{Select(null);states.SelectedIndex=Array.FindIndex(filters,x=>x.key=="NodeSources");},false,"筛选有可编辑节点的角色、武器和圣遗物套装"),
        Btn("角色工坊",w.ActorWorkshop),Btn("敌人蓝图",()=>{w.OpenEnemyEditor();Refresh();}),Btn("战斗规则",()=>w.OpenModArea("战斗规则")),
        Btn("新建元素",()=>EditElement("element")),Btn("新建反应",()=>EditElement("reaction")),
        Btn("新建元素规则集",()=>EditElement("elementRules")),Btn("原版规则",()=>EditElement("original")),Btn("元素与反应",()=>w.OpenModArea("元素与反应")));
      var tools=Wrap(types,states,T("搜索",Dim),search,Btn("清除",()=>Select(null)),Btn("导入",Import),Btn("参数依据",()=>ShowEvidenceList(null),false,"按版本、状态与参数名筛选，双击定位节点"),Btn("迁移与发布",()=>ReleaseDialog(),true,"批量打包、预检导入、升级方案和回退"),Btn("刷新",Reload),summary);
      panel=Block(Scroll(detail),PanelBg,10);
      ArrangeView(false);
      Child=Docked(layout,top:Block(BrowserCommands(header,tools),Bar,5),bottom:Block(message,Back,4));
      SizeChanged+=(_,e)=>{if(narrow!=(e.NewSize.Width<815))ArrangeView(e.NewSize.Width<815);};
      Loaded+=(_,_)=>Refresh();
    }
    void ArrangeView(bool small){
      narrow=small;
      layout.Children.Clear();layout.ColumnDefinitions.Clear();layout.RowDefinitions.Clear();
      var splitter=Divider(!small);
      if(small){
        layout.RowDefinitions.Add(new(){Height=new(2,GridUnitType.Star),MinHeight=86});
        layout.RowDefinitions.Add(new(){Height=new(5)});layout.RowDefinitions.Add(new(){Height=new(3,GridUnitType.Star),MinHeight=105});
        Place(layout,list,0);Place(layout,splitter,0,1);Place(layout,panel,0,2);
      }else{
        layout.ColumnDefinitions.Add(new(){Width=new(5,GridUnitType.Star),MinWidth=360});
        layout.ColumnDefinitions.Add(new(){Width=new(5)});layout.ColumnDefinitions.Add(new(){Width=new(6,GridUnitType.Star),MinWidth=320});
        Place(layout,list,0);Place(layout,splitter,1);Place(layout,panel,2);
      }
    }
    void Tell(string text,bool bad=false){message.Text=text;message.Foreground=B(bad?Gold:Dim);}
    async void Reload(){
      IsEnabled=false;
      try{await w.RefreshPublishedObjects();Refresh();}
      catch(Exception e){Tell(e.Message,true);}
      finally{IsEnabled=true;}
    }
    public void Refresh(){
      catalog=new ModCatalog(Home,w.plan,w.db);
      Filter();
      var errors=catalog.Errors.Concat(w.actors.Errors).Concat(w.GearMods.Errors).Concat(w.EnemyBook.Errors).Distinct().ToList();
      if(errors.Count>0){Tell("有 "+errors.Count+" 条读取提示    "+errors[0],true);message.ToolTip=string.Join("\n",errors);}
      else {message.ToolTip=null;Tell("双击编辑对象    ·    入队和已导出的方案保留独立快照    ·    引用范围为本机库、草稿与当前排轴");}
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
      Details();
    }
    internal void Select(ModEntry item){
      selectBusy=true;
      try{types.SelectedIndex=0;states.SelectedIndex=item==null?0:Array.FindIndex(filters,x=>x.key==item.State.ToString());search.Clear();}
      finally{selectBusy=false;}
      Filter(item?.File);
    }
    void Details(){
      detail.Children.Clear();
      if(panel.Child is ScrollViewer v)v.ScrollToHome();
      if(Selected is not {} item){
        detail.Children.Add(T("没有匹配的对象",White,16,true));
        detail.Children.Add(Para("可按名称或稳定编号搜索，或从上方新建、导入。"));
        detail.Children.Add(Wrap(Btn("秘星典谕 · 武器",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Edict))),
               Btn("乐园遗落之花 · 套装",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Flower)))));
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
        detail.Children.Add(T(title+"    "+links.Count,Blue,14,true));
        if(links.Count==0){detail.Children.Add(Para(reverse?"当前范围内未找到引用。":"没有外部挂载。"));return;}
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
          w.Blueprints().Load(item.File);w.OpenModArea("蓝图编辑器");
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
