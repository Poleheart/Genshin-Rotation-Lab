using static Rotation.RuleBook;
namespace Rotation;

// Battle rules now use the actual BlueprintPane viewport and gestures.
// The rule book is the sole owner of persistence, undo and linked views.
sealed partial class RuleCanvas:Border {
  internal readonly RuleBook Book;
  internal readonly BlueprintPane Editor;
  internal RuleGraph Graph {get;private set;}
  internal Action<string,bool> Select;
  internal Action<string> Hint;
  internal Action<string,string> Navigate;
  internal string Group="",Selection="",Difference="",ErrorNode="";
  J values;
  readonly HashSet<string> ambiguous=new();
  string tracePath="";
  internal J Values {
    get=>values;
    set{
      values=value;
      ambiguous.Clear();
      if(values is not Obj data)return;
      // The evaluator also supplies the original node for legacy traces.
      // Never report the last invocation as the value of every instance.
      var seen=new Dictionary<string,double>();
      foreach(var (key,q) in data){
        var i=key.LastIndexOf('/');
        if(i<0)continue;
        var id=key[(i+1)..];
        if(!seen.TryAdd(id,q.D())&&seen[id]!=q.D()||q.D()!=data[id].D())ambiguous.Add(id);
      }
    }
  }
  internal bool ViewingSite(string wire)=>Trail.Count==0||wire==tracePath+wire[(wire.LastIndexOf('/')+1)..];
  internal J At(string wire)=>tracePath==""&&ambiguous.Contains(wire)?null:values?[tracePath+wire];
  internal bool InputIsBound(string id){
    if(!Trail.TryPeek(out var source))return false;
    var call=Find(Find(Doc,"groups",source.Group),"nodes",source.Call);
    return call?["bind"]?[id]!=null||call?["defaults"]?[id]!=null;
  }
  string TracePath(){
    string prefix="";
    foreach(var (group,call) in Trail.Reverse()){
      var site=Find(Find(Doc,"groups",group),"nodes",call);
      prefix=site?["bind"] is Obj {Count:>0}||site?["defaults"] is Obj {Count:>0}?prefix+call+"/":"";
    }
    return prefix;
  }
  internal Dictionary<string,string> Units=new();
  internal bool AutoFrame=true;
  internal bool PanelSelected=>Selection is SocketInterfaces.Inputs or SocketInterfaces.Outputs;
  internal readonly HashSet<string> Used=new();
  internal readonly Stack<(string Group,string Call)> Trail=new();
  internal Point Center=>Editor.RuleCenter;
  internal BlueprintDoc Draft=>Editor.Session.Doc;
  J Doc=>Book.Doc;
  J GroupDoc=>Find(Doc,"groups",Group);
  bool updating,localValue;
  internal RuleCanvas(MainWin w,RuleBook book){
    Book=book;ClipToBounds=true;Focusable=true;FocusVisualStyle=null;
    Child=Editor=new(w,new BlueprintSession(this));
  }
  internal void RefreshDoc(){
    if(GroupDoc==null||updating)return;
    updating=true;
    try{
      bool switched=Draft.Id!=Group;
      tracePath=TracePath();
      Graph=new(Book,GroupDoc);
      if(!localValue||switched){
        var d=Graph.Project();
        Used.Clear();
        var inputs=d.Links.ToLookup(x=>x.To.Node,x=>x.From.Node);
        var todo=new Queue<string>(d.Nodes.Where(n=>n.Type=="output").Select(n=>n.Id));
        while(todo.TryDequeue(out var id))if(Used.Add(id))foreach(var prev in inputs[id])todo.Enqueue(prev);
        Editor.RuleRefresh(d,switched);
      }
      if(switched)AutoFrame=true;
    }finally{updating=false;}
  }
  internal void Commit(bool structural){
    if(updating||Graph==null||Draft.Id!=Group)return;
    localValue=!structural;
    try{
      Selection=Editor.Picked??Group;
      Book.Edit(()=>Graph.Store(Draft));
      if(!structural)Editor.RulePaint();
    }catch(Exception e){Hint?.Invoke(e.Message);localValue=false;RefreshDoc();}
    finally{localValue=false;}
  }
  internal bool History(bool back){
    var version=Book.Version;
    Book.History(back);return Book.Version!=version;
  }
  internal void PickedChanged(){
    if(updating||Doc==null||Editor.BusyRendering)return;
    string id=Editor.Picked??Group;
    if(id!=Selection||Editor.RuleSelectionCount>1){Selection=id;Select?.Invoke(id,false);}
  }
  internal void Choose(string id){
    Selection=string.IsNullOrEmpty(id)?Group:id;
    Editor.RuleChoose(Selection);
  }
  internal void Enter(BlueprintNode n){
    if(n?.Rule?.Op=="call"){
      string target=Ref(n.Rule.Source);
      if(Find(Doc,"groups",target)==null||target==Group||Trail.Any(x=>x.Group==target)){
        Hint?.Invoke("未找到目标节点组或存在循环调用。");return;
      }
      Trail.Push((Group,n.Id));Navigate?.Invoke(target,null);
    }else if(Trail.TryPop(out var prev))Navigate?.Invoke(prev.Group,prev.Call);
    else Hint?.Invoke("选择调用节点后按 Tab 进入节点组。");
  }
  internal void Reveal(J node){if(node!=null)Editor.SelectNode(Id(node));}
  internal void Fit(){AutoFrame=true;Editor.FitView();}
  internal void AutoFit(){if(AutoFrame)Fit();}
  internal void Search()=>Editor.RuleSearch();
  internal void Cancel()=>Editor.RuleCancel();
  internal void RefreshValues()=>Editor.RulePaint();
  internal string Value(BlueprintNode node){
    string id=node.Id;
    string ReadTarget(){
      if(node.Muted||node.Rule?.Op is not ("port" or "present" or "count"))return "";
      string port=Ref(node.Rule.Source);
      if(Find(Doc,"ports",port) is not {} declaration)return "";
      string label=Title(declaration);
      return List(Doc,"ports").Count(p=>Title(p)==label)>1?label+" ["+port+"]":label;
    }
    string target=ReadTarget();
    if(!Used.Contains(id))return "未接入组输出"+(target==""?"":" · "+target);
    var v=At(id);
    var unit=Units.GetValueOrDefault(id,node.Unit);
    string desc=UnitText(unit);
    if(node.Rule?.Op=="call"&&node.Rule.Out.Length>1){
      desc=node.Rule.Out.FirstOrDefault(p=>p.Id=="value")?.Label??"主结果";
      if(v==null)foreach(var output in node.Rule.Out){
        var extra=At(RuleGraph.Wire(new(id,output.Id)));
        if(extra!=null)return output.Label+"    "+FormulaNames.Show(extra.D(),SocketInterfaces.Unit(output.Type));
      }
    }
    if(tracePath==""&&ambiguous.Contains(id))return "多次调用 · 从调用方进入";
    if(target!=""){
      if(v!=null)return FormulaNames.Show(v.D(),unit)+"  ·  "+target;
      return Values!=null?"未取值 · "+target:"读取   "+target;
    }
    if(v!=null)return desc+"    "+FormulaNames.Show(v.D(),unit);
    if(node.Muted)return Editor.RuleMuteNote(node);
    if(Values!=null)return "本次未取值";
    return node.Rule?.Op=="call"?"Tab 进入组":desc;
  }
  static string UnitText(string unit)=>string.IsNullOrEmpty(unit)?"按连线推断":FormulaNames.Unit(unit);
}

