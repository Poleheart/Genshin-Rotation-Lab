namespace Rotation;

partial class MainWin {
  sealed record GearContext(Window Dialog,GearDefinition Owner,ModCatalog Index,Action<string,bool> Report,bool Set);
  Window GearGraphWindow(Window parent,BlueprintDoc source,string caption,Action<BlueprintDoc> accept,string action){
    var window=Dialog(parent,caption,Math.Min(1450,SystemParameters.WorkArea.Width),Math.Min(900,SystemParameters.WorkArea.Height));
    var doc=Blueprint.CopyGraph(source);
    var session=new BlueprintSession(Home,doc){Embedded=true};
    var pane=new BlueprintPane(this,session);
    var note=Para("改动仅保留在当前对象草稿中。确认后仍需保存或注册。");
    var name=Box(doc.Name,246);name.Tag="源图名称";
    void Save(){
      try{
        if(!pane.ApplyChildren())return;
        var graph=Blueprint.CopyGraph(session.Doc);
        graph.Name=name.Text.Trim();
        if(graph.Name.Length is 0 or >64)throw new InvalidDataException("名称长度应为 1 到 64 个字符。");
        if(graph.Nodes.Count>0||graph.Links.Count>0){
          var issues=BlueprintIr.Compile(graph,true);
          if(!issues.Ok){
            var issue=issues.Issues.First(x=>x.Level==IssueLevel.Error);
            if(issue.NodeId!=null)pane.SelectNode(issue.NodeId);
            throw new InvalidDataException(issue.Message);
          }
        }
        accept(graph);window.Close();
      }catch(Exception ex){note.Text=ex.Message;note.Foreground=B(Gold);}
    }
    window.Content=Docked(pane,bottom:Block(Col(note,Wrap(T("名称",Dim),name,Btn("取消",window.Close),Btn(action,Save,true))),Bar,6));
    window.PreviewKeyDown+=(_,e)=>{if(!name.IsKeyboardFocusWithin)pane.HandleKey(e);};
    window.Loaded+=(_,_)=>pane.FitView();
    return window;
  }
  void LocalGroup(GearContext context,Arr list,int i,Action draw,bool blank=false){
    try{
      var row=i<0?null:list[i];
      var original=row==null?null:GearSources.Resolve(context.Owner,row,GearMods,context.Index)
        ??throw new InvalidOperationException("此旧挂载仅含计算快照。请导入对应版本的源图或选择替换。");
      var doc=original==null?(blank?new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name="新节点组"}:
        BuffMigration.Template(BlueprintTemplates.Modifier)):Blueprint.CopyGraph(original.Graph);
      if(original==null&&!blank)doc.Name="元素精通";
      if(row?["modifiers"] is Arr children)doc.Gear.Modifiers=children.Copy().AsArray();
      var title=row==null?"新建对象内节点组":"编辑独立副本   /   "+row["name"];
      GearGraphWindow(context.Dialog,doc,title,graph=>{
        var source=GearSources.Private(graph,db);
        J next;
        if(row==null)next=GearDefinition.Instance(source.Snapshot);
        else{
          ModReferences.Compatible(row,source.Snapshot);
          next=GearDefinition.Upgrade(row,source.Snapshot);
        }
        GearSources.Embed(context.Owner,source);
        if(row==null)list.Add(next);else list[i]=next;
        draw();context.Report("已挂载独立源图，仅影响当前草稿。发布后可在管理器中提取为共享节点组。",false);
      },row==null?"挂载到当前对象":"仅替换这一项").ShowDialog();
    }catch(Exception ex){context.Report(ex.Message,true);}
  }
  void VersionMenu(Button button,GearContext context,Arr list,int i,Action draw){
    var group=list[i];var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom};
    void Choose(string title,GearPackage package,MenuItem parent=null){
      var option=new MenuItem{Header=title};
      if(parent!=null)parent.Items.Add(option);else menu.Items.Add(option);
      try{ModReferences.Compatible(group,package.Snapshot);}
      catch(Exception ex){option.IsEnabled=false;option.ToolTip=ex.Message;ToolTipService.SetShowOnDisabled(option,true);}
      option.Click+=(_,_)=>{
        try{
          ModReferences.Compatible(group,package.Snapshot);
          var updated=GearDefinition.Upgrade(group,package.Snapshot);
          GearDefinition.CheckGroup(updated);
          if(GearSources.Walk(new Arr(updated.Copy())).Any(x=>x["id"].Str()==context.Owner.Id))throw new InvalidDataException("不能循环挂载。");
          GearSources.Embed(context.Owner,package);
          list[i]=updated;draw();context.Report("已替换这一处挂载。原编号、启用状态与独立参数保留。",false);
        }catch(Exception ex){context.Report(ex.Message,true);}
      };
    }
    var items=GearMods.Items.Where(x=>x.Enabled&&x.Graph.Kind=="modifier"&&x.Gear.Id!=context.Owner.Id).OrderBy(x=>x.Graph.Name).ToList();
    string id=group["id"].Str();
    if(items.FirstOrDefault(x=>x.Gear.Id==id) is {} live)Choose("已发布 · v"+live.Gear.Revision,live);
    foreach(var history in context.Index.Items.Where(x=>x.Kind=="modifier"&&x.State==ModState.History&&x.Id==id&&x.Equipment&&x.Data["graph"]!=null).OrderByDescending(x=>x.Revision)){
      try{Choose("历史 · v"+history.Revision+"  "+history.Name,GearMods.Read(history.File));}
      catch(Exception ex){context.Report(ex.Message,true);}
    }
    var replace=new MenuItem{Header="更换节点组"};
    foreach(var entry in items.Where(x=>x.Gear.Id!=id))Choose(entry.Graph.Name+" · v"+entry.Gear.Revision+" · "+entry.Gear.Id[^6..],entry,replace);
    if(replace.HasItems)menu.Items.Add(replace);
    if(!menu.HasItems)menu.Items.Add(new MenuItem{Header="没有其他可选版本",IsEnabled=false});
    menu.IsOpen=true;
  }
}
