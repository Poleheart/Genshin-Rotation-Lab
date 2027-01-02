namespace Rotation;

partial class MainWin {
  sealed partial class EnemyPane {
    sealed record MonsterRow(string Id,string Name,string Kind,string Health,string Moves,int Revision,
      string Source,BlueprintDoc Draft,J Package,bool Used=false) {
      public string Key=>Source+"/"+Id;
      public string Title=>Name;
      public string Version=>Revision>0?"v"+Revision:"—";
      public string Status=>Used?"使用中":Source;
      public string Location=>Source=="排轴快照"?"排轴":"本机";
      public string Origin=>Source+(Revision>0?" v"+Revision:"");
      public string Hint=>Name+"   ·   "+Origin+(Used?"   ·   排轴正在使用":"")+
        "\n"+Kind+"   ·   生命上限 "+Health+"   ·   招式 "+Moves+"\n编号 "+Id;
      public Brush NameBrush=>B(Kind=="行动方案"?"#B99BFF":Kind=="遭遇"?Gold:Blue);
      public Brush StatusBrush=>B(Used?Green:Source=="草稿"?Gold:Dim);
    }
    readonly DataGrid table=Table(("名称","Title",0),("类型","Kind",88),("生命上限","Health",110),
      ("招式","Moves",58),("修订","Version",61),("来源","Location",70),("状态","Status",81));
    readonly TextBox search=Box();
    readonly ComboBox source=Pick(["全部来源","已注册","草稿","排轴快照","已停用"],0,null,108);
    readonly TextBlock emptyText=T("",Dim,14,true);
    readonly WrapPanel emptyActions=Wrap();
    readonly FrameworkElement browser;
    readonly List<MonsterRow> rows=[];
    // The library replaces its stored copy after an edit. Reuse the compiled
    // summary while that copy is unchanged, without retaining old drafts.
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<BlueprintDoc,MonsterRow> summaries=new();
    MonsterRow Selected=>table.SelectedItem as MonsterRow;
    bool filtering;
    FrameworkElement MakeBrowser(){
      table.Tag="工坊怪物";
      LibraryCell(table,0,"NameBrush","Hint");LibraryCell(table,6,"StatusBrush","Hint");
      search.Tag="怪物搜索";search.ToolTip="查找怪物、遭遇或行动方案，可输入名称、编号或类型。   Ctrl+F";
      source.Tag="怪物来源";source.ToolTip="按来源筛选。排轴快照包含当前使用的怪物和独立行动方案。";
      search.TextChanged+=(_,_)=>Filter();
      source.SelectionChanged+=(_,_)=>Filter();
      table.SelectionChanged+=(_,_)=>{if(!filtering)ShowSelection();};
      table.MouseDoubleClick+=(_,e)=>{
        if(e.ChangedButton==MouseButton.Left&&e.OriginalSource is DependencyObject item&&
           ItemsControl.ContainerFromElement(table,item) is DataGridRow){
          e.Handled=true;Safe(EditSelection);
        }
      };
      table.SizeChanged+=(_,e)=>{
        double width=UiUnits(e.NewSize.Width);
        // A version's HP is more useful than its type in a narrow dock.
        void Column(int index,bool show)=>table.Columns[index].Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Column(1,width>=443);Column(2,width>=328);Column(3,width>=585);
        Column(4,width>=518);Column(5,width>=675);
      };
      emptyText.HorizontalAlignment=HorizontalAlignment.Center;emptyText.Margin=M(6,8);
      emptyActions.HorizontalAlignment=HorizontalAlignment.Center;
      emptyActions.Children.Add(Btn("新建怪物",()=>Safe(()=>Create(EnemyGraph.Template("empty"))),true,"从空白的生命值节点开始编辑。"));
      emptyActions.Children.Add(Btn("从模板新建",()=>Safe(ChooseTemplate),false,"选择阶段、招式或遭遇的模板，创建独立草稿。"));
      var empty=Col(emptyText,emptyActions);
      empty.VerticalAlignment=VerticalAlignment.Center;
      var grid=new Grid();grid.Children.Add(table);grid.Children.Add(empty);
      var searchBar=LibrarySearchBar(source,search,"清除搜索并显示全部来源。");
      PreviewKeyDown+=(_,e)=>{if(!Editing&&!e.Handled)HandleKey(e);};
      return Docked(grid,Block(searchBar,Bar,4));
    }
    void ReloadList(){
      library.Reload();RefreshList();
      if(library.Errors.Count>0)Tell("部分文件未能载入　"+string.Join("  /  ",library.Errors),Gold);
      else Tell("已刷新本机怪物库。",Green);
    }
    static MonsterRow RowFor(BlueprintDoc draft,J pkg,string source){
      var spec=pkg?["program"];
      if(draft!=null)spec=EnemyGraph.Compile(Blueprint.CopyGraph(draft)).Spec;
      bool overlay=spec?["overlay"].Yes()==true||draft?.Nodes.Any(n=>n.Type==EnemyActions.Overlay)==true;
      bool scene=spec?["scene"]!=null||draft?.Nodes.Any(n=>n.Type=="sceneMain")==true;
      string kind=overlay?"行动方案":scene?"遭遇":"怪物";
      string health=overlay?"沿用目标":spec?["hp"] is {} hp?F(hp.D()):"待校验";
      string moves=spec==null?"—":(spec["behaviors"] as Arr??[]).Sum(x=>(x["moves"] as Arr)?.Count??0).ToString();
      return new(draft?.Id??spec["id"].Str(),draft?.Name??spec["name"].Str(),kind,health,moves,pkg?["revision"].I()??0,source,draft,pkg);
    }
    void RefreshList(string selectId=null){
      if(Editing)return;
      rows.Clear();
      foreach(var pkg in library.Registered.Values)
        rows.Add(RowFor(null,pkg,EnemyLibrary.Active(pkg)?"已注册":"已停用"));
      foreach(var draft in library.Drafts.Values){
        // Opening a release also creates a working draft. Show it separately
        // only after its source has actually diverged from that release.
        if(library.Registered.TryGetValue(draft.Id,out var local)&&
           J.DeepEquals(EnemyLibrary.CompileSource(draft),local["source"]))continue;
        rows.Add(summaries.GetValue(draft,doc=>RowFor(doc,null,"草稿")));
      }
      foreach(var active in new[]{EnemyLibrary.OverlayOf(w.plan),w.plan["enemyBlueprint"]}){
        if(active?["program"]==null)continue;
        int at=rows.FindIndex(r=>r.Id==active["program"]["id"].Str()&&
          (r.Draft!=null||r.Revision==active["revision"].I())&&
          J.DeepEquals(r.Draft!=null?EnemyLibrary.CompileSource(r.Draft):r.Package["source"],active["source"]));
        if(at>=0)rows[at]=rows[at] with {Used=true};
        else rows.Add(RowFor(null,active,"排轴快照") with {Used=true});
      }
      Filter(selectId);
    }
    void Filter(string selectId=null){
      if(filtering||Editing)return;
      filtering=true;
      try{
        var previous=Selected;
        var words=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var show=rows.Where(r=>(source.SelectedIndex<=0||source.SelectedIndex==3&&r.Used||r.Source==source.SelectedItem?.ToString())&&
          words.All(x=>(r.Hint+" "+r.Status).Contains(x,StringComparison.OrdinalIgnoreCase)))
          .OrderByDescending(r=>r.Used).ThenBy(r=>r.Name).ThenBy(r=>r.Source).ToList();
        var wanted=selectId==null?null:show.Where(r=>r.Id==selectId).OrderByDescending(r=>r.Draft!=null).FirstOrDefault();
        table.ItemsSource=show;
        table.SelectedItem=wanted??show.Find(r=>r.Key==previous?.Key)??show.Find(r=>r.Id==previous?.Id)??show.FirstOrDefault();
        if(Selected!=null)table.ScrollIntoView(Selected);
        bool none=rows.Count==0;
        Display(emptyText,show.Count==0);Display(emptyActions,none);
        emptyText.Text=none?"还没有自定义怪物":"没有匹配的怪物";
        state.Text=show.Count+" 项";state.Foreground=B(Dim);state.ToolTip="当前筛选下的怪物、遭遇和独立行动方案数量。";
      }finally{filtering=false;}
      ShowSelection();
    }
    void ShowSelection(){
      var selected=Selected;
      Display(edit,selected!=null);edit.IsEnabled=!running;
      UpdateApply(selected?.Id);
      if(running)return;
      if(selected==null){Tell(rows.Count==0?"从空白怪物或模板开始，也可以从「文件」导入怪物包。":"更换来源或清空搜索词后重试。");return;}
      Tell(selected.Origin+"   ·   "+selected.Kind+"   ·   招式 "+selected.Moves);
      message.ToolTip=selected.Hint;
    }
    BlueprintDoc ReadSnapshot(J pkg,bool protectLocal){
      var input=EnemyLibrary.Unpack(pkg);
      if(!protectLocal)return input;
      var source=pkg["source"];
      // A rehearsal snapshot can be older than both a published revision
      // and an unpublished draft. Never open it on top of the newer source.
      if(library.Drafts.TryGetValue(input.Id,out var existing)&&!J.DeepEquals(EnemyLibrary.CompileSource(existing),source)||
         library.Registered.TryGetValue(input.Id,out var local)&&!J.DeepEquals(local["source"],source))
        return EnemyLibrary.Copy(input);
      return input;
    }
    BlueprintDoc ReadSelection(bool protectLocal=true){
      var row=Selected??throw new InvalidOperationException("请先选择怪物。");
      return row.Draft??ReadSnapshot(row.Package,protectLocal);
    }
    void EditSelection(){
      if(!HasSelection()||Editing)return;
      if(Selected.Draft is {} draft){
        if(doc.Id==draft.Id&&J.DeepEquals(EnemyLibrary.CompileSource(doc),EnemyLibrary.CompileSource(draft)))ShowGraph();
        else OpenGraph(draft);
      }else ShowSnapshot(Selected.Package);
    }
  }
}
