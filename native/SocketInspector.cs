namespace Rotation;

sealed partial class BlueprintPane {
  void ShowInterface(bool inputs,Point? at=null){
    var exists=inputs?s.Doc.Panels?.Input:s.Doc.Panels?.Output;
    if(exists==null)s.Edit(()=>SocketInterfaces.ShowPanel(s.Doc,inputs,at));
    var panel=visibleNodes.Values.FirstOrDefault(x=>x.Type==(inputs?SocketInterfaces.Inputs:SocketInterfaces.Outputs));
    if(panel!=null)SelectNode(panel.Id);
  }
  static IEnumerable<PortType> SocketTypes(BlueprintNode n,bool input){
    var kind=SocketInterfaces.Extension(n,input);
    if(kind==SocketKind.Export){yield return PortType.BuffKey;yield break;}
    foreach(var t in StrikeNodes.Channels)if(SocketInterfaces.Accepts(n,kind,t))yield return t;
    if(SocketInterfaces.IsPanel(n)&&n.Key=="rules"){
      foreach(var unit in FormulaNames.Units.Keys)yield return FormulaOps.Unit(unit);
      yield break;
    }
    foreach(var type in new[]{PortType.ModDefinition,PortType.RuleAmount,PortType.RuleFactor,PortType.Number,PortType.Percent,PortType.Boolean,PortType.Integer,PortType.ObjectRef,PortType.ObjectSlot,PortType.ObjectSet,PortType.Area,PortType.Exec}){
      if(kind==SocketKind.Result&&type==PortType.Percent)continue;
      if(SocketInterfaces.Accepts(n,kind,type))yield return type;
    }
  }
  static string PortCaption(SocketKind kind,PortType type){
    string t=Blueprint.PortLabel(type);
    return kind switch{
      SocketKind.Effect when type is PortType.ModDefinition or PortType.BuffEffect=>"添加修正",
      SocketKind.Result=>"添加效果",
      SocketKind.Capture or SocketKind.Effect=>"捕获参数  ·  "+t,
      SocketKind.GroupInput=>"添加输入  ·  "+t,
      SocketKind.GroupOutput=>"添加输出  ·  "+t,
      SocketKind.Interval=>"添加间隔帧",SocketKind.Attack=>"添加 · "+t,
      SocketKind.Export=>"公开 Buff 效果",
      _=>"添加字段  ·  "+t
    };
  }
  void NewSocket(PortTag tag,PortType type){
    if(!sockets.TryGetValue(tag,out var mark))return;
    var host=mark.Host;var kind=SocketInterfaces.Extension(host,tag.Input);
    if(!SocketInterfaces.Accepts(host,kind,type))return;
    if(kind==SocketKind.Field&&SocketInterfaces.Peers(s.Doc,host).Any(t=>t.Signal.Fields is not {Count:<16})){
      Tell("该自定义事件已有 16 个字段。",Gold);return;
    }
    selected.Clear();selected.Add(host.Id);
    s.Edit(()=>{
      var created=SocketInterfaces.Extend(s.Doc,host,tag.Input,type,wired:false);
      if(kind==SocketKind.Export)selectedExport=created.NodeId;
    });
    Tell("已"+PortCaption(kind,type)+"，可在右侧调整顺序与名称。");
  }
  ContextMenu MenuForPort(PortTag tag){
    if(!sockets.TryGetValue(tag,out var mark))return null;
    var menu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,PlacementTarget=viewport};
    void Item(string name,Action doIt){
      var i=new MenuItem{Header=name};i.Click+=(_,_)=>doIt();menu.Items.Add(i);
    }
    var host=mark.Host;
    if(tag.IsNew){
      var kind=SocketInterfaces.Extension(host,tag.Input);
      foreach(var type in SocketTypes(host,tag.Input))Item(PortCaption(kind,type),()=>NewSocket(tag,type));
      return menu;
    }
    var links=connected.GetValueOrDefault(tag)??[];
    if(rules==null&&links.Count==0&&MenuCatalog.Find(mark.Def.MenuId) is {} spec){
      if(tag.Input)Item("创建「"+spec.Name+"」菜单值并连接",()=>AddAt("menuValue",new Point(host.X-70,host.Y+55),tag,"menu",groupId:spec.Id));
      else Item("按「"+spec.Name+"」选择数值",()=>AddAt("menuSelect",new Point(host.X+Blueprint.NodeWidth(host)+70,host.Y+55),tag,"menu",groupId:spec.Id));
    }
    var id=tag.Input?tag.PortId:ParameterFields.Origin(tag.PortId);
    if(id!=null&&ParameterFields.Options(host).Any(x=>x.Id==id)){
      bool visible=host.ParameterOutputs?.Contains(id)==true;
      if(!visible||!s.Doc.Links.Any(x=>x.From.Node==host.Id&&x.From.Port==ParameterFields.Tap(id)))
        Item(visible?"隐藏参数输出":"将此参数显示为输出",()=>ToggleParameter(host,id,true));
    }
    if(links.Count>0)Item(links.Count==1?"断开连线":"断开全部 "+links.Count+" 条连线",()=>s.Edit(()=>s.Doc.Links.RemoveAll(links.Contains)));
    if(SocketInterfaces.IsPanel(host)||host.Type=="buffContext"&&tag.NodeId!=host.Id){
      var entry=s.Doc.Nodes.First(v=>v.Id==tag.NodeId);
      if(entry.Type=="exposeBuff"){
        Item("编辑公开效果",()=>{selectedExport=entry.Id;SelectOnly(host.Id);RefreshProps();});
        Item(entry.Muted?"启用端口":"禁用端口",()=>s.Edit(()=>entry.Muted=!entry.Muted));
      }else{
        Item("重命名接口",()=>RenameItem(entry.Name,v=>entry.Name=v));
        if(entry.Type=="input")Item(entry.Muted?"启用输入":"禁用输入",()=>s.Edit(()=>entry.Muted=!entry.Muted));
      }
      Item("上移接口",()=>s.Edit(()=>SocketInterfaces.Reorder(s.Doc,entry,-1)));
      Item("下移接口",()=>s.Edit(()=>SocketInterfaces.Reorder(s.Doc,entry,1)));
      if(rules==null||entry.Id!=RuleGraph.Main)Item("移除接口",()=>DeleteArgument(s.Doc,entry));
    }else if(host.Type=="bindMod"&&BuffClosure.Slots(host).Contains(tag.PortId)){
      string slotId=tag.PortId;
      Item("重命名修正",()=>RenameItem(BuffClosure.SlotName(host,slotId,host.Allowed.IndexOf(slotId)),label=>(host.SlotLabels??=new())[slotId]=label));
      Item("上移修正",()=>s.Edit(()=>ModifierNodes.Move(host,slotId,-1)));
      Item("下移修正",()=>s.Edit(()=>ModifierNodes.Move(host,slotId,1)));
      Item("移除修正",()=>RemoveModSlot(host,slotId));
    }else if(host.Type is "createBuff" or "buffEnd"&&BuffClosure.Slots(host).Contains(tag.PortId)){
      var body=host.Type=="createBuff"?host.Formula:s.Doc;
      if(host.Type=="createBuff")Item("公开此效果给其他修改器",()=>ExposeSlot(host,tag.PortId));
      Item("重命名效果",()=>RenameItem(BuffClosure.SlotName(host,tag.PortId,BuffClosure.Slots(host).ToList().IndexOf(tag.PortId)),
        name=>BuffClosure.NameSlot(body,tag.PortId,name)));
      Item("上移效果",()=>s.Edit(()=>SocketInterfaces.MoveEffect(body,tag.PortId,-1)));
      Item("下移效果",()=>s.Edit(()=>SocketInterfaces.MoveEffect(body,tag.PortId,1)));
      Item("移除效果",()=>DeleteEffect(host,tag.PortId));
    }else if(host.Type=="createBuff"&&tag.PortId.StartsWith("arg.")){
      var entry=host.Formula.Nodes.First(n=>n.Id==tag.PortId[4..]);
      Item("重命名捕获参数",()=>RenameItem(entry.Name,x=>entry.Name=x));
      Item("移除捕获参数",()=>DeleteArgument(host.Formula,entry,host));
    }
    Item("查询此项    F1",()=>ShowGuideAt(host,tag));
    Item("观察端口",()=>TracePort(tag,"观察"));
    Item("定位执行记录",()=>TracePort(tag,"定位"));
    Item("查看节点属性",()=>{selected.Clear();selected.Add(host.Id);Paint();SyncTree();RefreshProps();});
    return menu;
  }
  void AddSocketMenu(PortTag tag){
    var menu=MenuForPort(tag);
    if(menu!=null)menu.IsOpen=true;
  }
  void RenameItem(string current,Action<string> setter){
    var dialog=Dialog(Window.GetWindow(this)??w,"重命名",348,148);
    var value=Box(current);value.MinWidth=230;
    void Apply(){if(!string.IsNullOrWhiteSpace(value.Text)){s.Edit(()=>setter(value.Text.Trim()));dialog.Close();}}
    dialog.Content=Block(Col(value,Wrap(Btn("确定",Apply,true),Btn("取消",dialog.Close))),PanelBg,12);
    dialog.ContentRendered+=(_,_)=>{value.Focus();value.SelectAll();};
    dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter)Apply();if(e.Key==Key.Escape)dialog.Close();};
    dialog.ShowDialog();
  }
  void DeleteArgument(BlueprintDoc doc,BlueprintNode arg,BlueprintNode outer=null){
    if(rules!=null&&arg.Id==RuleGraph.Main){Tell("主结果必须保留，可以断开或替换来源。",Gold);return;}
    s.Edit(()=>{
      if(arg.Type=="output")FormulaOps.PinResults(doc);
      doc.Nodes.Remove(arg);
      doc.Links.RemoveAll(l=>l.From.Node==arg.Id||l.To.Node==arg.Id);
      if(outer!=null)s.Doc.Links.RemoveAll(l=>l.To.Node==outer.Id&&l.To.Port=="arg."+arg.Id);
    });
  }
  void DeleteEffect(BlueprintNode host,string id){
    if(!BuffClosure.Slots(host).Contains(id))return;
    s.Edit(()=>{
      bool outer=host.Type=="createBuff";
      BuffClosure.Remove(outer?host.Formula:s.Doc,id);
      if(outer)s.Doc.Links.RemoveAll(l=>l.To.Node==host.Id&&l.To.Port==id);
    });
  }
  void InterfaceRow(string label,Action<string> rename,Action prev,Action next,Action remove,StackPanel panel=null){
    var field=Box(label);
    field.MinWidth=48;field.FontSize=12;field.ToolTip="接口名称。改名不会改变编号或已有连线。";
    field.LostKeyboardFocus+=(_,_)=>{
      string v=field.Text.Trim();
      if(v.Length>0&&v!=label&&field.IsLoaded&&!suppress)s.Edit(()=>rename(v));else field.Text=label;
    };
    field.PreviewKeyDown+=(_,e)=>{
      if(e.Key==Key.Enter||e.Key==Key.Escape){
        if(e.Key==Key.Escape)field.Text=label;
        viewport.Focus();e.Handled=true;
      }
    };
    var actions=Row();
    foreach(var (glyph,callback,tip) in new[]{("↑",prev,"上移"),("↓",next,"下移"),("×",remove,"移除接口和相连的线")}){
      var btn=Btn(glyph,()=>callback?.Invoke(),false,tip);
      btn.IsEnabled=callback!=null;btn.Width=23;btn.Padding=M(1,2);
      actions.Children.Add(btn);
    }
    (panel??props).Children.Add(Docked(field,right:actions));
  }
  void EffectRows(BlueprintNode owner){
    var doc=owner.Type=="createBuff"?owner.Formula:s.Doc;
    var slots=BuffClosure.Slots(owner).ToArray();
    props.Children.Add(T($"效果接口  ·  {slots.Length} / 16",Blue,12,true));
    for(int i=0;i<slots.Length;i++){
      string id=slots[i];
      InterfaceRow(BuffClosure.SlotName(owner,id,i),label=>BuffClosure.NameSlot(doc,id,label),
        i>0?()=>s.Edit(()=>SocketInterfaces.MoveEffect(doc,id,-1)):null,
        i+1<slots.Length?()=>s.Edit(()=>SocketInterfaces.MoveEffect(doc,id,1)):null,
        ()=>DeleteEffect(owner,id));
      if(owner.Type=="createBuff"){
        var effect=PublicEffects.Describe(s.Doc,owner,id);
        props.Children.Add(Docked(T(effect.Property,Dim,11),right:Btn("公开此效果",()=>ExposeSlot(owner,id),false,id)));
      }
      props.Children.Add(T("槽位编号  "+id,Dim,11));
    }
    props.Children.Add(Para("槽位按编号匹配。排序或改名只改变显示，first 等编号保持不变。",Dim));
    if(slots.Length<16)props.Children.Add(Btn("＋ 添加效果",()=>NewSocket(new(owner.Id,SocketInterfaces.More,true),PortType.ModDefinition)));
    props.Children.Add(Para(owner.Type=="createBuff"?"将「构造修正」拖到空心圆，自动添加效果与内部数值接口。拖入数值则在创建时捕获。":"将数值拖到空心圆创建输出。应用后，请在外层连接同一行的效果记录。"));
  }
  void ArgumentRows(BlueprintNode panel,StackPanel props=null){
    props??=this.props;
    bool outer=panel.Type=="createBuff";
    var doc=outer?panel.Formula:s.Doc;
    bool input=panel.Type!=SocketInterfaces.Outputs;
    var entries=outer?doc.Nodes.Where(x=>x.Type=="capture").ToList():panel.Arguments;
    if(panel.Type is "createBuff" or "buffContext")
      props.Children.Add(T("捕获参数  ·  "+entries.Count,Blue,12,true));
    for(int i=0;i<entries.Count;i++){
      var entry=entries[i];
      if(ClockNodes.Boundary(entry.Type)){
        var type=ClockNodes.ChannelType(entry.Type);
        props.Children.Add(T((i+1)+"   "+Blueprint.PortLabel(type),ColorOf(type),11,true));
        InterfaceRow(entry.Name,name=>entry.Name=name,
          i>0&&ClockNodes.Boundary(entries[i-1].Type)?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,-1)):null,
          i+1<entries.Count&&ClockNodes.Boundary(entries[i+1].Type)?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,1)):null,
          ()=>DeleteArgument(doc,entry,null),props);
        if(entry.Type=="skillSetIn"){
          string[] choices=["",..SharedNodes.Sets.Keys.Where(k=>k!="member")];
          var fallback=Pick(choices.Select(k=>k==""?"必须连接":SharedNodes.Sets[k]),Math.Max(0,Array.IndexOf(choices,entry.DefaultSet)),
            index=>s.Edit(()=>entry.DefaultSet=index>0?choices[index]:null),152);
          fallback.ToolTip="只在组调用没有接线时读取默认集合。传入空集合时保留为空。";
          props.Children.Add(Labelled("未接线时",fallback,78));
        }
        continue;
      }
      if(MenuCatalog.Find(entry.MenuId) is {} spec){
        props.Children.Add(T((i+1)+"   菜单 · "+spec.Name,ColorOf(PortType.Menu),11,true));
        InterfaceRow(entry.Name,name=>entry.Name=name,
          i>0?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,-1)):null,
          i+1<entries.Count?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,1)):null,
          ()=>DeleteArgument(doc,entry,outer?panel:null),props);
        if(entry.Type=="input")props.Children.Add(Labelled("默认值",MenuPicker(panel,spec,entry.Value,k=>entry.Value=k,false,140),66));
        continue;
      }
      var t=FormulaOps.Unit(entry.Unit);
      string info=Blueprint.PortLabel(t);
      if(!input&&s.Result.Lookup[entry.Id] is double num)info+="   ·   "+Blueprint.Fmt(num);
      if(input&&rules?.InputIsBound(entry.Id)==true)info+=" · "+(rules.At(entry.Id) is {} valueAt?FormulaNames.Show(valueAt.D(),entry.Unit):"外部输入");
      string[] units=rules!=null?FormulaNames.Units.Keys.ToArray():["number","percent","integer","boolean"];
      var choose=Pick(units.Select(u=>Blueprint.PortLabel(FormulaOps.Unit(u))),Array.IndexOf(units,entry.Unit),index=>{
        if(index<0||entry.Unit==units[index])return;
        s.Edit(()=>entry.Unit=units[index]);
        Tell("已更改类型。保留原有值和连线，不兼容项会在问题列表中标出。",Dim);
      },98);
      choose.ToolTip="设置接口类型。改名和调整类型均保留接口编号。";
      props.Children.Add(Docked(T((i+1)+"   "+info,ColorOf(t),11,true),right:choose));
      InterfaceRow(entry.Name,name=>entry.Name=name,
        i>0?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,-1)):null,
        i+1<entries.Count?()=>s.Edit(()=>SocketInterfaces.Reorder(doc,entry,1)):null,
        rules!=null&&entry.Id==RuleGraph.Main?null:()=>DeleteArgument(doc,entry,outer?panel:null),props);
      if(entry.Type=="input"){
        var box=new NumericField(Blueprint.Fmt(entry.Value),t==PortType.Boolean?0:-1e9,t==PortType.Boolean?1:1e9,
          t is PortType.Boolean or PortType.Integer,v=>{
            if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&x!=entry.Value)s.Edit(()=>entry.Value=x,false);
          },116);
        props.Children.Add(Labelled(entry.Unit=="percent"?"默认值 %":"默认值",box,66));
      }else if(rules!=null){
        var src=s.Doc.Links.FirstOrDefault(l=>l.To.Node==entry.Id)?.From;
        string title=src==null?"尚未连接":s.Doc.Nodes.FirstOrDefault(n=>n.Id==src.Node)?.Name??"来源失效";
        var value=src==null?null:rules.At(RuleGraph.Wire(src));
        props.Children.Add(Para((entry.Id==RuleGraph.Main?"主结果":"附加输出")+" ← "+title+
          (value==null?"":"  "+FormulaNames.Show(value.D(),entry.Unit)),src==null?Gold:Dim));
      }
    }
    if(!outer)props.Children.Add(Btn("＋ 添加接口",()=>AddSocketMenu(new(panel.Id,SocketInterfaces.More,!input))));
  }
  void PanelProps(BlueprintNode panel){
    props.Children.Add(T(panel.Name,Blue,14,true));
    if(SocketInterfaces.ExportPanel(panel))ExportRows(panel);
    else {
    props.Children.Add(Para(panel.Type==SocketInterfaces.Inputs?"从输入端反向拖至空心圆，创建同类型的组输入。也可以从圆点开始拖线。":"把计算结果拖入空心圆，外层节点将出现同类型的输出。拖动已有连线可改接。"));
    ArgumentRows(panel);
    }
    if(!s.Fragment)props.Children.Add(Btn("分开显示接口节点",()=>{
      bool input=panel.Type==SocketInterfaces.Inputs;
      s.Edit(()=>{
        if(input)s.Doc.Panels.Input=null;else s.Doc.Panels.Output=null;
        if(s.Doc.Panels.Input==null&&s.Doc.Panels.Output==null)s.Doc.Panels=null;
      },layoutOnly:true);
      Fit();
    },false,"还原普通输入或输出节点，保留所有接口和连线。"));
  }
  void EditInside(BlueprintNode n){
    if(rules!=null){rules.Enter(n);return;}
    switch(n?.Type){
      case "createBuff":OpenClosure(n,inline:true);break;
      case "formulaGroup":OpenFormula(n,true);break;
      case "skillGroup":OpenTimelineGroup(n.Key,true);break;
    }
  }
  static void ApplyInner(BlueprintDoc doc,BlueprintNode node,BlueprintDoc inner){
    node.Formula=inner;
    var (ins,outs)=Blueprint.PortMap(node);
    doc.Links.RemoveAll(l=>l.To.Node==node.Id&&!ins.ContainsKey(l.To.Port)||
      l.From.Node==node.Id&&!outs.ContainsKey(l.From.Port));
    if(node.Type=="formulaGroup"){
      var valid=FormulaOps.Parameters(node).Select(p=>p.Id).ToHashSet();
      foreach(var key in node.Overrides.Keys.Where(k=>!valid.Contains(k)).ToArray())node.Overrides.Remove(key);
    }
  }
  void OpenFormula(BlueprintNode node,bool inline=false){
    if(node.Formula==null)return;
    var copy=Blueprint.Parse(Blueprint.Serialize(node.Formula));
    SocketInterfaces.Prepare(copy);
    var edit=new BlueprintSession(s.Folder,copy){Fragment=true};edit.Refresh();
    var pane=new BlueprintPane(w,edit){traceCall=node.Id};
    var original=node.Formula;
    ShowFragment(pane,"公式组  /  "+node.Name,"应用并返回   Tab",inline,()=>FormulaOps.Problem(edit.Doc),
      ()=>ApplyInner(s.Doc,node,edit.Doc),()=>s.Doc.Nodes.Contains(node)&&node.Formula==original);
  }
}