sealed partial class BlueprintPane {
  RuleCanvas rules=>s.Rules;
  internal Point RuleCenter=>ViewCenterWorld();
  internal bool BusyRendering=>suppress;
  internal int RuleSelectionCount=>selected.Count;
  internal string Picked=>selected.LastOrDefault();
  internal string RuleMuteNote(BlueprintNode n)=>MuteNote(n);
  internal void RuleRefresh(BlueprintDoc doc,bool switched){
    if(mode!=Mode.None)CancelDrag(false);
    if(searchLayer!=null)CloseSearch();
    if(switched)selected.Clear();
    s.Project(doc);
    Render();
    if(selected.Count<=1||!selected.Contains(rules.Selection))RuleChoose(rules.Selection);
  }
  internal void RuleChoose(string id){
    selected.Clear();
    if(!string.IsNullOrEmpty(id)&&visibleNodes.ContainsKey(CanvasId(id)))selected.Add(CanvasId(id));
    Paint();
  }
  internal void RulePaint()=>Paint();
  internal void RuleSearch()=>SearchNodes();
  internal void RuleCancel(){if(mode!=Mode.None)CancelDrag();CloseSearch();}
  internal void RuleSwitch(string id){RuleChoose(id);ToggleMute();}
  internal void RuleAddPort(bool input,string unit)=>NewSocket(new(input?SocketInterfaces.Inputs:SocketInterfaces.Outputs,SocketInterfaces.More,!input),FormulaOps.Unit(unit));
  internal void RuleDelete(BlueprintNode param)=>DeleteArgument(s.Doc,param);
  internal void RuleFocus(string id)=>CenterOn(id);
  string NodeOutline(BlueprintNode n){
    if(rules!=null){
      if(n.Id==rules.ErrorNode)return "#FF7669";
      if(n.Id==rules.Difference)return Gold;
    }
    return selected.Contains(n.Id)?"@canvas.selection":n.Muted?"#915357":"#414650";
  }
  void RuleReadout(BlueprintNode n,StackPanel body){
    if(n.Rule==null||rules==null)return;
    var row=T(rules.Value(n),RuleInk(n),11,true);row.Height=Blueprint.RowH;
    row.Margin=new(0);row.TextAlignment=TextAlignment.Center;row.ToolTip=row.Text;
    body.Children.Add(row);nodeReadout[n.Id]=row;
  }
  string RuleInk(BlueprintNode n)=>n.Id==rules.ErrorNode||n.Muted?"#F79790":
    n.Id==rules.Difference||!rules.Used.Contains(n.Id)?Gold:rules.At(n.Id)!=null?Green:Dim;
}
