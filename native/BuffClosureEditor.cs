namespace Rotation;

sealed partial class BlueprintPane {
  void ClosureProps(BlueprintNode n){
    if(ModifierNodes.Handles(n.Type)){BindingProps(n);return;}
    if(n.Type=="constructMod"){ModifierProps(n);return;}
    if(n.Type=="ruleEffect"){OfferProps(n);return;}
    if(n.Type=="curve"){
      var box=Box(string.Join(", ",n.Table.Select(Blueprint.Fmt)));
      box.LostKeyboardFocus+=(_,_)=>{
        var fields=box.Text.Split([',','，'],StringSplitOptions.TrimEntries);
        var values=fields.Select(x=>double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)?v:double.NaN).ToList();
        if(values.Count is <2 or >64||values.Any(x=>!double.IsFinite(x))){
          box.Text=string.Join(", ",n.Table.Select(Blueprint.Fmt));Tell("请输入 2 到 64 个数值，用逗号分隔。",Gold);return;
        }
        if(!values.SequenceEqual(n.Table))s.Edit(()=>n.Table=values);
      };
      props.Children.Add(box);
      props.Children.Add(Para("从 0 到 1 等间距取点并线性插值。范围外保持端点。例 0, 1, 0 先上升再下降。"));
    }else if(n.Type=="capture"){
      props.Children.Add(Para("应用后，在外层创建节点的同名输入连接数值。每个实例创建时记录一次。",Green));
    }else if(n.Type=="createBuff"){
      var key=Box(n.Key);
      key.LostKeyboardFocus+=(_,_)=>{if(n.Key!=key.Text&&s.Doc.Nodes.Contains(n))s.Edit(()=>n.Key=key.Text.Trim());};
      props.Children.Add(Labelled("Key 名称",key,72));
      props.Children.Add(T("状态编号 · "+n.Id,Dim,12));
      if(!BuffClosure.Slots(n).Any())props.Children.Add(Para("零槽印记。可以施加、查询、刷新、驱散，不改变属性。",Green));
      props.Children.Add(Btn("展开数值闭包",()=>OpenClosure(n),true));
      ParameterRows(n);
      var exclusive=Box(n.Exclusive??"");
      exclusive.LostKeyboardFocus+=(_,_)=>{
        var next=string.IsNullOrWhiteSpace(exclusive.Text)?null:exclusive.Text;
        if(next!=n.Exclusive&&s.Doc.Nodes.Contains(n))s.Edit(()=>n.Exclusive=next);
      };
      props.Children.Add(Labelled("覆盖组",exclusive,72));
      props.Children.Add(Para("覆盖组留空时按本节点管理。填写后同组互相替换，可作为状态键。随触发层移除时，各层独立覆盖，清层后移除对应实例。"));
      var unique=Box(n.UniqueStatus??"");
      unique.LostKeyboardFocus+=(_,_)=>{
        var next=string.IsNullOrWhiteSpace(unique.Text)?null:unique.Text.Trim();
        if(next!=n.UniqueStatus&&s.Doc.Nodes.Contains(n))s.Edit(()=>n.UniqueStatus=next);
      };
      props.Children.Add(Labelled("同名占用",unique,72));
      props.Children.Add(Para("同名占用留空时不检查。默认保留接收者已有的同名效果。双方都开启「同名替换」时，后一次会移除旧实例并重新计时。双方开启「同名仅续时」时，保留第一次的数值和来源，从当前帧按新时长重计。仅续时未创建新实例，走失败口。两种模式互斥，按接收者分别判断。"));
      props.Children.Add(Para("持续 0 帧表示永久。变化时长 0 沿用初始持续帧。新增时刷新已有层只更新到期帧，各层保留创建时刻、存储值和次数。满额时仅刷新或忽略均走失败口。"));
      props.Children.Add(Para("受命中停顿影响时，开启「对齐角色帧末」可让同一帧切人前后的计时一致。开启「包含到期帧」会自动对齐，并在到期帧保留效果。"));
      if(n.Formula==null)return;
      EffectRows(n);
      ArgumentRows(n);
    }else if(n.Type=="buffContext"){
      ArgumentRows(n);
    }else if(n.Type=="buffEnd"){
      EffectRows(n);
    }else if(n.Type=="buffQuery"){
      ParameterRows(n);
      props.Children.Add(Para("每次查询重新选择。要在延迟后访问原实例，使用创建节点的「本次实例」。"));
    }else if(n.Type is "readBuff" or "writeBuff"){
      var def=BuffClosure.Declaration(s.Doc,n);
      if(def==null){props.Children.Add(Para("先连接创建或查询节点的实例引用。",Gold));return;}
      var slots=BuffClosure.Slots(def).ToList();
      props.Children.Add(T(def.Key+" · "+def.Id,Dim,12));
      props.Children.Add(Labelled("效果",Pick(slots.Select(x=>PublicEffects.Describe(s.Doc,def,x).Title).Prepend("未绑定"),
        slots.IndexOf(n.Key)+1,i=>s.Edit(()=>n.Key=i>0?slots[i-1]:"")),52));
      props.Children.Add(Para(n.Type=="readBuff"?"读取前用「有效」判断实例是否存在。按次槽可读剩余、可用和上次扣次。可用不含已经预留的次数。":"只写入存储值，初始值、时钟和变化公式保持不变。"));
    }else if(n.Type is "refreshBuff" or "extendBuff"){
      ParameterRows(n);
    }
  }

  int? closureFrames;
  void OpenClosure(BlueprintNode node,string focus=null,bool inline=false){
    if(node.Formula==null)return;
    var edit=new BlueprintSession(s.Folder,Blueprint.Parse(Blueprint.Serialize(node.Formula))){Fragment=true};
    var pane=new BlueprintPane(w,edit){closureFrames=node.Duration,traceCall=node.Id};
    pane.Paint();
    var original=node.Formula;
    string ValidateBody(){
      var issue=BuffClosure.CheckBody(edit.Doc,node).FirstOrDefault(x=>x.Level==IssueLevel.Error);
      if(issue?.NodeId!=null)pane.SelectNode(issue.NodeId);
      return issue?.Message;
    }
    ShowFragment(pane,"创建 Buff  /  "+node.Key,"应用并折叠",inline,ValidateBody,
      ()=>ApplyInner(s.Doc,node,edit.Doc),()=>s.Doc.Nodes.Contains(node)&&node.Formula==original,focus);
  }

  Window NestedWindow(string title)=>new(){Owner=Window.GetWindow(this),Title=title,
    Width=Math.Min(1400,SystemParameters.WorkArea.Width),Height=Math.Min(870,SystemParameters.WorkArea.Height),
    WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B(Back)};

  void ModifierSidebar(){
    var doc=s.Doc;
    var list=doc.Gear?.Modifiers??new Arr();
    void Mutate(Action<Arr> change)=>s.Edit(()=>{
      doc.Gear??=new GearDefinition{Curve=doc.Name=="模板 · 秘星典谕"?"starsealededict":""};
      change(doc.Gear.Modifiers);
    });
    void Open(int index){
      var old=index<0?null:list[index];
      var pkg=old==null?null:w.GearMods.Find(old["id"].Str());
      if(old!=null&&(pkg==null||pkg.Gear.Revision!=old["revision"].I())){
        Tell("原版本仅保留方案快照。请先在注册窗口更新节点组，或打开库中对应版本。",Gold);return;
      }
      var draft=pkg==null?ClosureExamples.Decay():Blueprint.Parse(Blueprint.Serialize(pkg.Graph));
      if(pkg==null){draft.Name="暴击伤害 · 独立衰减";draft.Kind="modifier";}
      SocketInterfaces.Prepare(draft);
      var edit=new BlueprintSession(s.Folder,draft){Fragment=true};
      var pane=new BlueprintPane(w,edit);
      var dialog=NestedWindow("修改器 · 编辑并注册独立副本");
      var error=T("",Gold,12);
      void Apply(){
        if(!pane.ApplyChildren())return;
        try{
          var added=w.GearMods.Register(edit.Doc,edit.Doc.Gear?.Clone()??new GearDefinition(),edit.Doc.Name,"modifier",true);
          var snapshot=old==null?GearDefinition.Instance(added.Snapshot):GearDefinition.Upgrade(old,added.Snapshot);
          if(old!=null){
            snapshot["enabled"]=old["enabled"].Copy();
            foreach(var input in snapshot["inputs"].AsArray()){
              var previous=old["inputs"].AsArray().FirstOrDefault(x=>x["id"].Str()==input["id"].Str()&&x["unit"].Str()==input["unit"].Str());
              if(previous!=null&&previous["value"].D()!=previous["default"].D())input["value"]=previous["value"].Copy();
            }
          }
          Mutate(a=>{if(index<0)a.Add(snapshot);else a[index]=snapshot;});
          dialog.Close();
        }catch(Exception ex){error.Text=ex.Message;}
      }
      dialog.Content=Docked(pane,bottom:Wrap(Btn(index<0?"注册并添加":"注册副本并替换此项",Apply,true),Btn("取消",dialog.Close),error));
      dialog.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
      dialog.ShowDialog();
    }
    props.Children.Add(T("修改器 · "+list.Count,Blue,13,true));
    props.Children.Add(Wrap(Btn("新建",()=>Open(-1)),Btn("添加已有节点组",()=>{
      var items=w.GearMods.Items.Where(x=>x.Enabled&&x.Graph.Kind=="modifier").ToList();
      if(items.Count==0){Tell("库中没有已启用的节点组，请点「新建」。",Gold);return;}
      var dialog=NestedWindow("添加已有节点组");dialog.Width=440;dialog.Height=410;
      var choices=Col();
      foreach(var item in items)choices.Children.Add(Btn(item.Graph.Name+" · v"+item.Gear.Revision,()=>{
        Mutate(a=>a.Add(GearDefinition.Instance(item.Snapshot)));dialog.Close();
      }));
      dialog.Content=Scroll(choices);dialog.ShowDialog();
    })));
    props.Children.Add(Para("修改武器或套装草稿，注册后生效。仅调本方案请用「角色配置 → 装备效果」。"));
    for(int k=0;k<list.Count;k++){
      int i=k;var m=list[i];
      var bar=Wrap(Check("启用",m["enabled"].Yes(),v=>Mutate(a=>a[i]["enabled"]=v)),
        Btn("复制",()=>Mutate(a=>a.Insert(i+1,GearDefinition.Instance(m)))),Btn("移除",()=>Mutate(a=>a.RemoveAt(i))));
      if(m["inputs"] is Arr {Count:>0} inputs)bar.Children.Add(Btn("参数",()=>{
        var fields=inputs.Copy().AsArray();
        var panel=NestedWindow("修改器参数 · "+m["name"]);panel.Width=520;panel.Height=420;
        panel.Content=Docked(Scroll(Block(MainWin.InputFields(fields),PanelBg,12)),bottom:Wrap(
          Btn("应用到此项",()=>{Mutate(a=>a[i]["inputs"]=fields);panel.Close();},true),Btn("取消",panel.Close)));
        panel.ShowDialog();
      }));
      if(i>0)bar.Children.Add(Btn("↑",()=>Mutate(a=>{a.RemoveAt(i);a.Insert(i-1,m);})));
      props.Children.Add(Btn($"{i+1} · {m["name"]}  v{m["revision"]}",()=>Open(i),false,"编辑节点组副本"));
      var alias=Box(m["mount"].Str());
      alias.LostKeyboardFocus+=(_,_)=>{
        string v=alias.Text.Trim();
        if(v!=m["mount"].Str())Mutate(a=>a[i]["mount"]=v);
      };
      props.Children.Add(Labelled("挂载编号",alias,72));
      props.Children.Add(bar);
      var group=w.GearMods.Find(m["id"].Str());
      if(group?.Gear.Revision==m["revision"].I()){
        var names=group.Graph.Nodes.Where(n=>n.Type=="createBuff").Select(n=>n.Key);
        if(names.Any())props.Children.Add(Para("Key · "+string.Join(" / ",names),Dim));
      }
    }
  }
}
