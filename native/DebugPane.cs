namespace Rotation;
partial class MainWin {
 sealed partial class DebugPane:Border{
   readonly MainWin w;
   TraceRun Run=>w.recording;
   TraceRow RowNow=>w.instruction;
   int Frame=>w.current;
   readonly Grid split=new(){ClipToBounds=true};
   readonly DataGrid list=Table(("","Mark",30),("序号","Seq",60),("帧","Time",66),("角色","Who",115),("操作","Operation",88),("节点 / 事件","Desc",0),("记录值","Result",203));
   readonly TextBlock count=T("",Dim,11),statusText=T("",Blue,12,true),notice=T("",Dim,12);
   readonly TextBox search=Box("",132);
   readonly ComboBox filter=Pick(["全部指令","本帧","本事件","本次命中","因果链","写入与消耗","草露与幻戏","公式与修正","广播与筛选","断点与观察","事件块","战斗日志","定位结果","来源与去向","草露生成进度","召唤物与领域","修正与次数","治疗明细"],0,null,130);
   readonly ComboBox actor=Pick(["全部队员"],0,null,104),target=Pick(["全部目标"],0,null,96);
   readonly NumericField position;
   readonly Border body=new(){ClipToBounds=true},inspect=new(){Background=B(PanelBg),ClipToBounds=true};
   readonly ScrollViewer infoScroll;
   readonly List<Button> tabs=[];
   readonly Button back,copy,compact;
   readonly StackPanel page=new();
   readonly ColumnDefinition left=new(){Width=new(56,GridUnitType.Star)};
   readonly ColumnDefinition middle=new(){Width=new(5)};
   readonly ColumnDefinition right=new(){Width=new(44,GridUnitType.Star)};
   readonly UIElement tools;
   GridSplitter splitBar;
   bool updating,small,detailOnly;
   int tabIndex;
   List<TraceRow> visible,located,related;
   internal DebugPane(MainWin win){
     w=win;Focusable=true;Background=B(Back);ClipToBounds=true;
     position=new NumericField("0",0,MaxPlanFrames,true,s=>w.Seek(int.Parse(s)),74);
     var start=Btn("采集",()=>Capture(),true,"仅本次模拟采集。平常运行不开启调试。");
     var options=Btn("设置",CaptureDialog,false,"选择样本、帧范围、队员、端口和记录上限");
     compact=Btn("详情 ▸",()=>{detailOnly=!detailOnly;Responsive();}) ;compact.Visibility=Visibility.Collapsed;
     var actions=Row(Btn("◀",()=>w.TraceStep("step",-1),false,"上一步    Shift + F10"),
       Btn("单步",()=>w.TraceStep("step"),false,"下一条实际执行指令    F10"),
       Btn("下一事件",()=>w.TraceStep("event"),false,"下一事件    F11    ·    上一事件    Shift + F11"),
       Btn("下一帧",()=>w.TraceStep("frame"),false,"下一战斗帧    F8    ·    上一帧    Shift + F8"),
       Btn("继续",()=>w.TraceStep("continue"),true,"下一断点或失败的断言    F5    ·    上一处    Shift + F5"),
       T("F",Blue,12,true),position,Btn("断点",()=>w.TogglePoint(),false,"当前指令添加或移除断点    F9"),
       Btn("观察",()=>w.TogglePoint("观察"),false,"固定同一节点或端口的已求值结果"));
     copy=Btn("固定对照",PinRun,false,"保留当前记录。修改方案后再次采集，可比较两次执行顺序。");
     back=Btn("首个差异",Difference,false,"优先比较固定记录。没有固定记录时检查直伤公式对照。");
     bool archived=w.archive!=null;
     var strip=Row(actions,Btn("本帧数据",FrameDetails,false,"查看当前帧的属性、状态、命中和资源"));
     if(!archived||w.comparison!=null)strip.Children.Add(copy);
     strip.Children.Add(back);
     strip.Children.Add(Btn("导出记录",Export,false,"包含战斗日志、逐帧数据与已匹配的源图，可用打开记录离线回看"));
     tools=strip;
     var access=archived?Row(Btn("返回保存位置",()=>w.GoTrace(Run.BySeq.GetValueOrDefault(w.archive.Seq),at:w.archive.Frame))):
       Row(start,options,Btn("打开记录",w.OpenArchive,false,"在独立窗口回看导出的调试记录，无需重新模拟"));
     var head=Docked(Horizontal(strip),left:access,right:compact);
     head.Background=B(Bar);
     list.CanUserSortColumns=false;list.RowHeight=27;
     list.SelectionChanged+=(_,_)=>{if(!updating&&list.SelectedItem is TraceRow row)w.GoTrace(row,reveal:false);};
     list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is TraceRow)Show(1);};
     list.LoadingRow+=(_,e)=>{if(e.Row.Item is TraceRow row)e.Row.ToolTip=row.Detail;};
     var menu=new ContextMenu();
     void ActionItem(string text,Action action){var item=new MenuItem{Header=text};item.Click+=(_,_)=>action();menu.Items.Add(item);}
     ActionItem("定位源节点和事件块",()=>Show(1));ActionItem("编辑条件断点…",()=>EditPoint(null));
     ActionItem("观察此处",()=>w.TogglePoint("观察"));ActionItem("查看本次命中",()=>Show(2));
     ActionItem("仅看本事件",()=>Scope(2));ActionItem("查看因果链",()=>Scope(4));ActionItem("查看来源与去向",()=>Scope(13));
     ActionItem("复制记录",()=>{if(RowNow!=null)Clipboard.SetText(RowNow.Detail);});
     list.ContextMenu=menu;
     search.ToolTip="搜索名称、事件、端口、节点编号、路径或挂载编号";
     var find=Row(filter,actor,target,search,Btn("清除",()=>Scope(0)),count);
     filter.SelectionChanged+=(_,_)=>{if(filter.SelectedIndex==13)Relate();FilterChanged();};search.TextChanged+=(_,_)=>FilterChanged();
     actor.SelectionChanged+=(_,_)=>FilterChanged();target.SelectionChanged+=(_,_)=>FilterChanged();
     split.ColumnDefinitions.Add(left);split.ColumnDefinitions.Add(middle);split.ColumnDefinitions.Add(right);
     Place(split,Docked(list,Horizontal(find)),0);Place(split,splitBar=Divider(true),1);
     infoScroll=Scroll(page);
     var nav=Row();
     foreach(string title in new[]{"指令","源图与事件块","逐击对照","断点与观察"}){
       int i=tabs.Count;var button=Btn(title,()=>Show(i));
       tabs.Add(button);nav.Children.Add(button);
     }
     Place(split,Docked(inspect,Horizontal(nav)),2);
     var footer=Docked(notice,left:statusText);
     footer.Background=B(Back);
     Child=Docked(body,head,footer);
     SizeChanged+=(_,_)=>Responsive();
     Loaded+=(_,_)=>{Rebind();Responsive();};
   }
   static ScrollViewer Horizontal(UIElement line)=>new(){Content=line,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
   void Responsive(){
     bool single=ActualWidth<830;
     if(single!=small){left.Width=new(56,GridUnitType.Star);right.Width=new(44,GridUnitType.Star);}
     small=single;compact.Visibility=small&&Run!=null?Visibility.Visible:Visibility.Collapsed;
     compact.Content=detailOnly?"◂ 记录":"详情 ▸";
     left.MinWidth=small?0:370;right.MinWidth=small?0:320;
     middle.Width=new(small?0:5);
     splitBar.IsEnabled=!small;
     if(small){left.Width=detailOnly?new(0):new(1,GridUnitType.Star);right.Width=detailOnly?new(1,GridUnitType.Star):new(0);}
   }
   void PinRun(){
     if(Run==null)return;
     w.comparison=w.comparison==null?Run:null;
     w.debugNotice=w.comparison==null?"对照已释放":"已固定本次记录，请修改方案后重新采集";
     w.EachDebug(p=>p.Present());
   }
   void Difference(){
     if(Run==null)return;
     if(w.comparison==null){
       var first=Run.FirstDifference();
       if(first==null){w.GoTrace(RowNow,"已采集范围内未发现直伤对照差异");return;}
       w.GoTrace(first,first.Baseline==null?"首个不同的原生检查点":"本击存在差异，已定位最早采用的非默认端口");
       Show(2);return;
     }
     var (a,b,status)=Run.Compare(w.comparison);
     if(a==null&&b==null){w.GoTrace(RowNow,status);return;}
     w.GoTrace(b,status,b==null?a.Frame:null);Show(0);
     Comparison(a,b,status);
   }
   internal void Show(int index){
     tabIndex=index;detailOnly=true;Responsive();RenderDetails();
   }
   internal void Rebind(){
     updating=true;
     try{
       GraphView=null;MarkedBlock="";located=null;related=null;
       if(sourceHint.Parent is Panel old)old.Children.Remove(sourceHint);
       body.Child=Run==null?Empty():split;tools.IsEnabled=Run!=null;
       if(Run==null){
         list.ItemsSource=null;visible=null;page.Children.Clear();inspect.Child=null;
         statusText.Text="未采集";notice.Text="普通模拟不记录节点轨迹";statusText.ToolTip=null;return;
       }
       position.Maximum=w.chart.Total;
       actor.ItemsSource=new[]{"全部队员","队伍 · 共享"}.Concat(Run.Names);
       actor.SelectedIndex=0;
       target.ItemsSource=new[]{"全部目标"}.Concat(Run.Rows.Where(x=>x.Target.HasValue).Select(x=>x.Target.Value).Distinct().Order().Select(i=>"目标 "+i));
       target.SelectedIndex=0;filter.SelectedIndex=0;search.Clear();
       statusText.Text=Run.Summary;statusText.ToolTip=Run.Identity;statusText.Foreground=B(Run.Dropped>0?Gold:Blue);
       RefreshList();
     }finally{updating=false;Responsive();}
     Present();
   }
   internal void LocateRows(List<TraceRow> rows){located=rows;Scope(12);Show(1);}
   void Relate(){related=RowNow==null?[]:Run.Related(RowNow);}
   internal void Scope(int index){
     if(index==13&&filter.SelectedIndex==index)Relate();
     updating=true;actor.SelectedIndex=0;target.SelectedIndex=0;filter.SelectedIndex=index;search.Clear();updating=false;FilterChanged();
   }
   void FilterChanged(){
     if(updating||Run==null)return;
     updating=true;
     try{RefreshList();SelectCurrent();}
     finally{updating=false;}
   }
   void RefreshList(){
     var row=RowNow;
     int team=actor.SelectedIndex-2;
     string text=search.Text.Trim();
     IEnumerable<TraceRow> rows=filter.SelectedIndex switch{
       1=>Run.At(Frame),2=>row==null?[]:Run.Events[row.Event],3=>row==null?[]:Run.Hits[row.Hit],
       4=>row==null?[]:Run.Chain(row).OrderBy(x=>x.Seq),5=>Run.Rows.Where(x=>x.Mutation),6=>Run.Rows.Where(x=>x.Resource&&x.Kind!="progress"),
       7=>Run.Rows.Where(x=>x.CombatRule),8=>Run.Rows.Where(x=>x.Kind is "publish" or "receive" or "field" or "filter" or "access"),
       9=>Run.Rows.Where(x=>Run.Marks.ContainsKey(x.Seq)),10=>Run.Rows.Where(x=>x.Kind=="timeline"),11=>Run.Rows.Where(x=>x.Log>=0),12=>located??[],13=>related??[],
       15=>Run.Rows.Where(x=>x.Kind=="object"),
       16=>Run.Rows.Where(x=>x.BindingId>0||x.Kind is "offer" or "selected" or "reserve" or "settle"),
       17=>Run.Rows.Where(x=>x.Kind is "healRequest" or "healing"||x.Kind=="modifier"&&x.Port.StartsWith("heal.")),
       14=>Run.Rows.Where(x=>x.Resource&&x.Kind is "progress" or "window" or "expire" or "gain" or "consume"),_=>Run.Rows};
     if(team>=-1)rows=rows.Where(x=>x.Actor==team);
     if(target.SelectedIndex>0&&int.TryParse(target.SelectedItem.ToString()[3..],out int k))rows=rows.Where(x=>x.Target==k);
     if(text!="")rows=rows.Where(x=>x.Contains(text));
     visible=rows.ToList();list.ItemsSource=visible;
     count.Text=visible.Count.ToString("N0")+" 条";
   }
   void SelectCurrent(){
     if(RowNow==null||visible==null||!visible.Contains(RowNow)){list.SelectedIndex=-1;return;}
     list.SelectedItem=RowNow;if(list.IsVisible)list.ScrollIntoView(RowNow);
   }
   internal void Present(bool reveal=false){
     if(Run==null||updating||!IsLoaded)return;
     updating=true;
     try{
       if(filter.SelectedIndex is >=1 and <=4)RefreshList();
       if(reveal&&RowNow!=null&&visible?.Contains(RowNow)!=true){actor.SelectedIndex=target.SelectedIndex=filter.SelectedIndex=0;search.Clear();RefreshList();}
       SelectCurrent();
       position.Text=Frame.ToString();
       copy.Content=w.comparison==null?"固定对照":"解除对照";
       notice.Text=w.debugNotice!=""?w.debugNotice:RowNow==null?"本帧无记录":$"F{Frame}   ·   事件 #{RowNow.Event}    "+(RowNow.Hit>0?$"命中 {RowNow.Hit}   ·   目标 {RowNow.Target}":"")+(RowNow.Local==null?"":$"   局部 F{RowNow.Local}");
       notice.ToolTip=notice.Text;
       RenderDetails();
     }finally{updating=false;}
   }
   internal void PointsChanged(){
     if(Run==null)return;
     updating=true;
     try{if(filter.SelectedIndex==9)RefreshList();else list.Items.Refresh();}finally{updating=false;}
     Present();
   }
 }
}
