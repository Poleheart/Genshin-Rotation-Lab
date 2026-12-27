namespace Rotation;

sealed record CodeLocation(string Node,string Port,string Call,string Group,string Event);
sealed partial class IrResult {
  // Metadata lives alongside the generated JSON. The engine protocol and
  // previously saved snapshots stay byte-compatible.
  readonly Dictionary<JsonNode,CodeLocation> marks=new(ReferenceEqualityComparer.Instance);
  public string Call,Group,Event;
  internal int ExpandedGroups,ExpressionCalls,ExpressionTerms,ProgramTerms;
  internal Func<BlueprintNode,JsonNode> Argument;
  internal T Mark<T>(T value,string id,string port=null) where T:JsonNode{
    if(value!=null)marks[value]=new(id,port,Call,Group,Event);
    return value;
  }
  // Field declarations are lowered to attributes on the grant command.
  // Retain the origin of the pure definition, including group boundaries.
  internal T MarkDefinition<T>(T value,JsonNode source,string id,string port) where T:JsonNode{
    if(!marks.TryGetValue(source,out var at))return Mark(value,id,port);
    marks[value]=at with{Node=id,Port=port};
    return value;
  }
  internal Dictionary<string,CodeLocation> Sources()=>marks.Where(x=>ReferenceEquals(x.Key.Root,Spec))
    .ToDictionary(x=>x.Key.GetPath(),x=>x.Value);
  public string Digest=>Spec==null?"":Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
    System.Text.Encoding.UTF8.GetBytes(Spec.ToJsonString()))).ToLowerInvariant();
}

sealed partial class BlueprintPane {
  void ShowSources(){
    s.Refresh();
    var compiled=s.Compilation;
    if(compiled?.Ok!=true){
      var first=s.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error);
      if(first!=null)Locate(first);
      Tell(first?.Message??"需要可编译的技能或装备图。",Gold);return;
    }
    var box=Dialog(w,"编译来源",910,530);
    var panel=new DockPanel{Margin=M(12)};
    var search=Box();
    var list=new ListBox{Background=B(PanelBg),Foreground=B(White),FontSize=13};
    var index=compiled.Sources();
    var rows=new List<(string label,CodeLocation src)>();
    void Fill(){
      rows.Clear();
      foreach(var (path,src) in index){
        var group=s.Doc.Groups.FirstOrDefault(g=>g.Id==src.Group);
        var node=(group?.Nodes??s.Doc.Nodes).FirstOrDefault(n=>n.Id==src.Node);
        string label=path+"    "+(group==null?"":group.Name+" / ")+(node?.Name??"时间轴事件")+"  "+src.Node+
          (src.Port==null?"":" · "+src.Port)+(src.Call==null?"":"   调用 "+src.Call)+(src.Event==null?"":"   事件 "+src.Event);
        if(label.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))rows.Add((label,src));
      }
      list.ItemsSource=rows.Select(r=>r.label).ToList();list.SelectedIndex=rows.Count>0?0:-1;
    }
    search.TextChanged+=(_,_)=>Fill();
    CodeLocation selected=null;
    void Choose(){if(list.SelectedIndex<0)return;selected=rows[list.SelectedIndex].src;box.DialogResult=true;}
    list.MouseDoubleClick+=(_,_)=>Choose();
    box.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter)Choose();if(e.Key==Key.Escape)box.Close();};
    panel.Children.Add(Pin(T($"修订 {s.Revision}    {index.Count} 处来源    程序摘要 {compiled.Digest[..16]}    可搜索路径、名称或编号",Dim,12),Dock.Top));
    panel.Children.Add(Pin(search,Dock.Top));
    panel.Children.Add(Pin(Btn("定位节点或事件",Choose),Dock.Bottom));
    panel.Children.Add(list);Fill();box.Content=panel;
    if(box.ShowDialog()!=true)return;
    if(selected.Event!=null)LocateEvent(selected.Event);
    else if(s.Doc.Nodes.FirstOrDefault(n=>n.Id==selected.Call&&n.Type=="createBuff") is {} closure)
      OpenClosure(closure,selected.Node);
    else SelectNode(selected.Call??selected.Node);
  }
}
