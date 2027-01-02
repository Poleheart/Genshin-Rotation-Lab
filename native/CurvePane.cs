namespace Rotation;

partial class MainWin {
 // A report can be visible in several editors. Deserialize its sparse catalog
 // once; each editor owns only the expanded series that the user checked.
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<J,CurveBook> curveBooks=new();

 sealed partial class CurvePane:Grid {
   readonly MainWin w;
   readonly CurveSettings settings;
   J report;
   internal CurveBook book;
   internal readonly CurvePlot plot=new();
   internal readonly List<CurveLine> lines=[];
   readonly Dictionary<string,CurveLine> chosen=[];
   readonly GridSplitter sidebarGrip=Divider(true),legendGrip=Divider(false);
   readonly Grid body=new();
   readonly Border shade=new(){Background=B("#5A0B1015"),Visibility=Visibility.Collapsed};
   readonly Border controls=new(),readBar=new(),picker=new(){Background=B(PanelBg)};
   readonly TextBlock sample=T("",Dim,11),extent=T("",Dim,11),stamp=T("",Green,12,true);
   readonly NumericField frame;
   readonly ScrollViewer graph;
   Button choose,anchor,export;
   bool small,floatOpen;
   int widthClass=-1;
   const string Sel="#375E87",Idle="#292E35";
   static readonly string[] Swatches=["#71B9FF","#FFAE65","#78D8AD","#CF9CFF","#F47893","#E4D66C",
     "#60D5DB","#AFCB6A","#E6A3CD","#A1AEFF","#DFA78A","#90CAD4"];
   static Button Chip(string title,Action fn,bool selected=false,string tip=null){
     var b=Btn(title,fn,false,tip);b.FontSize=12;b.Padding=M(7,3);b.Margin=M(1,1);b.MinHeight=24;
     Paint(b,selected);return b;
   }
   static void Paint(Button b,bool on){
     b.Background=B(on?Sel:Idle);b.Foreground=B(on?White:"#C5CDD8");
   }
   static Border Rule()=>new(){Height=1,Background=B(Line)};
   static Grid Columns(params double[] widths){
     var g=new Grid();
     foreach(double v in widths)g.ColumnDefinitions.Add(new(){Width=v>0?new(v):v<0?new(-v,GridUnitType.Star):GridLength.Auto});
     return g;
   }
   internal CurvePane(MainWin main,CurveSettings options){
     w=main;settings=options;ClipToBounds=true;Background=B(Back);
     if(!Pages.ContainsKey(settings.Page??""))settings.Page="role";
     if(settings.Scale is not ("relative" or "overlay"))settings.Scale="units";
     settings.Width=Math.Clamp(settings.Width,300,720);settings.Legend=Math.Clamp(settings.Legend,62,720);
     plot.Seconds=settings.Seconds;plot.Mode=settings.Scale;
     plot.Seek=w.Seek;plot.Changed=SyncRange;plot.Readouts=SyncLegend;
     frame=new("0",0,0,true,s=>w.Seek(int.Parse(s)),76){Preview=n=>w.Seek((int)n),Accepted=()=>plot.Focus()};
     frame.ToolTip="输入帧号或拖动定位，同步战斗时间轴与逐帧工作区";
     for(int i=0;i<3;i++)ColumnDefinitions.Add(new(){Width=i<2?new(0):new(1,GridUnitType.Star)});
     for(int i=0;i<3;i++)body.RowDefinitions.Add(new(){Height=i==0?new(1,GridUnitType.Star):new(i==1?5:settings.Legend)});
     graph=Scroll(plot);graph.VerticalContentAlignment=VerticalAlignment.Stretch;
     graph.ScrollChanged+=(_,e)=>plot.ScrollHeader(e.VerticalOffset);
     graph.Background=B("#191D23");graph.CanContentScroll=false;graph.Focusable=false;
     var top=Docked(graph,controls,readBar);
     Place(body,top,0);Place(body,legendGrip,0,1);Place(body,BuildLegend(),0,2);
     Place(this,body,2);Place(this,sidebarGrip,1);Place(this,shade,2);
     picker.Child=BuildPicker();Place(this,picker,0);
     shade.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;OpenPicker(false);};
     sidebarGrip.Cursor=Cursors.SizeWE;legendGrip.Cursor=Cursors.SizeNS;
     // GridSplitter updates the fixed GridLength before the next layout pass.
     // ActualWidth / ActualHeight still refer to the old layout here.
     void RememberSize(bool side){
       var size=side?ColumnDefinitions[0].Width:body.RowDefinitions[2].Height;
       if(!size.IsAbsolute||size.Value<=0)return;
       if(side)settings.Width=size.Value;else settings.Legend=size.Value;
       Save();
     }
     sidebarGrip.DragCompleted+=(_,e)=>{if(!e.Canceled)RememberSize(true);};
     legendGrip.DragCompleted+=(_,e)=>{if(!e.Canceled)RememberSize(false);};
     sidebarGrip.KeyUp+=(_,e)=>{if(e.Key is Key.Left or Key.Right)RememberSize(true);};
     legendGrip.KeyUp+=(_,e)=>{if(e.Key is Key.Up or Key.Down)RememberSize(false);};
     sidebarGrip.ToolTip="拖动改变选择区宽度";legendGrip.ToolTip="拖动改变读数表高度";
     SizeChanged+=(_,e)=>ArrangePanes(e.NewSize.Width,e.NewSize.Height);
     body.SizeChanged+=(_,_)=>Toolbar();
     Loaded+=(_,_)=>{ArrangePanes(ActualWidth,ActualHeight);Toolbar();};
     Toolbar();
   }
   void Save(){w.SaveWorkspace();}
   internal void ShowResult(J data,int tick,bool seek){
     if(!ReferenceEquals(report,data)){
       report=data;
       book=w.ReportCurves(data);
       frame.Maximum=book.End;
       var n=book.Samples;
       sample.Text=n<=1?"时间轴样本":$"时间轴样本  /  统计 {n} 次";
       sample.ToolTip="逐帧曲线与战斗时间轴取同一次模拟。全程统计以虚线表示。";
       chosen.Clear();lines.Clear();
       if(settings.Lines==null)foreach(var t in Energy())Add(t);
       foreach(var pin in settings.Lines??[]){
         if(pin==null||string.IsNullOrWhiteSpace(pin.Id)||chosen.ContainsKey(pin.Id))continue;
         var item=book.Find(pin.Id);
         string color=Regex.IsMatch(pin.Color??"",@"^#[0-9A-Fa-f]{6}$")?pin.Color:FreeColor();
         var info=pin with{Caption=item?.Caption??pin.Caption??pin.Id,Color=color};
         var l=new CurveLine(book,item,info);lines.Add(l);chosen.Add(l.Id,l);
       }
       StartPicker();
       plot.PointAt(tick,false);SelectionChanged(true);
     }else plot.PointAt(tick,seek||tick!=plot.Current);
     ShowValues();
   }
   IEnumerable<CurveItem> Energy()=>book.Items.Where(x=>x.Area=="role"&&x.Name=="元素能量");
   string FreeColor(int actor=-1){
     if(actor>=0&&actor<book.Colors.Length&&!lines.Any(l=>l.Color==book.Colors[actor]))
       return book.Colors[actor];
     // Two team members can share the same element. Keep their traces apart.
     static int Distance(string a,string b){
       int Part(int i)=>Convert.ToInt32(a.Substring(i,2),16)-Convert.ToInt32(b.Substring(i,2),16);
       return Part(1)*Part(1)+Part(3)*Part(3)+Part(5)*Part(5);
     }
     var colors=lines.Select(l=>l.Color).ToHashSet(StringComparer.OrdinalIgnoreCase);
     foreach(var hue in Swatches)
       if(colors.All(c=>Distance(c,hue)>7200)&&book.Colors.All(c=>Distance(c,hue)>7200))return hue;
     foreach(var hue in Swatches)if(!colors.Contains(hue))return hue;
     for(int j=1;;j++){
       double a=j*2.39996323;
       int Wave(double k)=>(int)(176+73*Math.Cos(a+k*2*Math.PI/3));
       string c=$"#{Wave(0):X2}{Wave(1):X2}{Wave(2):X2}";
       if(!colors.Contains(c))return c;
     }
   }
   void Add(CurveItem t){
     if(t==null||chosen.ContainsKey(t.Id))return;
     var l=new CurveLine(book,t,new(t.Id,t.Caption,FreeColor(t.Who)));
     chosen.Add(t.Id,l);lines.Add(l);
   }
   void Unpin(string id){if(chosen.Remove(id,out var v))lines.Remove(v);}
   internal void SelectItems(IEnumerable<CurveItem> items){
     var group=items.Where(i=>i!=null).DistinctBy(x=>x.Id).ToArray();
     bool all=group.All(t=>chosen.ContainsKey(t.Id));
     foreach(var t in group)if(all)Unpin(t.Id);else Add(t);
     SelectionChanged();
   }
   internal void ReplaceLines(IEnumerable<CurveItem> items){
     lines.Clear();chosen.Clear();foreach(var t in items)Add(t);
     SelectionChanged();
   }
   internal void Hide(CurveLine l){
     if(l.Item==null)return;
     l.Pin=l.Pin with{Hidden=!l.Pin.Hidden};SelectionChanged();
   }
   internal void Remove(string id){Unpin(id);SelectionChanged();}
   void SelectionChanged(bool reset=false){
     settings.Lines=lines.Where(x=>!x.Id.StartsWith("trial:",StringComparison.Ordinal)).Select(x=>x.Pin).ToList();
     plot.Bind(lines,book.End,reset);
     choose.Content=(widthClass<1?"选数据":"选择数据")+"  "+lines.Count;
     export.IsEnabled=lines.Any(l=>l.Visible);
     RefreshPicker(reset);FillLegend();
     if(!reset)Save();
   }
   void ShowValues(){
     if(!frame.Interacting)frame.Text=plot.Current.ToString();
     stamp.Text=$"{plot.Current/60d:0.0000} s";
     UpdateNumbers();
   }
   void SyncRange(){
     extent.Text="F"+plot.First+" — "+plot.Last;
     extent.ToolTip=$"显示区间  {plot.First/60d:0.####} 到 {plot.Last/60d:0.####} 秒，共 {plot.Last-plot.First+1} 帧";
     UpdateNumbers();
   }
   internal void ToggleSidebar()=>OpenPicker(!PickerOn);
   void OpenPicker(bool on){
     if(small)floatOpen=on;
     else{settings.Collapsed=!on;Save();}
     ArrangePanes(ActualWidth,ActualHeight);
     if(!on)plot.Focus();
   }
   bool PickerOn=>small?floatOpen:!settings.Collapsed;
   void ArrangePanes(double width,double height){
     AdjustFilters(height);
     bool narrow=width<805;
     if(small!=narrow){small=narrow;floatOpen=false;}
     bool inline=!small&&!settings.Collapsed;
     var side=ColumnDefinitions[0];side.MinWidth=inline?300:0;
     side.MaxWidth=inline?Math.Max(300,Math.Min(720,width-414)):0;
     side.Width=new GridLength(inline?Math.Clamp(settings.Width,side.MinWidth,side.MaxWidth):0);
     ColumnDefinitions[1].Width=new GridLength(inline?5:0);
     ColumnDefinitions[2].MinWidth=inline?390:0;
     sidebarGrip.Visibility=inline?Visibility.Visible:Visibility.Collapsed;
     SetColumn(picker,small?2:0);
     picker.HorizontalAlignment=small?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
     picker.Width=small?Math.Min(width,Math.Max(344,settings.Width)):double.NaN;
     picker.Visibility=PickerOn?Visibility.Visible:Visibility.Collapsed;
     shade.Visibility=small&&floatOpen?Visibility.Visible:Visibility.Collapsed;
     pickerClose.Content=small?"完成":"收起";
     var leg=body.RowDefinitions[2];
     var max=Math.Max(0,height-169);
     leg.MinHeight=Math.Min(max,55);leg.MaxHeight=max;
     leg.Height=new GridLength(Math.Clamp(settings.Legend,leg.MinHeight,max));
     body.RowDefinitions[1].Height=new GridLength(max>0?5:0);
     body.RowDefinitions[0].MinHeight=Math.Min(164,Math.Max(0,height-5-leg.MinHeight));
     if(choose!=null)choose.Visibility=inline?Visibility.Collapsed:Visibility.Visible;
   }
   internal void Mode(string mode){
     plot.Mode=settings.Scale=mode;
     plot.Rebuild();Toolbar(true);Save();
   }
   internal void TimeUnit(bool seconds){
     plot.Seconds=settings.Seconds=seconds;
     plot.Rebuild();Toolbar(true);Save();
   }
   void Toolbar(bool force=false){
     double avail=body.ActualWidth;
     int size=avail>=825?4:avail>=660?3:avail>=532?2:avail>=423?1:0;
     if(!force&&size==widthClass)return;
     widthClass=size;
     controls.Child=null;readBar.Child=null;
     // The text fields are reused. Remove them before rebuilding compact rows.
     foreach(FrameworkElement e in new FrameworkElement[]{frame,stamp,sample,extent})
       if(e.Parent is Panel p)p.Children.Remove(e);
     choose=Chip((size<1?"选数据":"选择数据")+"  "+lines.Count,()=>OpenPicker(true),true,"勾选曲线   T 收放选择栏   Ctrl + F 搜索");
     choose.Visibility=!small&&!settings.Collapsed?Visibility.Collapsed:Visibility.Visible;
     export=Chip("导出 CSV",Export,false,"导出当前可见曲线，可选显示区间或全部帧");export.IsEnabled=lines.Any(l=>l.Visible);
     var last=Chip("秒",()=>TimeUnit(true),plot.Seconds);
     var ticks=Chip("帧",()=>TimeUnit(false),!plot.Seconds);
     var modes=Row(Chip(size==0?"分图":"按单位",()=>Mode("units"),plot.Mode=="units","相同单位放在同一坐标系"),
        Chip("叠加",()=>Mode("overlay"),plot.Mode=="overlay","所有曲线共享纵轴"),
        Chip("归一化",()=>Mode("relative"),plot.Mode=="relative","按可见区间分别缩放到 0 至 100%，表格仍显示原值。常量居中。"));
     var fit=Chip("全览",plot.Fit,false,"恢复完整时间范围   双击图表");
     var tools=Wrap(choose,modes,Row(last,ticks));
     if(size>=2)tools.Children.Add(Row(Chip("−",()=>Zoom(1.6)),Chip("＋",()=>Zoom(.625))));
     tools.Children.Add(fit);
     if(size>=4){sample.Margin=M(10,2);tools.Children.Add(sample);}
     tools.Children.Add(export);
     controls.Child=Block(tools,PanelBg,2);
     anchor=Chip("",()=>plot.Mark(plot.Reference>=0?-1:plot.Current));
     var read=Row(T("F",Dim,12),frame);
     if(size>=1)read.Children.Insert(0,Chip("‹",()=>w.Seek(plot.Current-1),false,"上一帧"));
     if(size>=1)read.Children.Add(Chip("›",()=>w.Seek(plot.Current+1),false,"下一帧"));
     if(size>=1)read.Children.Add(stamp);
     read.Children.Add(anchor);
     if(size>=2)read.Children.Add(extent);
     string hint="单击定位    Shift 单击对照    滚轮缩放    Ctrl 拖选    右键平移";
     var help=T(size>=3?hint:"操作 ?",Dim,11);help.ToolTip=hint+"\n双击全览    Shift 滚轮上下移动    左右键逐帧";
     help.TextAlignment=TextAlignment.Right;
     var strip=Docked(help,left:read);strip.Background=B("#20252B");
     readBar.Child=strip;
     SyncLegend();
   }
   void Zoom(double factor){
     int f=plot.Current;
     if(f<plot.First||f>plot.Last)f=(plot.First+plot.Last)/2;
     plot.Zoom(f,factor);
   }
   internal bool HandleKey(KeyEventArgs e){
     if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){
       if(ActualHeight<320&&filterActive){foldFilters=true;AdjustFilters(ActualHeight);}
       OpenPicker(true);search.Focus();search.SelectAll();
     }else if(e.Key==Key.Escape){
       if(search.IsKeyboardFocusWithin&&search.Text.Length>0)search.Clear();
       else if(ActualHeight<320&&filterActive&&!foldFilters){foldFilters=true;AdjustFilters(ActualHeight);}
       else if(small&&floatOpen)OpenPicker(false);
       else if(plot.Reference>=0)plot.Mark(-1);
       else return false;
     }else if(Keyboard.FocusedElement is not TextBoxBase&&Keyboard.Modifiers==ModifierKeys.None&&e.Key==Key.Home)plot.Fit();
     else return false;
     e.Handled=true;return true;
   }
   void Export(){
     void Write(int first,int last){
       var dialog=new Microsoft.Win32.SaveFileDialog{Title="导出可见曲线",Filter="CSV 文件|*.csv",FileName=$"数据曲线-F{first}-F{last}.csv"};
       if(dialog.ShowDialog(w)!=true)return;
       try{
         using(var writer=new StreamWriter(dialog.FileName,false,new UTF8Encoding(true)))
           CurveCsv.Write(writer,lines,first,last);
         w.hint.Text=$"已导出 {lines.Count(l=>l.Visible)} 条曲线，共 {last-first+1} 帧";
       }catch(Exception e){Warn("曲线导出失败\n"+e.Message);}
     }
     if(plot.First==0&&plot.Last==plot.End){Write(0,plot.End);return;}
     var pop=new Popup{StaysOpen=false,PlacementTarget=export,Placement=PlacementMode.Bottom};
     pop.Child=Block(Col(Chip($"当前区间   F{plot.First} — F{plot.Last}",()=>{pop.IsOpen=false;Write(plot.First,plot.Last);}),
       Chip($"全部帧   F0 — F{plot.End}",()=>{pop.IsOpen=false;Write(0,plot.End);})),Back,4);
     pop.IsOpen=true;
   }
 }
}
