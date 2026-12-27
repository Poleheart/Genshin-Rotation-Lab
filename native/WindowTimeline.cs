using System.Windows.Shapes;

namespace Rotation;

// Read-only projections. An authored cue can be moved, an interval derived
// from a node must be edited at its source. Never invent a frame for a branch.
sealed record WindowInterval(BlueprintNode Setting,string Name,int? First,int? Duration,int? Step){
 internal int? End=>First+Duration;
 internal string Range=>End.HasValue?$"相对 {First} – {End-1}":"动态时段";
 internal string Detail=>End.HasValue?$"{Range}  ·  {Duration} 帧  ·  "+(Step.HasValue?$"每 {Step} 帧检查":"步长由连线决定"):
    "起手、延迟或持续时间由执行流和连线决定，模拟后可在二维战场核对。";
 internal static List<WindowInterval> From(BlueprintDoc d){
  var results=new List<WindowInterval>();
  var settings=d.Nodes.Where(n=>n.Type=="skillSweep"&&!n.Muted).ToList();
  if(settings.Count==0)return results;
  var nodes=d.Nodes.DistinctBy(n=>n.Id).ToDictionary(n=>n.Id);
  var sources=d.Links.Where(l=>l.To!=null&&l.From!=null).ToLookup(l=>(l.To.Node,l.To.Port));
  int? Value(BlueprintNode q,string port,int fallback,int lo){
   var links=sources[(q.Id,port)];
   if(!links.Any())return fallback>=lo&&fallback<=3600?fallback:null;
   if(links.Count()!=1||nodes.GetValueOrDefault(links.First().From.Node) is not {Type:"constant",Muted:false} v)return null;
   double x=v.Unit=="percent"?v.Value/100:v.Value;
   return x>=lo&&x<=3600&&x==Math.Truncate(x)?(int)x:null;
  }
  int? Launch(BlueprintNode n){
   int offset=0;
   for(int depth=0;depth<64;depth++){
    var links=sources[(n.Id,"in")];
    if(links.Count()!=1)return null;
    var from=links.First().From;
    n=nodes.GetValueOrDefault(from.Node);
    if(n==null||n.Muted)return null;
    if(n.Type=="skillEntry"&&n.Event=="begin")return offset;
    if(n.Type=="skillSequence")continue;
    if(n.Type=="skillDelay"&&from.Port=="then")continue;
    if(n.Type=="skillDelay"&&from.Port=="due"&&n.Text=="independent"&&Value(n,"delay",n.Num,1) is int v){
     offset+=v;
     if(offset>36000)return null;
     continue;
    }
    return null;
   }
   return null;
  }
  foreach(var n in settings){
   foreach(var l in d.Links.Where(l=>l.From?.Node==n.Id&&l.From.Port=="setting"&&l.To?.Port=="flight")){
    if(nodes.GetValueOrDefault(l.To.Node) is not {Type:"skillLaunch",Muted:false} target)continue;
    results.Add(new(n,target.Name,Launch(target)+Value(n,"delay",n.Delay,0),
      Value(n,"windowDuration",n.Duration,1),Value(n,"windowStep",n.Num,1)));
   }
  }
  return results;
 }
}

sealed partial class BlueprintPane {
 internal void LocateInterval(WindowInterval segment){
  if(!SplitVisible)SetTimeline(false);
  UpdateLayout();timelineFocus=false;SelectNode(segment.Setting.Id);
  Tell(segment.Detail,Blue);
 }
 void DrawIntervals(List<WindowInterval> windows,double width){
  int lane=s.Doc.Tracks.Count;
  foreach(var mark in windows){
   double y=TlHeader+4+(lane++)*TlRow;
   var hint=mark.Name+(mark.End.HasValue?$" · 绝对 F{castStart+mark.First} 至 F{castStart+mark.End-1}":"")+"\n"+mark.Detail+"\n点击定位扫动设置，拖动时间轴不会修改自动推导的区间。";
   var header=Btn("↗  扫动 · "+mark.Name,()=>LocateInterval(mark),false,hint);
   header.HorizontalContentAlignment=HorizontalAlignment.Left;
   header.Height=TlRow-2;header.Margin=M(1,1);tlHeaders.Children.Add(header);
   var laneBody=new Rectangle{Width=width,Height=TlRow,Fill=B("#202C32")};
   Canvas.SetTop(laneBody,y);tlCanvas.Children.Add(laneBody);
   if(mark.End.HasValue){
    double x=FrameX(mark.First.Value);
    var band=new Border{Background=B("#276F72"),BorderBrush=B("#67D9C2"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(2),
      Height=TlRow-8,Width=Math.Max(2,mark.Duration.Value*tlPx),ToolTip=hint,Cursor=Cursors.Hand};
    band.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;LocateInterval(mark);};
    Canvas.SetLeft(band,x);Canvas.SetTop(band,y+4);Panel.SetZIndex(band,2);tlCanvas.Children.Add(band);
    if(mark.Step is int step&&step*tlPx>=5&&mark.Duration/step<300)
     for(int f=mark.First.Value+step;f<mark.End;f+=step){
      var tick=new Rectangle{Width=1,Height=TlRow-13,Fill=B("#539493"),IsHitTestVisible=false};
      Canvas.SetLeft(tick,FrameX(f));Canvas.SetTop(tick,y+6);Panel.SetZIndex(tick,3);tlCanvas.Children.Add(tick);
     }
   }
   var text=T(mark.End.HasValue?mark.Range:"动态时段 · 模拟后查看",mark.End.HasValue?White:Gold,11);
   text.ToolTip=hint;text.Cursor=Cursors.Hand;
   text.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;LocateInterval(mark);};
   double labelAt=mark.End is int end?(mark.Duration*tlPx>=130?FrameX(mark.First.Value)+6:FrameX(end)+6):12;
   Canvas.SetLeft(text,labelAt);Canvas.SetTop(text,y+6);Panel.SetZIndex(text,4);tlCanvas.Children.Add(text);
  }
 }
}
