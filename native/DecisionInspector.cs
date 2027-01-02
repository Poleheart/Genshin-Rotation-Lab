namespace Rotation;

partial class MainWin {
 long decisionRevision=-1;
 DecisionIndex decisionIndex;
 DecisionIndex CurrentDecisions(){
  if(decisionIndex==null||decisionIndex.Data!=result)decisionIndex=new(result,chart.Names);
  return decisionIndex;
 }
 readonly List<WeakReference<Button>> verdicts=[];
 sealed class VerdictColumn(MainWin owner):DataGridTextColumn {
  protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
   Button button=null;
   button=QuietAction("",()=>{
    if(button.DataContext is not StepRow row||owner.result==null)return;
    var index=owner.CurrentDecisions();
    var first=owner.DecisionForStep(row.Index-1);
    if(first==null||owner.planRevision!=owner.decisionRevision){owner.InspectDecisions();return;}
    int frame=DecisionIndex.Focus(first);
    var contact=index.ByRequest[first["seq"].I()].FirstOrDefault(c=>c["kind"].Str()=="miss");
    if(first["misses"].I()>0&&first["hits"].I()==0&&contact!=null)frame=contact["frame"].I();
    owner.SeekDecision(frame);
    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))owner.InspectDecisions(step:row.Index-1);
   });
   button.Background=Brushes.Transparent;button.MinWidth=0;button.MinHeight=0;button.Padding=new();button.Margin=new();button.IsTabStop=false;
   button.DataContextChanged+=(_,_)=>owner.RenderDecision(button);
   var link=new WeakReference<Button>(button);
   button.Loaded+=(_,_)=>{owner.verdicts.Add(link);owner.RenderDecision(button);};
   button.Unloaded+=(_,_)=>owner.verdicts.Remove(link);
   return button;
  }
 }
 J DecisionForStep(int i){
  var rows=CurrentDecisions().ByStep[i];
  return rows.OrderByDescending(a=>a["start"]==null?5:a["blocked"].I()>0?4:a["misses"].I()>0&&a["hits"].I()==0?3:a["cancelled"]!=null?2:a["auto"].Yes()?0:1)
    .ThenByDescending(a=>a["blocked"].I()).FirstOrDefault();
 }
 void UpdateDecisionCells(){
  verdicts.RemoveAll(w=>!w.TryGetTarget(out var button)||!button.IsLoaded);
  foreach(var weak in verdicts)if(weak.TryGetTarget(out var b))RenderDecision(b);
 }
 void RenderDecision(Button b){
  if(b.DataContext is not StepRow row)return;
  void Set(string label,string color,string tip,bool enabled=true){
   if(b.Content is not AdaptiveCaption caption){
     caption=new AdaptiveCaption{Margin=new Thickness(0),TextAlignment=TextAlignment.Center};
     PreferenceTheme.SetTextSize(caption,12);
     b.Content=caption;
   }
   caption.Foreground=B(color);
   string brief=label switch{
     "已施放未命中"=>"未中","上次结果"=>"上次","未请求"=>"未请","未执行"=>"未行",
     _ when label.StartsWith("等待 ")=>"等"+label[3..].Replace(" 帧",""),
     _ when label.StartsWith('F')=>label[1..],
     _=>label
   };
   caption.Set(label,brief);caption.ToolTip=null;
   b.IsEnabled=enabled;
   if(b.ToolTip is Border {Child:TextBlock text})text.Text=tip;
   else{var description=Para(tip,White);description.MaxWidth=500;b.ToolTip=Block(description,PanelBg,6);}
   ToolTipService.SetShowOnDisabled(b,true);ToolTipService.SetShowDuration(b,30000);
  }
  if(result==null||result["why"]==null){Set("—",Dim,"模拟后显示本步的执行情况",false);return;}
  if(decisionRevision!=planRevision){Set("上次结果",Dim,DecisionVersion()+"\n本次编辑尚未模拟，单击查看上一份记录");return;}
  int i=row.Index-1;var all=CurrentDecisions();
  if(all.Unrequested.Contains(i)){Set("未请求",Gold,"到模拟结束仍未轮到这一步");return;}
  var target=DecisionForStep(i);
  if(target==null){Set("—",Dim,"当前样本没有对应的步骤，例如正在使用输入轨道",false);return;}
  var items=all.ByStep[i];int count=items.Count();
  var tip=string.Join("\n\n",items.OrderByDescending(a=>a==target).Take(3).Select(all.ActionText));
  if(count>3)tip+="\n共 "+count+" 次动作请求";
  tip+="\n单击定位   ·   Shift + 单击查看明细"+(items.Any(IsGap)?"与试排空档":"");
  int blocked=items.Sum(a=>a["blocked"].I());
  if(target["start"]==null)Set("未执行",Gold,tip);
  else if(blocked>0)Set($"等待 {blocked} 帧",Gold,tip);
  else if(target["label"].Str()=="已施放未命中")Set("已施放未命中",Gold,tip);
  else if(target["cancelled"]!=null)Set(target["label"].Str(),target["hits"].I()>0?Dim:Gold,tip);
  else Set(DecisionIndex.Time(target["start"]),Blue,tip);
 }
 string DecisionVersion()=>$"结果 #{reportRevision}"+(decisionRevision>=0?"   ·   方案修订 "+decisionRevision:"   ·   旧方案")+(decisionRevision!=planRevision?"   ·   当前修订 "+planRevision:"");
 void SeekDecision(int f,int logIndex=-1,int hit=-1){
  if(result==null)return;
  ReportPosition(f,hit>=0?hit:logIndex,hit>=0);
  var item=logIndex>=0&&logIndex<events.Length?events[logIndex]:events.FirstOrDefault(ev=>ev.Frame==f);
  if(item==null)return;
  linkReports=true;
  try{
   void Select(DataGrid grid){
    if(!grid.Items.Contains(item))return;
    grid.SelectedItem=item;grid.ScrollIntoView(item);
   }
   Select(log);
   if(workspace!=null)foreach(var area in workspace.Leaves())
    if(area.Frozen==null&&area.Live?.Content is FrameworkElement el)
     foreach(var table in DecisionGrids(el))if(table.Items.Count>0&&table.Items[0] is Item)Select(table);
  }finally{linkReports=false;}
 }
 static IEnumerable<DataGrid> DecisionGrids(DependencyObject p){
  if(p is DataGrid table){yield return table;yield break;}
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++)
   foreach(var t in DecisionGrids(VisualTreeHelper.GetChild(p,i)))yield return t;
 }
 void InspectHit(Hit h){
  if(CurrentDecisions().ByHit.TryGetValue(h.Index,out var c)&&c["frame"].I()==h.Frame)InspectDecisions(contact:c);
  else Info("逐击分析",h.Details,h.Frame);
 }
 void InspectEvent(Item row,bool logged){
  if(row.Choice!=null){EnemyChoice.Detail(this,row.Choice,Who,Seek).ShowDialog();return;}
  if(row.RelatedHit is {} h){InspectHit(h);return;}
  if(logged&&CurrentDecisions().ByEvent.TryGetValue(row.Index,out var c))InspectDecisions(contact:c);
  else Info("事件详情",row.Details,row.Frame);
 }
 record VerdictRow(int Frame,string Who,string Step,string Source,string Verdict,J Action,J Contact);
 void InspectDecisions(int step=-1,J contact=null){
  if(result==null)return;
  var index=CurrentDecisions();
  using var scope=new DecisionScope();
  var d=DecisionWindow(index,step,contact,scope);
  d.ShowDialog();
 }
 sealed class DecisionScope:IDisposable {
  internal ModCatalog Catalog;
  internal J Examples;
  public void Dispose(){Catalog=null;Examples=null;}
 }
 Window DecisionWindow(DecisionIndex index,int step,J contact,DecisionScope scope){
  var d=Dialog(this,"动作与逐击判定",1110,718);
  var rows=Table(("帧","Frame",65),("队员","Who",86),("序","Step",51),("动作 / 伤害来源","Source",0),("判定","Verdict",112));
  var right=new Border{Margin=M(10,6)};
  var title=T("动作与逐击判定",Blue,16,true);
  var summary=T("",Dim,12);var field=Box("",145);field.ToolTip="按队员、技能、限制、附着冷却组或节点编号查找";
  var jump=Btn("定位到当前帧",()=>{},true);
  var buttons=Wrap();
  var body=Split(true,rows,Block(Scroll(right),Back,0),.5,265,245);
  var header=Docked(title,right:T(DecisionVersion()+"   ·   单次样本",Dim,12));
  var top=Col(header,Docked(buttons,right:Row(T("查找",Dim,12),field)));
  var footer=Docked(summary,right:Row(Btn("关闭",d.Close),jump));
  d.Content=Docked(body,Block(top,Bar,10),Block(footer,PanelBg,8));
  var choices=new List<VerdictRow>();
  bool selected=step>=0;int mode=contact==null?0:2;
  string Number(J a)=>a!=null&&a["index"].I(-1)>=0?(a["index"].I()+1).ToString():"—";
  foreach(var a in index.Actions){
   string verdict=a["blocked"].I()>0?"等待 "+a["blocked"].I()+" 帧":a["label"].Str();
   choices.Add(new(DecisionIndex.Focus(a),index.Owner(a),Number(a),DecisionIndex.Title(a)+(a["auto"].Yes()?" · 自动":""),verdict,a,null));
  }
  foreach(var c in index.Contacts){
   var a=index.BySeq.GetValueOrDefault(c["request"].I());
   choices.Add(new(c["frame"].I(),index.Owner(c),Number(a),c["label"].Str(),c["state"].Str(),a,c));
  }
  void Details(){
   if(rows.SelectedItem is not VerdictRow row){jump.IsEnabled=false;right.Child=Para("没有符合条件的判定。请更改筛选条件。");return;}
   jump.IsEnabled=true;jump.Content="定位 F"+row.Frame;
   var a=row.Action;var c=row.Contact;
   var stack=Col();
   void Add(string heading,string text){
    if(text=="")return;
    var line=T(heading,Blue,13,true);line.Margin=M(2,7);
    stack.Children.Add(line);
    var content=Para(text,White);content.FontSize=13;
    stack.Children.Add(Block(content,PanelBg,8));
   }
   void Locate(string caption,J id,WrapPanel links){
    if(id.Str()!="")links.Children.Add(Btn(caption,()=>{
     try{RevealDecision(d,scope,c,id.Str());}catch(Exception ex){MessageBox.Show(d,ex.Message,"节点定位");}
    },false,id.Str()));
   }
   void View(VerdictRow v){
    selected=false;mode=v.Contact==null?0:2;field.Clear();Refresh(v);
   }
   if(c==null){
    Add("动作输入",index.ActionText(a));
    var times=Wrap();
    if(index.Data==result&&CanTryGaps&&IsGap(a))
     times.Children.Add(Btn("试排空档",()=>{if(OpenGapDesk(d,a))d.Close();},true,"在副本对比补招、各轮实际起手和整队秒伤"));
    foreach(var w in a["waits"].AsArray())times.Children.Add(Btn(DecisionIndex.Time(w["from"])+"  "+w["reason"].Str(),()=>{d.Close();SeekDecision(w["from"].I());}));
    if(a["start"]!=null)times.Children.Add(Btn("起手 "+DecisionIndex.Time(a["start"]),()=>{d.Close();SeekDecision(a["start"].I());}));
    stack.Children.Add(times);
    var list=choices.Where(x=>x.Action==a&&x.Contact!=null).ToArray();
    if(list.Length==0)Add("命中判定","当前请求没有直接关联的命中记录。延迟触发、后台效果和部分内置技能可在「全部判定」中查找。");
    else{
     stack.Children.Add(T("关联的命中与附着   "+list.Length,Blue,13,true));
     foreach(var v in list.Take(60))stack.Children.Add(QuietAction($"F{v.Frame}   {v.Source}   {v.Verdict}",()=>View(v)));
     if(list.Length>60)stack.Children.Add(Para("已列出前 60 条，可在全部判定中继续筛选。"));
    }
   }else{
    var links=Wrap();
    if(a!=null)links.Children.Add(Btn("查看动作",()=>View(choices.First(x=>x.Action==a&&x.Contact==null))));
    if(index.BySeq.TryGetValue(c["triggerRequest"].I(),out var cause)&&cause!=a)
     links.Children.Add(Btn("触发动作",()=>View(choices.First(x=>x.Action==cause&&x.Contact==null))));
    Locate("触发节点",c["node"],links);Locate("附着节点",c["auraNode"],links);Locate("冷却节点",c["cooldownNode"],links);
    stack.Children.Add(links);
    foreach(var part in index.Parts(c))Add(part.Key,part.Text);
    if(c["index"].I(-1)>=0)Add("伤害明细",index.Data["hits"].At(c["index"].I()).At(8).Str());
   }
   right.Child=stack;
   (right.Parent as ScrollViewer)?.ScrollToTop();
  }
  void Refresh(VerdictRow pick=null){
   buttons.Children.Clear();
   foreach(var (label,i) in new[]{"动作","等待与异常","全部判定","附着冷却","未命中"}.Select((s,i)=>(s,i))){
    var button=QuietAction(label,()=>{mode=i;Refresh();},emphasis:i==mode);
    if(i==mode)button.Background=B("#33475E");
    buttons.Children.Add(button);
   }
   if(step>=0)buttons.Children.Add(QuietAction("第 "+(step+1)+" 步",()=>{selected=!selected;Refresh();},emphasis:selected));
   string q=field.Text.Trim();
   var list=choices.Where(v=>(!selected||v.Action?["index"].I()==step)&&(mode switch{
    0=>v.Contact==null,1=>v.Contact==null&&DecisionIndex.Trouble(v.Action),
    3=>v.Contact?["suppressed"]!=null,4=>v.Contact?["kind"].Str()=="miss",_=>v.Contact!=null})
    &&(q==""||(v.Who+" "+v.Source+" "+v.Verdict+" F"+v.Frame+" "+(v.Contact==null?DecisionIndex.Limit(v.Action):v.Contact["node"].Str()+" "+v.Contact["group"].Str())).Contains(q,StringComparison.OrdinalIgnoreCase))).ToList();
   rows.ItemsSource=list;var first=pick??list.FirstOrDefault();
   rows.SelectedItem=first;
   if(first!=null)rows.ScrollIntoView(first);
   summary.Text=$"{list.Count} 条   ·   等待帧不含普通动作后摇   ·   计时按 60 帧 / 秒";
   Details();
  }
  rows.SelectionChanged+=(_,_)=>Details();field.TextChanged+=(_,_)=>Refresh();
  jump.Click+=(_,_)=>{
   if(rows.SelectedItem is not VerdictRow row)return;
   d.Close();SeekDecision(row.Frame,row.Contact?["event"].I(-1)??-1,row.Contact?["index"].I(-1)??-1);
  };
  Refresh(contact!=null?choices.FirstOrDefault(v=>v.Contact==contact):null);
  return d;
 }
 static J DecisionGraph(DecisionScope scope,J input,J c,string node,out string group){
  group="";
  int actor=c["publisher"].I()-1;
  var avatar=input?["team"].At(actor)?["avatar"];
  var slot=c["slot"].Str();
  if(avatar==null||node==""||slot=="")return null;
  int rev=avatar["revision"].I();string id=avatar["id"].Str();
  scope.Catalog??=new ModCatalog(Home);
  var entry=scope.Catalog.Find("actor",id,rev);
  var raw=entry?.Data?["sources"]?[slot];
  if(raw==null&&File.Exists(RevisionStudy.Archive)){
   scope.Examples??=RevisionStudy.Example("启玄");
   raw=scope.Examples["assets"].AsArray().FirstOrDefault(x=>x["id"].Str()==id&&x["revision"].I()==rev&&J.DeepEquals(x["runtime"],avatar))?["definition"]?["sources"]?[slot];
  }
  if(raw==null)return null;
  var doc=Blueprint.Parse(raw.ToJsonString());
  if(EvidenceBook.Node(doc,"",node)!=null)return raw;
  var found=doc.Groups.Where(g=>g.Nodes.Any(n=>n.Id==node)).Take(2).ToArray();
  if(found.Length!=1)return null;
  group=found[0].Id;return raw;
 }
 void RevealDecision(Window owner,DecisionScope scope,J c,string node){
  var raw=DecisionGraph(scope,actual,c,node,out var group);
  if(raw==null)throw new InvalidDataException("本机缺少该修订的对应源图，或节点编号不唯一。编号 "+node);
  var d=Dialog(owner,"查看触发节点   ·   "+c["label"].Str(),1240,815);
  var pane=new BlueprintPane(this,new BlueprintSession(Home,Blueprint.Parse(raw.ToJsonString())){Embedded=true});
  d.Content=Docked(pane,bottom:Block(Docked(Para("查看本次记录对应的源图副本，关闭后不改变已注册的角色。"),right:Btn("关闭",d.Close)),Bar,7));
  d.ContentRendered+=(_,_)=>pane.RevealEvidence(new EvidenceNote{Group=group,Node=node});d.ShowDialog();
 }
}
