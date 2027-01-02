namespace Rotation;

// A label is a help target, not a connector for mouse hit testing.
sealed record PortHelp(PortTag Socket);
static partial class Handbook {
  internal static T Ancestor<T>(DependencyObject item) where T:class{
    for(var node=item;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
      if(node is T target)return target;
    return null;
  }
  internal static GuideFocus ForAction(string id,string action,string label,List<ActionArgument> current=null){
    if(action is "wait" or "returnpos")return new("action/"+action,Title:label);
    string key="params/"+id+"/"+action;
    if(current==null)return new(key,Title:label);
    // Only in-memory. No values from the user's parameter text field.
    var detail=new GuidePage(key,"当前动作的可用参数","动作参数",
      current.Count>0?"参数由此时的角色、命之座和技能图决定。使用英文逗号分隔多项。":"当前动作没有声明可选参数，可留空。",Origin:"当前方案  /  只读提示"){Related=["action/"+action,"faq/loop"]};
    foreach(var arg in current)detail.Add(arg.Key,arg.Help+"\n示例  "+arg.Sample+"　"+Limits(arg),arg.Key,"参数");
    return new(key,Title:label,Live:detail);
  }
  internal static GuideFocus GoalGuide(string kind)=>new("faq/optimize",kind is "frame" or "hit" or "stat"?kind:"","圣遗物优化  /  目标与约束");
  internal static GuideFocus TaggedGuide(DependencyObject item){
    for(var node=item;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
      if(node is FrameworkElement{Tag:GuideFocus reference})return reference;
    return null;
  }
  internal static string AreaGuide(string kind)=>kind switch{
    "动作编辑器" or "添加动作"=>"faq/loop",
    "排轴分析"=>"faq/advice",
    "录像转排轴"=>"doc/排轴分析与录像还原/2",
    "角色工坊"=>"doc/制作角色课程/0",
    "战斗时间轴" or "出伤时间轴" or "逐击伤害" or "目标伤害"=>"faq/hit",
    "逐帧"=>"faq/frame",
    "结果对照" or "伤害构成" or "综合分析" or "能量与等待"=>"doc/排轴与逐帧/0",
    "战斗日志" or "反应记录"=>"faq/bloom",
    "怪物工坊"=>"doc/敌人行动/19",
    "敌人阶段"=>"node/enemyProfile",
    "二维战场"=>"doc/二维战场/0",
    "交互排轴"=>"doc/交互排轴/0",
    "圣遗物优化"=>"doc/圣遗物优化/0",
    "参数反演"=>"doc/参数反演/0",
    "数据曲线"=>"doc/数据曲线/0",
    "模组管理器"=>"doc/模组迁移与发布/0",
    "元素与反应"=>"doc/元素与反应/0",
    "蓝图编辑器" or "逐帧调试"=>"doc/蓝图与调试/0",
    "技能时间轴"=>"node/skillTimeline",
    "战斗规则"=>"rule/port",
    "练度库" or "背包" or "练度与背包" or "练度库与背包"=>"faq/library",
    "使用手册"=>"keys/editor",
    _=>"faq/flow"
  };
}

partial class MainWin {
  static bool EditingGuideValue(DependencyObject focus)=>
    Handbook.Ancestor<TextBoxBase>(focus)!=null||Handbook.Ancestor<NumericField>(focus)!=null||Handbook.Ancestor<ComboBox>(focus)!=null;
  // The lesson has a separate visual tree. Ignore the host plan's dormant
  // areas and any pane hidden by a tab or a nested group.
  static GuideFocus LessonContext(FrameworkElement root,DependencyObject hover,DependencyObject focus){
    if(root?.IsVisible!=true)return null;
    bool Inside(Visual view)=>view!=null&&(root==view||root.IsAncestorOf(view));
    GuideFocus From(DependencyObject at){
      if(at is not Visual item||!Inside(item))return null;
      if(Handbook.Ancestor<BlueprintPane>(item) is {IsVisible:true} graph){
        if(graph.GuideAt(at,overview:false) is {} hit)return hit;
      }
      return Handbook.TaggedGuide(item);
    }
    if(EditingGuideValue(focus)&&From(focus) is {} edited)return edited;
    if(From(hover) is {} pointed)return pointed;
    if(From(focus) is {} selected)return selected;
    var current=LibraryControls<BlueprintPane>(root).FirstOrDefault(p=>p.LessonHelpActive);
    return current?.GuideAt(null);
  }
  GuideFocus ContextGuide(){
    var focus=Keyboard.FocusedElement as DependencyObject;
    var hover=Mouse.DirectlyOver as DependencyObject;
    // A typed but uncommitted field takes precedence over mouse hover.
    var editing=EditingGuideValue(focus);
    var anchor=editing?focus:hover;
    var pages=(maximized??workspace)?.Leaves().ToList()??[];
    var a=(editing?pages.FirstOrDefault(p=>p.Panel?.IsKeyboardFocusWithin==true):null)
      ??pages.FirstOrDefault(p=>p.Panel?.IsMouseOver==true)??pages.FirstOrDefault(p=>p.Panel?.IsKeyboardFocusWithin==true);
    var typed=Handbook.Ancestor<BlueprintPane>(anchor)??a?.Live?.Content as BlueprintPane;
    if(typed==null&&a==null)typed=Handbook.Ancestor<BlueprintPane>(focus);
    if(typed!=null)return typed.GuideAt(anchor);
    if(Handbook.Ancestor<AddPanel>(anchor) is {} panel&&panel.Guide!=null)return panel.Guide();
    if(Handbook.TaggedGuide(anchor) is {} tagged)return tagged;
    if(Handbook.Ancestor<Timeline>(anchor) is {} strip&&strip.IsMouseOver&&ResultGuide(strip.Inspect(Mouse.GetPosition(strip))) is {} onChart)return onChart;
    var row=Handbook.Ancestor<DataGridRow>(anchor)?.Item??Handbook.Ancestor<DataGrid>(anchor)?.SelectedItem;
    if(row is StepRow line)return StepGuide(line);
    if(ResultGuide(row) is {} value)return value;
    if(a?.Live?.Content is AddPanel input&&input.Guide!=null)return input.Guide();
    if(a==null&&Handbook.Ancestor<GuideReader>(focus)!=null)return ManualSession.Latest;
    string kind=a?.Kind??"";
    return new(Handbook.AreaGuide(kind),Title:kind);
  }
  GuideFocus ResultGuide(object item){
    if(item is Item[]{Length:>0} list)item=list[0];
    if(item is Segment bar){
      string token=bar.Tag.Split('×')[0];
      string action=db["actions"].Pairs().FirstOrDefault(p=>p.Value.At(0).Str()==token).Key;
      if(action==null)return new("faq/loop",Title:"战斗时间轴  /  动作片段");
      string id=bar.Who>=0&&result?["ids"] is Arr actors&&bar.Who<actors.Count?actors[bar.Who].Str():"";
      var avatar=actual?["team"] is Arr roster&&bar.Who>=0&&bar.Who<roster.Count?roster[bar.Who]:null;
      string caption="战斗时间轴  /  "+db["actions"][action].At(1).Str();
      if(avatar!=null&&avatar["id"].Str()==id&&people.TryGetValue(id,out var person)){
        var args=avatar["avatar"]?["moves"]!=null?ActionArguments.Read(avatar["avatar"],action):ActionArguments.Native(person,id,action,avatar["cons"].I());
        return Handbook.ForAction(id,action,caption,args);
      }
      return new("action/"+action,Title:caption);
    }
    if(item is Hit hit){
      var key=db["reactions"].Pairs().FirstOrDefault(p=>p.Value.Str()==hit.Reaction).Key;
      return new(key!=null?"reaction/"+key:"faq/hit",Title:"逐击伤害  /  "+(key!=null?db["reactions"][key].Str():"伤害判定"));
    }
    // Do not forward arbitrary text, users' event descriptions or imported save data.
    if(item is not Item line||line.Kind=="")return null;
    string reference=line.Kind switch{
      "草种子"=>"faq/bloom","草露与幻戏"=>"product/dew","星烁反应"=>"faq/stellar",
      "元素附着"=>"doc/元素与反应/0","元素附着冷却"=>"node/skillICD",
      "动作" or "动作等待" or "冷却" or "元素能量"=>"faq/loop",
      "受击" or "伤害" or "动作与命中停顿"=>"faq/hit","伤害计算"=>"rule/port",
      "状态" or "属性记录" or "武器" or "圣遗物"=>"faq/mod","创造物" or "召唤物与领域"=>"faq/field",
      "怪物阶段" or "敌人行动" when actual?["monster"]?["id"].I(-1) is int n&&n>=0&&db["monsters"] is Arr rows&&n<rows.Count=>Handbook.EnemyKey(rows[n]),
      _=>"doc/排轴与逐帧/0"
    };
    return new(reference,Title:"战斗日志  /  记录类别");
  }
  GuideFocus StepGuide(StepRow row){
    int who=row.Step["who"].I(-1);
    if(who<0||who>=Team.Count)return new("faq/loop");
    string id=Id(who);string act=row.Step["key"].Str();var avatar=Team[who]["avatar"];
    var card=people.GetValueOrDefault(id);
    var args=avatar?["moves"]!=null?ActionArguments.Read(avatar,act):ActionArguments.Native(card,id,act,Team[who]["cons"].I());
    return Handbook.ForAction(id,act,"动作编辑器  /  第 "+row.Index+" 步  /  "+row.Action,args);
  }
}

sealed partial class BlueprintPane {
  internal bool LessonHelpActive=>IsVisible&&activeChild==null&&NodeCanvasActive&&
    (searchLayer?.SelectedGuide!=null||selected.Any(visibleNodes.ContainsKey));
  internal GuideFocus GuideAt(DependencyObject anchor,bool overview=true){
    if(searchLayer?.SelectedGuide is {} choice){
      string id=rules!=null&&choice.Type is not (SocketInterfaces.Inputs or SocketInterfaces.Outputs)?"rule/"+choice.Type.Split('/')[0]:"node/"+choice.Type;
      return new(id,Title:"搜索节点  /  "+choice.MenuTitle);
    }
    PortTag tag=TagOf<PortTag>(anchor)??TagOf<PortHelp>(anchor)?.Socket;
    if(tag!=null&&sockets.TryGetValue(tag,out var port))return GuideNode(port.Host,tag);
    if(TagOf<Issue>(anchor) is {} issue)return GuideIssue(issue);
    if(problems.IsKeyboardFocusWithin&&problems.SelectedItem is ListBoxItem{Tag:Issue diag})return GuideIssue(diag);
    string idAt=TagOf<string>(anchor);
    var node=(idAt!=null?visibleNodes.GetValueOrDefault(idAt):null)??selected.Select(k=>visibleNodes.GetValueOrDefault(k)).FirstOrDefault(n=>n!=null);
    if(node!=null){
      var ctrl=Handbook.Ancestor<NumericField>(anchor) as FrameworkElement??Handbook.Ancestor<ComboBox>(anchor);
      string field=ctrl?.Tag as string;
      return GuideNode(node,null,field);
    }
    if(!overview)return null;
    return new(rules!=null?"rule/port":s.Doc.Kind=="enemy"?"node/enemyProfile":"doc/蓝图与调试/0",Title:"蓝图编辑器");
  }
  GuideFocus GuideIssue(Issue x){
    string address="error/"+x.DiagnosticId;
    var doc=new GuidePage(address,x.DiagnosticId,"诊断",x.Message,Origin:"当前图  /  "+(x.Level==IssueLevel.Error?"错误":"警告"))
      .Add("位置",x.PortId==null?"在问题列表选择该项以定位节点或连线。":"端口 "+x.PortId+"。在问题列表选择该项后检查连线方向和端口类型。")
      .Add("复测","重新校验。若本项消失，再检查其他独立提示。将当前修订应用到测试副本，逐帧复查。");
    var node=visibleNodes.GetValueOrDefault(x.NodeId??"");
    return new(address,Title:"问题列表",Live:doc with{Related=node==null?[address,"faq/noflow"]:[address,Handbook.NodeId(node),"faq/noflow"]});
  }
  internal GuideFocus GuideNode(BlueprintNode n,PortTag tag=null,string field=null){
    var address=Handbook.NodeId(n);
    string label=n.Rule?.Title??n.Name??n.Type;
    string key=tag==null||tag.IsNew?"":(tag.Input?"in/":"out/")+tag.PortId;
    GuidePage live;
    try{
      if(n.Rule==null&&!Handbook.NodeTypes.Contains(n.Type))throw new InvalidDataException();
      live=Handbook.NodePage(n,true,s.Doc);
      if(key==""&&field!=null)key=live.Rows.FirstOrDefault(x=>x.Key=="in/"+field||x.Key=="opt/"+field||x.Label==field)?.Key??"";
      if(tag?.IsNew==true)live.Add("新建接口","拖动到空心 ＋ 自动创建兼容接口，也可单击 ＋ 选择可用类型。");
    }catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException or NullReferenceException){
      live=new GuidePage(address,"未识别的节点","版本提示","当前构建无法解析此节点。请用与蓝图匹配的版本检查，先保留原图。",Origin:"当前图  /  只读")
        .Add("节点类型",n.Type).Add("可见名称",n.Name).Add("排查","查看原始定义和接口版本，避免在未知语义下替换或断开连线。");
    }
    return new(address,key,"蓝图  /  "+label+(tag==null?"":"  /  "+(live.Rows.FirstOrDefault(r=>r.Key==key)?.Label??"接口")),live);
  }
  void ShowGuideAt(BlueprintNode n,PortTag tag=null)=>w.ShowGuide(GuideNode(n,tag),false,Window.GetWindow(this));
}
