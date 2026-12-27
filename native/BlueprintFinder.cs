namespace Rotation;

sealed partial class BlueprintPane {
  // A node id is local to a definition. Keep the whole route, never a label or
  // an index into the live document (undo replaces the document).
  sealed record FindRow(string Label,string Terms,string Group,string[] Calls,string Node,bool Event=false){
    public override string ToString()=>Label;
    public bool Matches(string[] words)=>words.All(word=>Terms.Contains(word,StringComparison.OrdinalIgnoreCase));
  }
  static IEnumerable<FindRow> ExistingNodes(BlueprintDoc doc){
    IEnumerable<FindRow> Walk(List<BlueprintNode> nodes,string path,string group,string[] calls){
      foreach(var n in nodes){
        string label=path+"  ›  "+LegacyNodes.Prefix(n)+(n.Muted?"[禁用] ":"")+n.Name+"   ·   "+LegacyNodes.Title(n)+"   "+n.Id;
        var ports=Blueprint.Ports(n);
        string sockets=string.Join(" ",ports.In.Concat(ports.Out).Select(p=>p.Id+" "+p.Label));
        yield return new(label,$"{label} {group} {n.Type} {n.Key} {n.Text} {sockets}",group,calls,n.Id);
        if(n.Formula!=null&&n.Type is "formulaGroup" or "createBuff")
          foreach(var hit in Walk(n.Formula.Nodes,path+"  ›  "+n.Name,group,[..calls,n.Id]))yield return hit;
      }
    }
    foreach(var row in Walk(doc.Nodes,doc.Name,null,[]))yield return row;
    foreach(var g in doc.Groups)
      foreach(var row in Walk(g.Nodes,"执行组  ›  "+g.Name,g.Id,[]))yield return row;
    foreach(var t in doc.Tracks)foreach(var ev in t.Events){
      string label="时间轴  ›  "+t.Name+"  ›  F"+ev.Frame+"   "+ev.Name+"   "+ev.Id;
      yield return new(label,label+" "+ev.Group,null,[],ev.Id,true);
    }
  }
  void GoToResult(FindRow row){
    if(row.Event){LocateEvent(row.Node);return;}
    void Enter(BlueprintPane pane,int depth){
      if(pane.timelineMode&&!pane.SplitVisible)pane.SetTimeline(false);
      pane.timelineFocus=false;
      if(depth<0)pane.OpenTimelineGroup(row.Group,true);
      else if(depth<row.Calls.Length)pane.EditInside(pane.s.Doc.Nodes.FirstOrDefault(n=>n.Id==row.Calls[depth]));
      else if(pane.s.Doc.Nodes.Any(n=>n.Id==row.Node)){
        pane.viewport.Focus();pane.SelectNode(row.Node);return;
      }
      var child=pane.activeChild;
      if(child==null){pane.Tell("目标已更改，请重新查找。",Gold);return;}
      void Ready(object sender,RoutedEventArgs e){
        child.Loaded-=Ready;
        if(pane.activeChild==child)Enter(child,depth+1);
      }
      if(child.IsLoaded)Enter(child,depth+1);else child.Loaded+=Ready;
    }
    Enter(this,row.Group==null?0:-1);
  }
  string lastFind="";
  void FindExisting(){
    var dialog=Dialog(w,"查找已有节点与时间轴事件",890,530);
    dialog.Owner=Window.GetWindow(this)??w;
    var search=Box();search.Text=lastFind;
    var list=new ListBox{Background=B(PanelBg),Foreground=B(White),FontSize=13};
    var summary=T("",Dim,12);
    var entries=ExistingNodes(s.Doc).ToArray();
    void Fill(){
      var words=search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
      var hits=entries.Where(r=>r.Matches(words)).ToArray();
      summary.Text=$"{hits.Length} / {entries.Length}    名称、类型、编号、端口或变量名。输入「旧版」查找兼容节点";
      list.ItemsSource=hits;
      if(hits.Length>0){list.SelectedIndex=0;list.ScrollIntoView(hits[0]);}
    }
    FindRow chosen=null;
    void Pick(){if(list.SelectedItem is FindRow row){chosen=row;dialog.DialogResult=true;}}
    search.TextChanged+=(_,_)=>Fill();
    list.MouseDoubleClick+=(_,e)=>{if(Ancestor<ListBoxItem>(e.OriginalSource as DependencyObject)!=null)Pick();};
    dialog.PreviewKeyDown+=(_,e)=>{
      if(e.Key==Key.Escape)dialog.Close();
      else if(e.Key==Key.Enter)Pick();
      else if(e.Key is Key.Up or Key.Down&&list.Items.Count>0){
        list.SelectedIndex=Math.Clamp(list.SelectedIndex+(e.Key==Key.Up?-1:1),0,list.Items.Count-1);
        list.ScrollIntoView(list.SelectedItem);
      }else return;
      e.Handled=true;
    };
    var panel=new DockPanel{Margin=M(12)};
    panel.Children.Add(Pin(summary,Dock.Top));panel.Children.Add(Pin(search,Dock.Top));
    panel.Children.Add(Pin(Btn("定位所选项    Enter",Pick),Dock.Bottom));
    panel.Children.Add(list);dialog.Content=panel;Fill();
    dialog.ContentRendered+=(_,_)=>{search.Focus();search.SelectAll();};
    if(dialog.ShowDialog()==true){lastFind=search.Text;GoToResult(chosen);}
  }
}
