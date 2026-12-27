namespace Rotation;

sealed partial class BlueprintPane {
 readonly Func<string,string> replayRead;
 internal string Highlighted=>selected.FirstOrDefault();
 UIElement ReplayValue(BlueprintNode n,int row){
   string id=SocketInterfaces.IsPanel(n)?n.Arguments.ElementAtOrDefault(row)?.Id:
       row==0&&n.Type is "input" or "constant" or "output"?n.Id:null;
   if(id==null)return null;
   var text=T(replayRead(id),Green,11,true);
   text.Width=Math.Clamp(Blueprint.NodeWidth(n)*.4,68,105);text.TextAlignment=TextAlignment.Center;
   text.HorizontalAlignment=HorizontalAlignment.Center;return text;
 }
 // Reuse the live editor's socket registry, group panels, wire routing and
 // geometry. Do not attach editing handlers, autosave or evaluate this graph.
 internal BlueprintPane(MainWin owner,BlueprintDoc source,string node,string port,Func<string,string> read,Action<string,string> pick){
   w=owner;replayRead=read;
   s=new BlueprintSession((RuleCanvas)null);
   var doc=source.Kind=="rules"?source:Blueprint.CopyGraph(source);
   s.Project(doc);
   Background=B(Back);ClipToBounds=true;
   world.RenderTransform=new TransformGroup{Children={scale,shift}};
   world.Width=7200;world.Height=4800;
   world.IsHitTestVisible=false;
   viewport.Child=world;viewport.Background=DottedGrid(world.RenderTransform);viewport.ClipToBounds=true;
   Child=viewport;
   MakeCanvas();DrawLinks();
   string focus=CanvasId(node);
   if(!string.IsNullOrEmpty(focus)&&nodeBox.TryGetValue(focus,out var box)){
     selected.Add(focus);box.BorderBrush=B(Green);
     foreach(var (tag,mark) in sockets)if(tag.NodeId==node&&(port==tag.PortId||port==""||s.Doc.Kind=="rules"&&!tag.Input)){
       mark.Dot.BorderBrush=B(White);mark.Dot.BorderThickness=new Thickness(2);
     }
   }
   foreach(var link in doc.Links)
     if((link.From.Node==node||link.To.Node==node)&&wirePaths.TryGetValue(link.Id,out var path))path.StrokeThickness=3.25;
   void Center(){
     if(!selected.Contains(focus)){Fit();return;}
     scale.ScaleX=scale.ScaleY=Math.Clamp(viewport.ActualWidth/615,.49,1.12);CenterOn(focus);
   }
   Loaded+=(_,_)=>Center();
   viewport.MouseWheel+=(_,e)=>{ZoomAt(ZoomAnchor(e),Preferences.ZoomIn(e.Delta)?1.13:1/1.13);e.Handled=true;};
   Point down=default,start=default;
   bool moved=false;
   viewport.MouseDown+=(_,e)=>{
     if(e.ClickCount==2){Center();e.Handled=true;return;}
     down=e.GetPosition(viewport);start=new(shift.X,shift.Y);moved=false;
     viewport.CaptureMouse();e.Handled=true;
   };
   viewport.MouseMove+=(_,e)=>{
     if(!viewport.IsMouseCaptured)return;
     var delta=e.GetPosition(viewport)-down;
     if(!moved&&delta.Length<3)return;
     moved=true;shift.X=start.X+delta.X;shift.Y=start.Y+delta.Y;
   };
   viewport.MouseUp+=(_,e)=>{
     if(!viewport.IsMouseCaptured)return;
     viewport.ReleaseMouseCapture();e.Handled=true;
     if(moved||e.ChangedButton!=MouseButton.Left)return;
     var pt=e.GetPosition(world);
     if(AtSocket(pt) is {IsNew:false} tag){
       if(tag.Input&&connected.TryGetValue(tag,out var incoming)&&incoming.Count==1)pick(incoming[0].From.Node,incoming[0].From.Port);
       else pick(tag.NodeId,tag.PortId);
       return;
     }
     var n=visibleNodes.Values.LastOrDefault(n=>new Rect(n.X,n.Y,Blueprint.NodeWidth(n),Blueprint.NodeHeight(n)).Contains(pt));
     if(n==null)return;
     if(SocketInterfaces.IsPanel(n)){
       int i=(int)Math.Floor((pt.Y-n.Y-Blueprint.HeaderH-Blueprint.PadY)/Blueprint.RowH);
       if(n.Arguments.ElementAtOrDefault(i) is {} arg)pick(arg.Id,"");
     }else pick(n.Id,"");
   };
 }
}
