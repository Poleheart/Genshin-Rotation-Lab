namespace Rotation;

sealed partial class BlueprintPane {
  static PublicSocket copiedPort;

  void ShowEffectUnit(BlueprintNode n){
    if(PublicEffects.UnitOf(n.BuffKind,n.Stat)!="percent"){
      props.Children.Add(Para("将数值接到左侧，再把效果连到创建 Buff。",Green));return;
    }
    var value=PublicEffects.Input(s.Doc,n,"value");
    props.Children.Add(Para("百分比加成按比例计算。「百分比 5」与「数值 0.05」都表示 5%。",Dim));
    if(value?.Type is not ("constant" or "input"))return;
    double pct=value.Unit=="percent"?value.Value:value.Value*100;
    props.Children.Add(Para("输入折合 "+Blueprint.Fmt(pct)+"%  ·  后续仍按闭包计算",Math.Abs(pct)>100?Gold:Green));
    if(value.Unit=="number"&&Math.Abs(pct)>100)props.Children.Add(Btn("定位数值输入",()=>SelectNode(value.Id)));
  }

  void ExposeSlot(BlueprintNode creator,string id){
    if(s.Fragment){Tell("请在外层行为图创建和公开 Buff，节点组内可使用构造效果。",Gold);return;}
    if(!s.Doc.Nodes.Contains(creator)||!BuffClosure.Slots(creator).Contains(id))return;
    var effect=PublicEffects.Describe(s.Doc,creator,id);
    if(effect.Kind==""){Tell("请先连接要公开的效果记录。",Gold);return;}
    var siblings=s.Doc.Nodes.Where(n=>n.Type=="exposeBuff"&&n.Binding!=null&&PublicEffects.Input(s.Doc,n,"target")==creator).ToList();
    string root=effect.Stat switch{"atk%"=>"atkBonus","em"=>"mastery","atk"=>"flatAtk",_=>"effect"};
    string name=root;
    for(int i=2;s.Doc.Nodes.Any(n=>n.Type=="exposeBuff"&&n.Binding?.Name==name);i++)name=root+i;
    var b=new GroupBinding{Name=name,Slot=id,Unit=effect.Unit,Host=siblings.FirstOrDefault()?.Binding.Host??""};
    double x=creator.X+Blueprint.NodeWidth(creator)+110,y=creator.Y;
    while(s.Doc.Nodes.Any(n=>Math.Abs(n.X-x)<225&&n.Y<y+104&&n.Y+Blueprint.NodeHeight(n)+24>y))y+=115;
    var port=new BlueprintNode{Type="exposeBuff",Id=Blueprint.NewNodeId(),Name=effect.Property,Binding=b,X=x,Y=y};
    s.Edit(()=>{s.Doc.Nodes.Add(port);BuffClosure.Link(s.Doc,creator.Id,"key",port.Id,"target");});
    selectedExport=port.Id;
    SelectNode(CanvasId(port.Id));
    Tell("已公开 "+effect.Title+" · "+name+"，默认只读。请核对授权挂载编号。");
  }
  IEnumerable<PublicSocket> AvailablePorts(bool drafts){
    foreach(var x in w.MountedPublicPorts())yield return x;
    if(s.Doc.Gear?.Modifiers!=null)
      foreach(var x in PublicEffects.Mounted(s.Doc.Gear.Modifiers,"当前装备"))yield return x;
    if(copiedPort!=null)yield return copiedPort;
    foreach(var package in w.GearMods.Items.Where(t=>t.Enabled)){
      var doc=package.Graph;
      foreach(var n in doc.Nodes)
        if(PublicEffects.Export(doc,n,"注册库 · "+doc.Name+" v"+package.Gear.Revision,
             doc.Kind is "weapon" or "set"?"gear."+package.Gear.Id:"") is {} x)yield return x;
    }
    if(!drafts||!Directory.Exists(s.Folder))yield break;
    foreach(var file in Directory.GetFiles(s.Folder,"*.json").OrderByDescending(File.GetLastWriteTimeUtc)){
      BlueprintDoc doc;
      try{
        var raw=File.ReadAllText(file);
        if(!raw.Contains("exposeBuff",StringComparison.Ordinal))continue;
        doc=Blueprint.Parse(raw);
      }catch(Exception){continue;}
      if(doc.Id==s.Doc.Id)continue;
      foreach(var n in doc.Nodes)if(PublicEffects.Export(doc,n,"草稿 · "+doc.Name) is {} x)yield return x;
    }
  }
  void PickPublicPort(BlueprintNode n){
    var menu=new ContextMenu{PlacementTarget=props,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
    foreach(var x in AvailablePorts(true).Distinct()){
      var item=new MenuItem{Header=x.Source+"  /  "+(string.IsNullOrEmpty(x.Mount)?"":x.Mount+" · ")+x.Summary,
        IsEnabled=n.Type!="sharedWrite"||x.Write,
        ToolTip=$"授权给 {x.Client}   ·   {x.Effect.Slot}   ·   v{x.Version}   ·   {Blueprint.UnitLabel(x.Unit)}"};
      item.Click+=(_,_)=>BindTo(n,x);
      menu.Items.Add(item);
    }
    if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header="未找到授权，先在创建 Buff 的效果插口右键公开。",IsEnabled=false});
    menu.IsOpen=true;
  }
  void BindTo(BlueprintNode n,PublicSocket port){
    if(n.Type=="sharedWrite"&&!port.Write){Tell("此端口仅允许读取。",Gold);return;}
    s.Edit(()=>port.Apply(n));
    Tell("已绑定 "+port.Summary+(string.IsNullOrEmpty(port.Mount)?"。请核对提供者挂载编号。":"。"));
  }
  void PublicEffectProps(BlueprintNode n){
    var b=n.Binding??=new();
    void Text(string name,string value,Action<string> set){
      var box=Box(value??"");box.LostKeyboardFocus+=(_,_)=>{
        string next=box.Text.Trim();if(next!=value&&box.IsLoaded&&!suppress&&s.Doc.Nodes.Contains(n))s.Edit(()=>set(next));
      };
      props.Children.Add(Labelled(name,box,78));
    }
    void Choice(string caption,string[] labels,int index,Action<int> set)=>
      props.Children.Add(Labelled(caption,Pick(labels,index,i=>{if(i>=0&&i!=index)s.Edit(()=>set(i));}),78));
    bool export=n.Type=="exposeBuff";
    if(export){
      props.Children.Add(Btn("从当前配装选择授权对象…",()=>{
        var menu=new ContextMenu{PlacementTarget=props,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        foreach(var h in w.CurrentBehaviorHosts()){
          var row=new MenuItem{Header=h.Source+"  /  "+h.Mount,IsChecked=b.Host==h.Mount};
          row.Click+=(_,_)=>s.Edit(()=>b.Host=h.Mount);
          menu.Items.Add(row);
        }
        if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header="当前配装没有可授权的蓝图。可手动输入挂载编号。",IsEnabled=false});
        menu.IsOpen=true;
      },true));
    }else{
      props.Children.Add(Btn("从公开端口选择…",()=>PickPublicPort(n),true));
      if(copiedPort is {} copy&&(n.Type=="sharedRead"||copy.Write))
        props.Children.Add(Btn("使用刚复制的端口  ·  "+copy.Name,()=>BindTo(n,copy),false,copy.Summary));
    }
    Text(export?"授权给":"目标挂载",b.Host,x=>b.Host=x);
    Text("公开端口",b.Name,x=>b.Name=x);
    if(export&&PublicEffects.Input(s.Doc,n,"target") is {Type:"createBuff"} creator){
      var slots=BuffClosure.Slots(creator).Select(id=>PublicEffects.Describe(s.Doc,creator,id)).ToList();
      var which=slots.FindIndex(x=>x.Slot==b.Slot);
      Choice("公开效果",["选择效果…",..slots.Select(x=>x.Title+"  /  "+x.Slot)],which+1,i=>{
        if(i==0)return;
        if(b.Slot!=slots[i-1].Slot)b.Write=false;
        b.Slot=slots[i-1].Slot;b.Unit=slots[i-1].Unit;
      });
      props.Children.Add(Para((which>=0?slots[which].Title+"  ·  "+b.Slot:b.Slot==""?"请选择要公开的效果":"槽位已失效  ·  "+b.Slot),which>=0?Green:Gold));
      props.Children.Add(Para("按槽位编号绑定，换序不影响引用。改选效果后默认为只读。",Dim));
      if(which>=0&&slots[which].Unit!=b.Unit)props.Children.Add(Para("此效果通常使用"+Blueprint.UnitLabel(slots[which].Unit)+"。接口单位不会自动缩放输入。",Gold));
    }else{
      Text("槽位编号",b.Slot,x=>b.Slot=x);
      props.Children.Add(Para("与提供方编号完全一致。first 是模板给原始效果的编号，排序不会改动它。",Dim));
      if(export)props.Children.Add(Para("连接创建 Buff 的 Key 后可按名称选择效果。",Gold));
      else{
        var match=AvailablePorts(false).FirstOrDefault(x=>x.Matches(b));
        if(match!=null)props.Children.Add(Para(match.Summary+"\n授权给 "+match.Client,Green));
      }
    }
    props.Children.Add(Labelled("接口版本",new NumericField(b.Version.ToString(),1,99999,true,v=>{
      if(int.TryParse(v,out int version))s.Edit(()=>b.Version=version,false);
    },108),78));
    var units=PublicEffects.Units.Keys.ToArray();
    Choice("单位",PublicEffects.Units.Values.ToArray(),Array.IndexOf(units,b.Unit),i=>b.Unit=units[i]);
    if(!export){
      var kinds=PublicEffects.Picks.Keys.ToArray();
      Choice("选择实例",PublicEffects.Picks.Values.ToArray(),Array.IndexOf(kinds,b.Pick??"latest"),i=>b.Pick=i==0?null:kinds[i]);
      if(b.Pick=="index"){
        if(PublicEffects.Input(s.Doc,n,"index") is {} upstream)
          props.Children.Add(Para("实例序号由「"+upstream.Name+"」输入。",Blue));
        else props.Children.Add(Labelled("实例序号",new NumericField(n.Num.ToString(),0,63,true,v=>{
          if(int.TryParse(v,out int ordinal))s.Edit(()=>n.Num=ordinal,false);
        },108),78));
        props.Children.Add(Para("按仍在生效的实例从早到晚排序，从 0 开始。接线优先。序号越界不会改写其他层。",Dim));
      }
    }
    if(b.Unit=="percent")props.Children.Add(Para("5% 对应存储值 0.05。单位用于核对端口，原值不会再除以 100。",Dim));
    if(export){
      props.Children.Add(Check("允许写入存储值",b.Write,x=>s.Edit(()=>b.Write=x)));
      props.Children.Add(Btn("复制公开端口",()=>{
        if(PublicEffects.Export(s.Doc,n,"已复制 · "+s.Doc.Name) is not {} port){Tell("请先连接 Key 并选择效果。",Gold);return;}
        copiedPort=port;Tell("已复制 "+port.Summary+"，可到其他修改器的读取或写入节点使用。");
      }));
    }else if(n.Type=="sharedRead"){
      var keys=PublicEffects.Fields.Keys.ToArray();
      Choice("读取",PublicEffects.Fields.Values.ToArray(),Array.IndexOf(keys,n.Text),i=>n.Text=keys[i]);
      Choice("判断属性",Blueprint.Stats.Select(StatName).ToArray(),Array.IndexOf(Blueprint.Stats,n.Stat),i=>n.Stat=Blueprint.Stats[i]);
      props.Children.Add(Para("「是"+StatName(n.Stat)+"」输出布尔值，可连到分支。「属性编号」可比较两个效果，0 表示无属性。",Dim));
      props.Children.Add(Para("效果类型　1 面板　2 命中　3 反应　4 直伤　5 受治疗。旧图没有步骤或作用侧时，对应编号为 0。",Dim));
      props.Children.Add(Para("最终值是闭包的结果。读取当前值前先检查「可求值」。各层合计只累加授权槽中仍有效的同单位修正。",Dim));
    }
    props.Children.Add(Para("当前配装可选角色动作、武器、套装和修改器。例如 skill.skill 是元素战技。仅访问同一持有者授权的实例。",Dim));
  }
}
