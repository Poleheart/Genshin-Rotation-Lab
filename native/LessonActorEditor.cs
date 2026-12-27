namespace Rotation;

// A checkpoint also needs edits in an open Tab group. Compose a private
// snapshot, leaving the live parent and the student's undo stack untouched.
sealed partial class BlueprintPane {
  internal bool LessonDirty=>s.Dirty||activeChild?.LessonDirty==true;
  internal BlueprintDoc LessonSnapshot(){
    var copy=Blueprint.Parse(Blueprint.Serialize(s.Doc));
    if(activeChild is not {} child||!child.LessonDirty)return copy;
    var draft=child.LessonSnapshot();
    if(child.traceGroup!=""&&copy.Groups.FirstOrDefault(g=>g.Id==child.traceGroup) is {} group)
      ApplySkillDefinition(copy,group,draft);
    else if(child.traceCall!=""&&copy.Nodes.FirstOrDefault(n=>n.Id==child.traceCall) is {} node)
      ApplyInner(copy,node,draft);
    return copy;
  }
  internal void LessonFit(string target){
    bool? left=null,right=null;
    void FitPanels(){
      if(toolPanel==null||inspector==null||ActualWidth<=0)return;
      toolPanel.Visibility=(left??ActualWidth>1010)?Visibility.Visible:Visibility.Collapsed;
      inspector.Visibility=(right??ActualWidth>945)?Visibility.Visible:Visibility.Collapsed;
    }
    SizeChanged+=(_,_)=>FitPanels();
    Loaded+=(_,_)=>{
      FitPanels();
      Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{
        if(!IsLoaded||timelineMode||activeChild!=null)return;
        UpdateLayout();
        var focus=s.Doc.Nodes.FirstOrDefault(n=>n.Type==target)
          ??s.Doc.Nodes.FirstOrDefault(n=>n.Type is "skillLaunch" or "skillGroup" or "skillDamage")
          ??s.Doc.Nodes.FirstOrDefault(n=>n.Type!="skillMotion")??s.Doc.Nodes.FirstOrDefault();
        FitView();
        if(focus==null)return;
        double desired=viewport.ActualWidth>=840?.95:.83;
        if(scale.ScaleX<desired)SetZoom(desired);
        SelectNode(focus.Id);
        if(Blueprint.NodeHeight(focus)*scale.ScaleY>viewport.ActualHeight-20){
          shift.Y=18-focus.Y*scale.ScaleY;
          PersistView();
        }
      });
    };
    if(editorStack.Children.OfType<DockPanel>().FirstOrDefault()?.Children.OfType<Border>().FirstOrDefault(x=>x.Child is WrapPanel)?.Child is WrapPanel tools){
      tools.Children.Add(Btn("树",()=>{left=toolPanel.Visibility!=Visibility.Visible;FitPanels();},false,"展开或收起对象树"));
      tools.Children.Add(Btn("属性",()=>{right=inspector.Visibility!=Visibility.Visible;FitPanels();},false,"展开或收起属性面板"));
    }
    BlueprintPane prepared=null;
    editorStack.LayoutUpdated+=AddChildTools;
    void AddChildTools(object sender,EventArgs args){
      if(activeChild!=null&&activeChild!=prepared){prepared=activeChild;activeChild.LessonFit(target);}
    }
    Unloaded+=(_,_)=>editorStack.LayoutUpdated-=AddChildTools;
  }
  internal void LessonOpen(string group){
    if(activeChild!=null&&!ApplyChildren())return;
    OpenTimelineGroup(group,true);
  }
}

sealed partial class FrostDesk {
  BlueprintSession session;
  BlueprintPane editor;
  bool graphDirty=>editor?.LessonDirty==true;

