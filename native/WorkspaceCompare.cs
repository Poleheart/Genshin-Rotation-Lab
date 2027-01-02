namespace Rotation;

partial class MainWin {
 // A deliberately read-only visual snapshot. It contains no live report,
 // optimizer callback or active transport, and is never written to disk.
 sealed record FrozenComparison(BitmapSource Image,string Title,long Plan,long Report,int Sample,int Frame){
   internal TextBlock Notice;
 }
 long planDocument,reportedDocument;
 static bool SupportsComparison(Area a)=>a.Kind is "逐帧" or "战斗时间轴" or "出伤时间轴" or "逐击伤害" or "战斗日志" or
   "伤害构成" or "目标伤害" or "敌人阶段" or "能量与等待" or "综合分析" or "反应记录" or "数据曲线" or "二维战场" or "结果对照";
 string PinRestriction(Area a){
   if(a?.Frozen!=null)return "";
   if(a==null||!SupportsComparison(a))return "请先选择战斗数据、曲线、战场或时间轴。";
   if(result==null||a.Live?.Content is not FrameworkElement {IsVisible:true,ActualWidth:>0,ActualHeight:>0})
     return "请先显示一个有效的模拟结果。";
   return "";
 }
 void ToggleComparison(Area area){
   if(area.Frozen!=null)area.Frozen=null;
   else{
     if(PinRestriction(area)!=""||area.Live.Content is not FrameworkElement element)return;
     if(element is BattlefieldPane field)field.Pause();
     element.UpdateLayout();
     var dpi=VisualTreeHelper.GetDpi(element);
     double scale=Math.Min(Math.Min(3200/element.ActualWidth,2000/element.ActualHeight),Math.Max(1,dpi.DpiScaleX));
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth*scale),(int)Math.Ceiling(element.ActualHeight*scale),
       scale*96,scale*96,PixelFormats.Pbgra32);
     var visual=new DrawingVisual();
     using(var dc=visual.RenderOpen()){
       var brush=new VisualBrush(element){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect((Point)VisualTreeHelper.GetOffset(element),element.RenderSize),Stretch=Stretch.Fill};
       dc.DrawRectangle(brush,null,new Rect(element.RenderSize));
     }
     bmp.Render(visual);bmp.Freeze();
     if(!CheckImage.HasContent(bmp,2)){
       status.Text="当前画面为空。请展开工作区，等内容显示后再固定。";return;
     }
     area.Frozen=new(bmp,actual["title"].Str(),reportedDocument,reportRevision,recording?.Sample??1,current);
   }
   DrawWorkspace();
 }
 void RefreshComparisonLabels(){
   if(workspace==null)return;
   foreach(var a in workspace.Leaves()){
     if(a.Frozen is not {Notice:{} label} frozen)continue;
     string source=frozen.Plan!=planDocument?"来自另一方案":frozen.Report!=reportRevision?"来自之前的样本":dirty?"方案已修改":"只读对照";
     label.Text=$"固定　样本 {frozen.Sample} · F{frozen.Frame}　{source}　{frozen.Title}";
     label.ToolTip=label.Text+"\n保留固定时的画面。取消固定后跟随公共播放头。";
     label.Foreground=B(source=="只读对照"?Blue:Gold);
   }
 }
 UIElement ComparisonView(Area a){
   var frozen=a.Frozen;
   var image=new Image{Source=frozen.Image,Stretch=Stretch.Uniform,IsHitTestVisible=false};
   var label=frozen.Notice=T("",Blue,12,true);
   var unpin=StripButton("取消固定",()=>ToggleComparison(a),"area.pin","取消固定并跟随当前样本");
   return Docked(image,Docked(label,right:unpin));
 }
 bool HasLocalOptions(Area area)=>area.Kind is "数据曲线" or "二维战场"||area.Live?.Content is BlueprintPane||
   ChartFor(area)!=null||TablesFor(area).Any();
 void LocalOptions(Area area,Button anchor){
   var content=area.Live.Content;
   var list=Col(T(area.Kind+"　/　此视图",Blue,13,true));
   void Item(string label,Action click)=>list.Children.Add(Btn(label,()=>{HideWorkspacePopup();click();SaveWorkspace();}));
   void Flag(string label,bool on,Action<bool> update)=>list.Children.Add(Check(label,on,v=>{update(v);SaveWorkspace();}));
   if(ChartFor(area) is {} chart){
     TimelineOptions(list,chart);
     Flag("显示伤害数值",chart.ShowNumbers,show=>{
       chart.ShowNumbers=show;if(timelineTools.TryGetValue(chart,out var tools))tools.Numbers.IsChecked=show;
       chart.InvalidateVisual();
     });
     Item("全览时间轴",chart.Fit);
   }
   if(content is CurvePane curve){
     Item("按单位分轴",()=>curve.Mode("units"));Item("相对变化",()=>curve.Mode("relative"));Item("共用坐标轴",()=>curve.Mode("overlay"));
     Flag("横轴显示秒",curve.plot.Seconds,curve.TimeUnit);
     Item("全览曲线",curve.plot.Fit);
   }
   if(content is BattlefieldPane map)Item("战场图层与判定…",map.WorkspaceLayers);
   if(content is BlueprintPane bp){
     Flag("显示蓝图网格",LocalState(area).Camera.Grid,bp.SetWorkspaceGrid);
     Item("适应全部节点",bp.FitView);
   }
   var entries=TablesFor(area).ToArray();
   var target=entries.FirstOrDefault(t=>t.Grid.IsVisible)??entries.FirstOrDefault();
   if(target!=null){
     var table=target.Grid;
     list.Children.Add(T("显示列",Dim,12,true));
     foreach(var c in table.Columns.OrderBy(x=>x.DisplayIndex)){
       var toggle=Check(c.Header.ToString(),c.Visibility==Visibility.Visible,_=>{});
       toggle.Click+=(_,_)=>{
         if(toggle.IsChecked!=true&&table.Columns.Count(x=>x.Visibility==Visibility.Visible)<=1){toggle.IsChecked=true;return;}
         c.Visibility=toggle.IsChecked==true?Visibility.Visible:Visibility.Collapsed;SaveWorkspace();
       };
       list.Children.Add(toggle);
     }
     Item("显示全部列",()=>{foreach(var c in table.Columns)c.Visibility=Visibility.Visible;});
   }
   if(FeatureAction("OpenPreferences") is {} prefs)Item("全局默认值…",prefs);
   list.MinWidth=195;
   ShowWorkspacePopup(anchor,ScrollCommands(list));
 }
 sealed partial class BattlefieldPane {internal void WorkspaceLayers()=>OpenLayers();}
}
