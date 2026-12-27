namespace Rotation;
partial class MainWin {
 sealed partial class DebugPane {
   internal BlueprintPane GraphView;
   internal string MarkedBlock;
   internal void SelectSource(TraceRow from,string node,string port="",string block=""){
     var candidates=Run.Rows.Where(x=>x.Asset==from.Asset&&
       (block!=""?x.EventBlock==block&&x.Kind=="timeline":
         SameScope(from,x)&&(x.NodeId==node||x.Call==node)&&x.HasPort(port))).ToList();
     if(candidates.Count==0){
       string text=(block==""?node:block)+(port!=""?" · "+port:"")+"    "+Run.Absent(from.Frame);
       notice.Text=text;notice.ToolTip=text;
       sourceHint.Text=text;sourceHint.ToolTip=text;sourceHint.Foreground=B(Gold);return;
     }
     var sorted=candidates.OrderBy(x=>x.Hit==from.Hit&&from.Hit>0?0:x.Event==from.Event?1:x.Frame==from.Frame?2:x.Cast==from.Cast&&from.Cast!=""?3:4)
       .ThenBy(x=>Math.Abs(x.Seq-from.Seq));
     var found=sorted.First();
     w.GoTrace(found,found.Frame==from.Frame?"已定位本帧记录":"F"+from.Frame+" "+Run.Absent(from.Frame)+"，已定位至 F"+found.Frame);
   }
   static bool SameScope(TraceRow anchor,TraceRow row){
     if(anchor.Asset=="rule")return row.GroupId==anchor.GroupId;
     if(anchor.GroupId!=""&&anchor.GroupId!=row.GroupId)return false;
     return anchor.Call==""||anchor.Call==row.Call;
   }
   readonly TextBlock sourceHint=T("",Dim,11);
   void SourceView(TraceRow row){
     GraphView=null;MarkedBlock="";
     var run=Run;
     var anchor=row;
     if(row.Source==null&&row.Asset!="rule"&&!row.BuiltIn){
       var linked=Run.Chain(row).FirstOrDefault(r=>r.Source!=null||r.Asset=="rule"||r.BuiltIn);
       if(linked!=null)anchor=linked;
     }
     var src=anchor.Source;
     if(anchor.BuiltIn){NativeView(row,anchor);return;}
     var doc=anchor.Asset=="rule"?run.Sources.RuleDoc(anchor.GroupId):src?.Graph(anchor.Location);
     string focus=anchor.NodeId;
     if(src?.Document!=null&&anchor.EventBlock!=""&&anchor.Kind=="timeline"){
       var sub=src.Document.Groups.FirstOrDefault(g=>g.Id==anchor.Group);
       var child=run.At(anchor.Frame).FirstOrDefault(x=>x.Asset==anchor.Asset&&x.EventBlock==anchor.EventBlock&&x.Kind!="timeline"&&x.NodeId!="");
       if(sub!=null){doc=src.Graph(new("",null,null,sub.Id,anchor.EventBlock));focus=child?.NodeId??"";}
       else if(child!=null){doc=src.Graph(child.Location);focus=child.NodeId;}
     }
     var tracks=src?.Document?.Tracks;
     if(doc==null||anchor.Location==null&&anchor.Asset!="rule"&&anchor.EventBlock==""){
       inspect.Child=infoScroll;
       Add(T(anchor.Desc,White,16,true),Para(src?.Reason is {Length:>0} why?why:"这条记录没有可定位的蓝图节点。",Gold));
       if(src!=null){
         Fact("执行来源",src.Label);
         if(src.Document==null)Add(Btn("匹配源图或发布包…",()=>MatchFile(src)));
       }
       if(anchor.Path!="")Fact("编译路径",anchor.Path);
       if(anchor.Note!="")Add(Para(anchor.Note));
       Heading("关联指令");
       foreach(var x in Run.Chain(row).Take(10))Add(Ref(x));
       foreach(var x in run.Events[row.Event].Where(x=>x.Seq!=row.Seq&&x.Source!=null).Take(10))Add(Ref(x));
       return;
     }
     var title=T((anchor.Asset=="rule"?"战斗规则":src.Label)+"   /   "+doc.Name,Blue,13,true);
     title.ToolTip=title.Text;
     var top=Col(Docked(title,right:T("只读",Dim,11)),
        Para($"F{anchor.Frame}   #{anchor.Seq}    {anchor.Desc}    {anchor.Result}"+(anchor.Socket==""?"":"   ·   "+anchor.Socket),Green));
     if(src?.Overrides is {Count:>0} inputs){
       string Binding(J v){
         var suffix=v["unit"].Str()=="percent"?"%":"";
         return $"{v["name"]}  {v["value"]}{suffix}（源图默认 {v["default"]}{suffix}）";
       }
       var text="本次绑定    "+string.Join("    ·    ",inputs.Select(Binding));
       var note=T(text,Gold,12,true);
       note.ToolTip=text;note.TextTrimming=TextTrimming.CharacterEllipsis;
       top.Children.Add(note);
     }
     if(anchor.EventBlock!=""){
       MarkedBlock=anchor.EventBlock;
       top.Children.Add(T("事件块    "+run.BlockName(anchor)+"    ·    局部 F"+anchor.Local,Gold,12,true));
     }
     if(tracks?.Count>0&&anchor.EventBlock!="")top.Children.Add(TimelineStrip(anchor,tracks));
     var available=run.At(anchor.Frame).Where(x=>x.Asset==anchor.Asset&&SameScope(anchor,x)&&x.Seq<=anchor.Seq&&
       (anchor.Hit>0?x.Hit==anchor.Hit:anchor.Cast!=""?x.Cast==anchor.Cast:x.Event==anchor.Event)&&
       (anchor.Instance==0||x.Instance==0||x.Instance==anchor.Instance)).ToLookup(x=>x.NodeId);
     string Read(string id){
       var value=available[id].LastOrDefault(x=>x.Value.HasValue||x.After.HasValue);
       return value?.Result??run.Absent(anchor.Frame);
     }
     var pane=new BlueprintPane(w,doc,focus,anchor.Socket,Read,(n,p)=>SelectSource(anchor,n,p));
     GraphView=pane;
     var footer=Col();
     // sourceHint cannot have two visual parents when stepping.
     if(sourceHint.Parent is Panel old)old.Children.Remove(sourceHint);
     sourceHint.Text=anchor.Path!=""?anchor.Path:"点击节点可回到对应执行记录";
     sourceHint.ToolTip=sourceHint.Text;sourceHint.Foreground=B(Dim);footer.Children.Add(sourceHint);
     var buttons=Wrap(Btn("适应",pane.FitView),Btn("本帧指令",()=>Scope(1)),Btn("查看日志",()=>Show(0)));
     if(anchor.EventBlock!=""&&anchor.Kind!="timeline")buttons.Children.Add(Btn("定位事件块",()=>SelectSource(anchor,"","",anchor.EventBlock)));
     if(anchor.Cause!=0)Link(buttons,"写入来源",anchor.Cause);
     footer.Children.Add(buttons);
     inspect.Child=Docked(pane,top,footer);
   }
   void MatchFile(TraceSource src){
     var dlg=new Microsoft.Win32.OpenFileDialog{Filter="蓝图、装备或角色包|*.json"};
     if(dlg.ShowDialog(w)!=true)return;
     try{
       var doc=J.Parse(File.ReadAllText(dlg.FileName));
       if(doc["format"].Str()==Blueprint.Format)src.Match(Blueprint.Parse(doc.ToJsonString()));
       else Run.Sources.Inspect(doc);
       foreach(var r in Run.Rows)Run.Locate(r);
       w.ChangePoints();
       w.GoTrace(RowNow,src.Document!=null?"源图与本次执行程序一致":src.Reason);
     }catch(Exception e){Warn(e.Message);}
   }
   UIElement TimelineStrip(TraceRow row,List<TimelineTrack> tracks){
     var lanes=tracks.Where(x=>x.Events.Count!=0).OrderByDescending(x=>x.Events.Any(e=>e.Id==row.EventBlock)).ToArray();
     int focus=row.Local??0;
     var canvas=new Canvas{Height=lanes.Length*30+26,Background=B(Back),ClipToBounds=true};
     void At(FrameworkElement child,double x,double y){Canvas.SetLeft(child,x);Canvas.SetTop(child,y);canvas.Children.Add(child);}
     void Draw(){
       double width=canvas.ActualWidth;if(width<40)return;
       canvas.Children.Clear();
       double label=Math.Clamp(width*.2,65,132);
       int end=Math.Max(60,Math.Max(focus,lanes.SelectMany(x=>x.Events).Max(x=>x.Frame+Math.Max(1,x.Duration)))+8);
       double scale=Math.Max(1,width-label-8)/end;
       int step=Math.Max(10,(int)Math.Ceiling(60/scale/10)*10);
       for(int f=0;f<=end;f+=step){
         At(new Border{Height=canvas.Height,Width=1,Background=B(Line)},label+f*scale,0);
         At(T("F"+f,Dim,10),label+f*scale,0);
       }
       for(int i=0;i<lanes.Length;i++){
         var track=lanes[i];double y=23+i*30;
         var title=T(track.Name,Dim,11);title.Width=label-9;title.ToolTip=track.Name;At(title,0,y);
         foreach(var clip in track.Events.OrderBy(e=>e.Id==row.EventBlock)){
           bool active=clip.Id==row.EventBlock;
           var block=Btn("",()=>SelectSource(row,"","",clip.Id),false,$"{track.Name}  ·  {clip.Name}   F{clip.Frame}   {clip.Duration} 帧");
           block.Padding=M(0,0);block.Margin=M(0,0);
           block.Background=B(active?"#326D5E":track.Disabled?"#4B4B50":"#3D536F");
           block.BorderBrush=B(active?Green:Line);block.BorderThickness=new(active?2:1);
           block.Height=25;block.Width=Math.Max(7,Math.Max(1,clip.Duration)*scale);
           if(block.Width>40)block.Content=T(clip.Name,White,11);
           At(block,label+scale*clip.Frame,y);
         }
       }
       At(new Border{Height=canvas.Height,Width=2,Background=B(Gold),IsHitTestVisible=false},label+focus*scale,0);
     }
     canvas.SizeChanged+=(_,_)=>Draw();
     var holder=Scroll(canvas);holder.MaxHeight=126;return holder;
   }
   void NativeView(TraceRow row,TraceRow anchor){
     inspect.Child=infoScroll;
     Add(T("原生执行事件   ·   "+anchor.Desc,White,15,true),
       Para($"F{row.Frame}   #{anchor.Seq}    "+anchor.NodeId+"    "+anchor.Result,Green),
       Para("此处由原生模组处理。以下按实际执行顺序显示事件，可点击回看。"));
     if(anchor.Note!="")Add(Para(anchor.Note,Gold));
     var nav=Wrap();Link(nav,"父事件",anchor.Parent);Link(nav,"上次写入",anchor.Cause);
     if(anchor.Resource){nav.Children.Add(Btn("草露与幻戏",()=>Scope(6)));nav.Children.Add(Btn("查看生成进度",()=>Scope(14)));}Add(nav);
     MarkedBlock=anchor.NodeId;
     if(anchor.Cast!=""){
       Heading("本次施放    "+anchor.Cast);
       foreach(var x in Run.Rows.Where(x=>x.Cast==anchor.Cast&&x.Kind is "action" or "decision" or "consume" or "write" or "reset" or "gain").Take(32))
         Add(Ref(x));
     }
     Heading("战斗帧 F"+row.Frame);
     foreach(var x in Run.At(row.Frame).Where(x=>x.Resource||x.Mutation||x==row).Take(48))Add(Ref(x));
   }
 }
}