  UIElement DraftBanner()=>Tile(Stack(Para("正在编辑 "+ListName(Package,State["draftSlot"].Str())+"，修改尚未挂载。",Gold),
    Lineup(Btn("继续编辑",()=>Show("graph",State["draftSlot"].Str()),true),Command("discard","放弃源图改动"))));
  void SaveEditor(){
    if(!graphDirty)return;
    var graph=editor.LessonSnapshot();
    State["draft"]=J.Parse(Blueprint.Serialize(graph));State["draftSlot"]=Selected;
  }
  bool LeaveEditor(bool preserve){
    if(editor==null)return true;
    try{
      if(preserve)SaveEditor();
      if(session!=null)session.Changed-=Edited;
      editor=null;session=null;return true;
    }catch(Exception e){
      Message("请先修复当前组的编辑。"+e.Message,Gold);return false;
    }
  }
  void Edited(bool changed){
    if(!graphDirty)return;
    if(State["proof"]!=null)Invalidate();
    Message("源图草稿已更改。确认挂载后再试排。",Gold);
    lab.Changed();
  }
  async Task ConfirmEditor(CancellationToken ct){
    if(editor==null||session==null)throw new InvalidDataException("请先打开技能图。");
    if(!editor.ApplyChildren())throw new InvalidDataException("请先修复或退出当前节点组。");
    session.Refresh();
    if(session.Compilation?.Ok!=true)
      throw new InvalidDataException(session.Issues.FirstOrDefault(x=>x.Level==IssueLevel.Error)?.Message??"请先修复蓝图。");
    var draft=Package.Copy();
    Appoint(draft,Selected,session.Doc);
    await ActorLibrary.Compile(draft);
    ct.ThrowIfCancellationRequested();
    LeaveEditor(false);State.Remove("draft");State.Remove("draftSlot");State.Remove("pending");
    SaveDraft(draft,Selected,"mount","已编译并挂载到"+ListName(draft,Selected)+"。可以试排。");
  }
  UIElement Editor(){
    if(Package==null)return Empty("先在角色工坊创建空白练习对象。");
    var slots=ActorLibrary.MountSlots(Package).Where(x=>!ActorLibrary.OptionalSlots.Contains(x)&&x!="innate").ToArray();
    var target=Selected;
    if(State["draft"]!=null&&State["draftSlot"].Str()!=target)return DraftBanner();
    var data=State["draft"]??Package["sources"]?[target];
    if(data==null){
      var empty=slots.Contains(target)?Part(ListName(Package,target),
        Para("此槽还没有挂载。可回到「制作」逐项搭建，或从空图自行布线。"),
        Lineup(Btn("回到制作",()=>Show("craft"),true),Item("empty",Btn("从空图开始",()=>{
          var doc=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="skill",Name=ListName(Package,target),Ability=new()};
          State["draft"]=J.Parse(Blueprint.Serialize(doc));State["draftSlot"]=target;Invalidate();Render();
        })))):Empty("请先登记这个槽位。");
      return Stack(empty,Roster());
    }
    var graph=Blueprint.Parse(data.ToJsonString());
    session=new BlueprintSession(folder,graph,Path.Combine(folder,"embedded.json")){Embedded=true};
    bool timeline=target=="skill"&&Id is "S2" or "S6";
    var op=Id switch{
      "S3"=>"skillProbe","S4"=>"skillDamage","M1"=>"input","M2"=>"skillAdd","M3"=>"skillDecide",
      "M4" when target=="c1"=>"bindMod","M4"=>"createBuff","M5"=>"input","M6"=>"skillVar",
      "D2"=>"skillGroup","D3"=>"skillLaunch","D4"=>"bindFieldModifier","D5"=>"skillWrite",
      "D6"=>"skillAttackRead","D7"=>"input",_=>"skillLaunch"
    };
    editor=new BlueprintPane(lab.Host,session,timeline);
    editor.LessonFit(op);
    session.Changed+=Edited;
    var which=Item("chooseSlot",KeyPick(slots.Select(x=>(x,ListName(Package,x))),target,id=>Show("graph",id),167));
    var bar=Lineup(which,Command("mount","确认挂载",true),Item("cancelGraph",Btn("放弃编辑",()=>{
      LeaveEditor(false);State.Remove("draft");State.Remove("draftSlot");State["page"]="craft";Render();lab.Changed();
    })));
    if(graph.Groups.Count>0){
      var menu=Item("groupNav",KeyPick(graph.Groups.Select(g=>(g.Id,g.Name)).Prepend(("","选择节点组…")),"",id=>{if(id!="")editor?.LessonOpen(id);},179));
      if(!timeline&&!graph.Nodes.Any(n=>n.Type==op)&&graph.Groups.FindIndex(g=>g.Nodes.Any(n=>n.Type==op)) is int at&&at>=0)
        menu.Loaded+=(_,_)=>{if(menu.IsLoaded&&menu.SelectedIndex==0)menu.SelectedIndex=at+1;};
      menu.ToolTip="选择节点组进入编辑，Tab 应用并返回";
      bar.Children.Add(T("进入组",Dim,12));
      bar.Children.Add(menu);
    }
    notice.Text="Shift + A 搜索节点    ·    Tab 进出组    ·    M 禁用    ·    确认挂载前保留草稿";
    notice.Foreground=B(Dim);
    return Docked(editor,top:Block(bar,Well,2));
  }
}
