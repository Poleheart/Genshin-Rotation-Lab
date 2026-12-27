namespace Rotation;

sealed partial class BlueprintPane {
  ComboBox MenuPicker(BlueprintNode owner,MenuDefinition spec,double current,Action<int> set,bool canvas,double width){
    int index=current>=0&&current<spec.Keys.Length&&current==Math.Truncate(current)?(int)current:-1;
    var box=Pick(spec.Labels,index,i=>{
      if(i>=0&&i<spec.Keys.Length&&i!=index)s.Edit(()=>set(i));
    },width);
    box.ToolTip=spec.Hint;
    if(canvas){
      box.MinHeight=0;box.Height=21;box.FontSize=11;box.Margin=M(0);box.Padding=M(2,0);
      box.PreviewMouseLeftButtonDown+=(_,_)=>{if(!selected.Contains(owner.Id))SelectOnly(owner.Id);};
    }
    return box;
  }
  UIElement MenuOnCanvas(BlueprintNode node,int row){
    if(row!=0||MenuCatalog.Find(node.Key) is not {} spec||Blueprint.NodeWidth(node)<195)return null;
    if(node.Type=="menuSelect"&&connected.ContainsKey(new(node.Id,"menu",true)))return null;
    return MenuPicker(node,spec,MenuCatalog.Selected(node)??-1,i=>node.Text=spec.Keys[i],true,
      Math.Clamp(Blueprint.NodeWidth(node)-(node.Type=="menuValue"?117:172),75,134));
  }
  void MenuProperties(BlueprintNode n){
    var items=MenuCatalog.All.Values.OrderBy(x=>x.Id!=MenuCatalog.Shape).ThenBy(x=>x.Name).ToArray();
    var spec=MenuCatalog.Find(n.Key);
    bool locked=s.Doc.Links.Any(l=>l.To.Node==n.Id||l.From.Node==n.Id);
    var kind=Pick(items.Select(x=>x.Name),Array.IndexOf(items,spec),i=>{
      if(i<0||items[i].Id==n.Key||locked)return;
      s.Edit(()=>{
        string label=n.Name;
        MenuCatalog.Configure(n,items[i].Id,n.Text);
        if(spec!=null&&label!=spec.Name)n.Name=label;
        n.ParameterOutputs=null;n.Overrides.Clear();
      });
    },158);
    kind.IsEnabled=!locked;
    kind.ToolTip=locked?"更换菜单类型前请先断开连线。":"拖动菜单端口到空白处可自动匹配菜单类型。";
    props.Children.Add(Labelled("菜单类型",kind,75));
    if(spec==null)return;
    bool mapped=n.Type=="menuSelect";
    string source=mapped?ParameterSource(n,"menu"):null;
    double index=MenuCatalog.Selected(n)??-1;
    if(source==null){
      var choice=MenuPicker(n,spec,index,i=>n.Text=spec.Keys[i],false,152);
      props.Children.Add(Labelled(mapped?"默认选项":"当前选项",choice,75));
      if(index>=0)props.Children.Add(Para(spec.Labels[(int)index]+"　·　序号 "+index+"　·　"+spec.Keys[(int)index],ColorOf(PortType.Menu)));
    }else props.Children.Add(Para("选项 ← "+source,Blue));
    if(mapped){
      props.Children.Add(Para("按当前选项取对应行的数值。可直接填写，或接入表达式。",Dim));
      ParameterRows(n);
    }else{
      props.Children.Add(Para("「"+spec.Name+"」连接同类菜单。「序号」从 0 起算，接到计算节点。自定义数值可用「按菜单选择」。",Dim));
      props.Children.Add(Para(spec.Hint,Dim));
    }
  }

  static double MenuFallback(BlueprintNode n,string port){
    if(MenuCatalog.IsNode(n.Type)&&port=="menu")return MenuCatalog.Selected(n)??0;
    if(n.Type is "input" or "output" or "constant")return n.Value;
    var opt=ParameterFields.Options(n).FirstOrDefault(p=>p.Id==port);
    return opt?.Read() is double d?d:0;
  }
}
