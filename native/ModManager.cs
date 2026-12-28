namespace Rotation;

partial class MainWin {
  GearLibrary gearLibrary;
  internal GearLibrary GearMods=>gearLibrary??=new GearLibrary(Path.Combine(Home,"mods"),db);

  void ShowMods()=>OpenModArea("模组管理器");
  internal void RefreshMods(){
    foreach(var pane in workspace.Leaves().Select(a=>a.Live?.Content).OfType<ModManager>())pane.Refresh();
    foreach(var pane in workspace.Leaves().Select(a=>a.Live?.Content).OfType<ElementWorkspace>())pane.ReloadSets();
  }
  internal void EditGear(BlueprintDoc original,bool copy=false) {
    var graph=Blueprint.Parse(Blueprint.Serialize(original));
    graph.Id=Blueprint.NewObjectId();
    if(copy){
      graph.Name+=" · 副本";
      if(graph.Gear!=null){graph.Gear.Id="";graph.Gear.Revision=0;}
    }
    Blueprints().LoadTemplate(graph);
    var area=workspace.Leaves().FirstOrDefault(a=>a.Kind=="蓝图编辑器")??maximized??workspace.Leaves().Last();
    maximized=area;
    if(area.Kind=="蓝图编辑器")DrawWorkspace();else ChangeArea(area,"蓝图编辑器");
    // Fit after WPF measures the maximized viewport, not its initial zero size.
    Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{
      if(area.Live?.Content is BlueprintPane pane && pane.IsVisible && pane.Session.Doc==graph)
        pane.FitView();
    }));
  }

  internal void RegisterGear(BlueprintSession session,string kind)=>GearWindow(session.Doc,kind,session).ShowDialog();

  internal Window GearWindow(BlueprintDoc source,string kind,BlueprintSession session=null,ModEntry draft=null,Action<GearPackage> published=null,Window owner=null,Action<BlueprintDoc> local=null) {
    bool detached=source.Kind=="skill"||source.Gear!=null&&source.Kind!=kind;
    var doc=detached?BehaviorGraph.Target(source,kind):Blueprint.CopyGraph(source);
    if((session==null&&draft==null&&local==null)||detached)doc.Id=Blueprint.NewObjectId();
    doc.Kind=kind;
    bool weapon=kind=="weapon",group=kind=="modifier";
    var gear=doc.Kind==kind && doc.Gear!=null ? doc.Gear.Clone() : new GearDefinition();
    if(weapon && doc.Gear==null && doc.Name=="模板 · 秘星典谕")gear.Curve="starsealededict";
    if(!GearDefinition.ValidId(gear.Id)){gear.Id=GearDefinition.NewId();gear.Revision=0;}
    var old=GearMods.Find(gear.Id);
    var catalog=new ModCatalog(Home,plan);
    var title=group?"节点组":weapon?"武器":"圣遗物套装";
    var dialog=Dialog(owner??this,(local!=null?"本次挂载 · ":session!=null?"注册":"编辑")+title+"   /   "+doc.Name,940,Math.Min(790,DesktopBounds.Visible.Height));
    var name=Box(doc.Name.Replace("模板 · ","").Trim());
    name.Tag="装备名称";
    var form=Col(T(group?"装备节点组":weapon?"武器定义":"套装定义",Blue,16,true),Labelled("显示名称",name));
    var note=Para(old==null?"注册后，所有排轴都可以选择这件装备。":"已注册 v"+old.Gear.Revision+"  ·  更新后旧方案保留已选版本，可在角色配置中手动换新。",Dim);
    var error=Para("",Gold);error.Visibility=Visibility.Collapsed;
    void Report(string text,bool failed){
      error.Text=text;error.Foreground=B(failed?Gold:Green);error.Visibility=Visibility.Visible;
    }
    var tabs=new TabControl{Tag="装备定义标签"};
    void Tab(string label,UIElement child)=>tabs.Items.Add(new TabItem{Header=label,Content=Scroll(Block(child,PanelBg,13))});
    var summary=T("",Blue,14,true);
    var context=new GearContext(dialog,gear,catalog,Report,kind=="set");
    Tab("基本资料",form);
    Tab("挂载节点组",Col(Para("从上到下执行。每个挂载拥有自己的编号和公开参数。"+(kind=="set"?"每套按实际穿戴件数加载一次，达到门槛才启用该行。":"")),
      ModifierPanel(gear.Modifiers,group?"子节点组":weapon?"武器节点组":"套装节点组",context)));
    var sourceInfo=Col();
    void EditGraph(){
      var graph=Blueprint.CopyGraph(doc);graph.Name=name.Text;graph.Gear=gear.Clone();
      GearGraphWindow(dialog,graph,title+"   /   当前源图",edited=>{
        doc=edited;name.Text=edited.Name;UpdateSource();Report("源图已放入当前草稿。",false);
      },"应用源图").ShowDialog();
    }
    void UpdateSource(){
      sourceInfo.Children.Clear();
      var affected=old==null?0:catalog.References.Count(x=>x.Id==old.Gear.Id);
      summary.Text=$"当前源图   ·   {doc.Nodes.Count} 个节点    {doc.Links.Count} 条连线";
      sourceInfo.Children.Add(summary);
      sourceInfo.Children.Add(Para("引用 "+affected+" 处。更新注册后，现有挂载和队伍仍使用原修订。单个挂载请在「挂载节点组」中调整。"));
      sourceInfo.Children.Add(Btn("编辑源图",EditGraph,true));
      if(doc.Nodes.Count==0)sourceInfo.Children.Add(Para(group?"可以新建节点，或在挂载页组合多个子组。":"可只设置基础资料，稍后再添加节点组。"));
      else{
        var graph=BlueprintIr.Compile(doc,true);
        foreach(var p in graph.Inputs.Values)sourceInfo.Children.Add(T(p["name"].Str()+"   ·   "+p["default"]+(p["unit"].Str()=="percent"?" %":""),White));
        foreach(var issue in graph.Issues.Where(x=>x.Level==IssueLevel.Error).Take(6))
          sourceInfo.Children.Add(Para(issue.NodeId+"   "+issue.PortId+"   "+issue.Message,Gold));
      }
    }
    Tab("对象源图",sourceInfo);UpdateSource();
    form.Children.Add(Labelled("对象编号",T(gear.Id,Dim,12)));
    form.Children.Add(Wrap(Btn("管理节点组",()=>tabs.SelectedIndex=1,true),Btn("编辑源图",EditGraph)));
    NumericField Num(double value,Action<double> set,int width=102,bool whole=false,int min=0,int max=100000)=>
      new NumericField(value.ToString("0.########",CultureInfo.InvariantCulture),min,max,whole,v=>{
        if(double.TryParse(v,CultureInfo.InvariantCulture,out var x))set(x);
      },width);
    if(group){
      note.Text="可在武器、套装、其他节点组或单件圣遗物上添加。";
      form.Children.Add(Para("每次添加都会创建一个独立实例。连接到效果的数值、百分比输入可以在装备外部单独调整。"));
      form.Children.Add(Para("在「对象源图」可查看公开输入和影响范围。"));
    } else if(weapon){
      var curves=Col();
      void DrawCurve(){
        curves.Children.Clear();
        var choices=db["weapons"].Pairs().Where(x=>x.Value["type"].Str()==gear.Type)
          .OrderByDescending(x=>x.Value["star"].I()).ThenBy(x=>x.Value["name"].Str())
          .Select(x=>(x.Key,x.Value["star"]+"★   "+x.Value["name"])).ToList();
        if(!choices.Any(x=>x.Key==gear.Curve))gear.Curve="";
        curves.Children.Add(Labelled("属性成长",KeyPick(choices.Prepend(("","自定义成长曲线")),gear.Curve,key=>{
          gear.Curve=key;DrawCurve();
        })));
        if(gear.Curve!=""){
          curves.Children.Add(Para("沿用所选武器各等级和突破阶段的基础攻击力、副属性。被动效果只执行当前节点图。"));
          return;
        }
        curves.Children.Add(Labelled("副属性",KeyPick(GearDefinition.Stats.Select(k=>(k,k==""?"无":db["stats"][k].Str())),gear.Substat,k=>gear.Substat=k)));
        curves.Children.Add(Para("在相邻等级之间线性插值。基础攻击力不含突破，另按武器突破上限加上对应行的累计值。百分比填写面板数字，例如 66.2 表示 66.2%。"));
        TextBlock Head(string title,int width){var h=T(title,Dim,12,true);h.Width=width;return h;}
        curves.Children.Add(Row(Head("等级",64),Head("基础攻击力",128),Head("副属性",128),Head("突破上限",80),Head("累计突破攻击力",132)));
        int[] levels=[1,20,40,50,60,70,80,90];
        for(int j=0;j<levels.Length;j++){
          int i=j;
          var row=Row(Head("Lv. "+levels[i],64),Num(gear.Attack[i],x=>gear.Attack[i]=x,132,false,1),
            Num(gear.Secondary[i],x=>gear.Secondary[i]=x,132));
          if(i>0) {
            row.Children.Add(Head("≤ "+levels[i],80));
            row.Children.Add(Num(gear.Ascension[i-1],x=>gear.Ascension[i-1]=x,132));
          }
          curves.Children.Add(row);
        }
      }
      form.Children.Add(Labelled("武器类型",KeyPick(GearDefinition.Types.Select(k=>(k,db["types"][k].Str())),gear.Type,k=>{
        gear.Type=k;DrawCurve();
      })));
      form.Children.Add(Labelled("星级",Num(gear.Star,v=>gear.Star=(int)v,110,true,1,5)));
      form.Children.Add(curves);DrawCurve();
      form.Children.Add(Para("被动效果使用当前蓝图。在角色配置中选择精炼 1 至 5，蓝图中的「精炼」节点会读取实际等阶。"));
    } else {
      form.Children.Add(Labelled("星级范围",Row(Num(gear.MinStar,v=>gear.MinStar=(int)v,98,true,1,5),
        T("至"),Num(gear.Star,v=>gear.Star=(int)v,98,true,1,5))));
      form.Children.Add(Check("仅限理之冠 · 一件生效",gear.CircletOnly,v=>gear.CircletOnly=v));
      for(int j=0;j<5;j++){
        int i=j;form.Children.Add(Labelled(db["parts"][i].Str(),Box(gear.Parts[i],double.NaN,t=>gear.Parts[i]=t)));
      }
      form.Children.Add(T("套装效果",Blue,14,true));
      form.Children.Add(Para("在挂载页给各节点组设置 1 到 5 件门槛。需要在源图内分别判定时使用「套装件数」条件。"));
      foreach(var n in doc.Nodes.Where(n=>n.Type=="buff"&&n.SetCount>0 || n.Type=="condition"&&n.Check=="setCount"))
        form.Children.Add(T($"{(n.Type=="buff"?n.SetCount:n.Num)} 件  ·  {n.Name}",Green,12));
    }
    string file=draft?.File;
    J previous=draft?.Data;
    void ReadForm(){
      doc.Name=name.Text.Trim();
      if(doc.Name.Length is 0 or >64)throw new InvalidDataException("名称长度应为 1 到 64 个字符。");
      GearSources.Collect(gear,GearMods,catalog);
      doc.Gear=gear.Clone();
    }
    void CheckDraft(){
      if(file==null)return;
      if(!File.Exists(file)||!J.DeepEquals(previous,J.Parse(File.ReadAllText(file))))throw new InvalidOperationException("原草稿已经变化。请重新打开或注册副本。");
    }
    void SaveDraft(){
      try{
        ReadForm();
        if(session!=null&&!detached)session.ApplyDraft(doc);
        else{
          CheckDraft();
          var path=file??Path.Combine(Home,"blueprints",doc.Id+Blueprint.Ext);
          if(file==null&&File.Exists(path))throw new InvalidDataException("草稿编号冲突。");
          if(blueprints?.File==path)blueprints.ApplyDraft(doc);
          else{var store=new BlueprintSession(Path.Combine(Home,"blueprints"),Blueprint.CopyGraph(doc),path);store.Save();}
          file=path;previous=J.Parse(File.ReadAllText(file));
        }
        RefreshMods();Report("草稿已保存。注册库和方案保持原状。",false);
      }catch(Exception ex){Report(ex.Message,true);}
    }
    void Preview(){
      try{
        ReadForm();
        var temp=Blueprint.CopyGraph(doc);temp.Gear.Revision=Math.Max(1,gear.Revision);
        var pkg=new GearPackage{Graph=temp};pkg.Compile(db);
        string count=GearSources.Walk(gear.Modifiers).Count().ToString();
        Report("校验通过    ·    "+count+" 处挂载    ·    当前图公开输入 "+pkg.Snapshot["inputs"].AsArray().Count+" 项",false);
      }catch(Exception ex){Report(ex.Message,true);}
    }
    void Publish(bool copy) {
      try{
        ReadForm();if(!copy)CheckDraft();
        var saved=GearMods.Register(doc,gear,name.Text,kind,copy);
        string warning="";
        try{
          if(session!=null&&!detached)session.ApplyDraft(saved.Graph);
          else if(file!=null&&!copy){
            CheckDraft();
            if(blueprints?.File==file)blueprints.ApplyDraft(saved.Graph);
            else new BlueprintSession(Path.Combine(Home,"blueprints"),Blueprint.CopyGraph(saved.Graph),file).Save();
          }
        }catch(Exception ex){warning="    ·    草稿同步失败 "+ex.Message;}
        RefreshMods();dialog.Close();published?.Invoke(saved);
        status.Text=$"已注册  {saved.Graph.Name}  v{saved.Gear.Revision}  ·  "+(group?"可在装备与圣遗物部位添加":"角色配置中可选")+warning;
        status.Foreground=B(warning==""?Green:Gold);
      }catch(Exception e){Report(e.Message,true);}
    }
    var bar=Wrap(Btn("取消",dialog.Close));
    if(local!=null){
      note.Text="修改只保存在当前角色的挂载副本里。关闭角色定义前请保存草稿或注册。";
      tabs.SelectedIndex=1;
      bar.Children.Add(Btn("校验",Preview));
      bar.Children.Add(Btn("应用到当前角色",()=>{
        try{
          ReadForm();
          doc.Gear.Revision=Math.Max(1,gear.Revision);
          new GearPackage{Graph=Blueprint.CopyGraph(doc)}.Compile(db);
          local(doc);dialog.Close();
        }catch(Exception ex){Report(ex.Message,true);}
      },true));
    }else{
      bar.Children.Add(Btn("保存草稿",SaveDraft));bar.Children.Add(Btn("校验",Preview));
      if(old!=null)bar.Children.Add(Btn("注册为副本",()=>Publish(true)));
      bar.Children.Add(Btn(session==null?"保存并注册":old==null?"注册并启用":"更新并启用",()=>Publish(false),true));
    }
    dialog.Content=Block(Docked(tabs,bottom:Block(Col(note,error,bar),Bar,8)),Back,8);
    return dialog;
  }

}
