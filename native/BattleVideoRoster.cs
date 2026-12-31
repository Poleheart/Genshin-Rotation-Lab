using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Frame=Rotation.BattleVideoReader.Frame;

namespace Rotation;

// Only compare the fixed Chinese name rows with the *whole* supported
// catalogue. Never select a different character just because one is absent
// from the selected inventory. Keep no frame pixels or font files.
internal sealed partial class BattleVideoRoster {
 const int N=10,Cell=40;
 internal readonly record struct Readout(string Name,double Score,double Margin,bool Meter);
 internal sealed record Pick(string Name,int Frames,int FirstMs,bool Party,bool Meter);
 readonly Dictionary<char,double[]> glyphs=new();
 readonly Dictionary<int,string[]> words;
 readonly List<(int Ms,Readout Hit)>[] votes=[[],[],[],[]];
 readonly BattleVideoViewport viewport=new();
 // Draw once on the WPF thread. The worker only uses numeric descriptors.
 internal BattleVideoRoster(IEnumerable<string> labels){
  var names=labels.Where(s=>s is {Length:>=2 and <=5}&&s.All(c=>c is >='\u3400' and <='\u9fff'))
   .GroupBy(s=>s,StringComparer.Ordinal).Where(g=>g.Count()==1).Select(g=>g.Key).ToArray();
  words=names.GroupBy(n=>n.Length).ToDictionary(g=>g.Key,g=>g.ToArray());
  if(names.Length==0)return;
  var letters=names.SelectMany(n=>n).Concat(DummyLetters).Distinct().ToArray();
  var face=new Typeface(new FontFamily("Microsoft YaHei"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
  if(!face.TryGetGlyphTypeface(out var font))return;
  int columns=16,width=Cell*columns,height=Cell*((letters.Length+columns-1)/columns);
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){
   for(int i=0;i<letters.Length;i++){
    if(!font.CharacterToGlyphMap.TryGetValue(letters[i],out ushort index)||index==0)continue;
    var outline=font.GetGlyphOutline(index,Cell,Cell);
    var rect=outline.Bounds;
    if(rect.IsEmpty||rect.Width<=0||rect.Height<=0)continue;
    var matrix=Matrix.Identity;
    matrix.Translate(-rect.X,-rect.Y);
    matrix.Scale((Cell-2)/rect.Width,(Cell-2)/rect.Height);
    matrix.Translate(i%columns*Cell+1,i/columns*Cell+1);
    dc.PushTransform(new MatrixTransform(matrix));
    dc.DrawGeometry(Brushes.White,null,outline);
    dc.Pop();
   }
  }
  var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
  image.Render(visual);
  var rgba=new byte[width*height*4];image.CopyPixels(rgba,width*4,0);
  var cell=new byte[Cell*Cell];
  for(int i=0;i<letters.Length;i++){
   int p=i/columns*Cell*width+i%columns*Cell;
   for(int y=0;y<Cell;y++)for(int x=0;x<Cell;x++)cell[y*Cell+x]=rgba[(p+y*width+x)*4+3];
   if(Describe(cell,Cell) is {} values)glyphs.Add(letters[i],values);
  }
 }
 static double[] Describe(ReadOnlySpan<byte> pixels,int side){
  int left=side,top=side,right=-1,bottom=-1,count=0;
  for(int y=0;y<side;y++)for(int x=0;x<side;x++){
   if(pixels[y*side+x]<124)continue;
   count++;
   left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);
  }
  if(count<side*side*.10||count>side*side*.66||right-left<side*.52||bottom-top<side*.54)return null;
  int w=right-left+1,h=bottom-top+1;
  var d=new double[N*N];
  // Integrate the fractional overlap with each cell. Thresholded block
  // sampling aliases thin strokes on 720p captures.
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   int ink=pixels[(y+top)*side+x+left];if(ink==0)continue;
   int x0=x*N,x1=x0+N,y0=y*N,y1=y0+N;
   for(int v=y0/h;v*h<y1;v++)for(int u=x0/w;u*w<x1;u++)
    d[v*N+u]+=ink*(Math.Min(x1,(u+1)*w)-Math.Max(x0,u*w))*(Math.Min(y1,(v+1)*h)-Math.Max(y0,v*h));
  }
  double mean=d.Average(),r=0;
  for(int i=0;i<d.Length;i++){d[i]-=mean;r+=d[i]*d[i];}
  if(r<=0)return null;
  double norm=Math.Sqrt(r);
  for(int i=0;i<d.Length;i++)d[i]/=norm;
  return d;
 }
 static double Dot(double[] a,double[] b){
  double v=0;for(int k=0;k<a.Length;k++)v+=a[k]*b[k];
  return v;
 }
 Readout Match(Frame f,int slot,bool active,bool meter,bool raised){
  double scale=f.Height/1440d;
  int side=meter?32:28;
  double right=meter?182.5:active?2313.5:2348.5;
  double cy=meter?373+(slot-1)*38.4:(active?488.5:478.5)+(slot-2)*121.68-(raised?20:0);
  double anchor=meter?right*scale:f.Width-(2560-right)*scale;
  Span<byte> cell=stackalloc byte[32*32];
  var input=new List<double[]>(5);
  for(int pos=0;pos<(meter?5:6);pos++){
   int n=0;
   for(int y=0;y<side;y++)for(int x=0;x<side;x++){
    int u=(int)(anchor+(x-side*(pos+1)+.5)*scale),v=(int)((cy+y-side*.5+.5)*scale);
    if(u<0||u>=f.Width)return default;
    var (r,g,b)=f.Color(u,v);
    int lo=Math.Min(r,Math.Min(g,b)),hi=Math.Max(r,Math.Max(g,b));
    byte ink=hi-lo>66?(byte)0:(byte)Math.Clamp((lo-129)*2,0,255);
    cell[y*side+x]=ink;
    if(ink>=124)n++;
   }
   if(n<side*side*.068)break;
   var glyph=Describe(cell,side);
   if(glyph==null)return default;
   input.Add(glyph);
  }
  if(!words.TryGetValue(input.Count,out var candidates))return default;
  double best=-1,runner=-1;string match=null;
  foreach(var name in candidates){
   double total=0,worst=1;
   for(int k=0;k<name.Length;k++){
    if(!glyphs.TryGetValue(name[^(k+1)],out var g)){worst=-10;break;}
    double value=Dot(input[k],g);
    total+=value;worst=Math.Min(worst,value);
   }
   double score=.72*total/name.Length+.28*worst;
   if(score>best){runner=best;best=score;match=name;}
   else if(score>runner)runner=score;
  }
  return new(match,best,best-runner,meter);
 }
 internal void Observe(Frame raw){
  var f=viewport.Locate(raw,4);
  if(f.Height<700||Math.Abs(f.Width/(double)f.Height-16d/9)>.014||glyphs.Count==0)return;
  int active=BattleVideoHud.Observe(f,4).Slot;
  if(active==0)return;
  ObserveDummy(f);
  for(int slot=1;slot<=4;slot++){
   void Vote(Readout v){
    if(v.Name!=null&&v.Score>=.48&&v.Margin>=.15)votes[slot-1].Add((f.Ms,v));
   }
   if(BattleVideoMeter.Visible(f,slot))Vote(Match(f,slot,false,true,false));
   Vote(Match(f,slot,slot==active,false,false));
   Vote(Match(f,slot,slot==active,false,true));
  }
 }
 internal Pick[] Result()=>Decide(votes);
 internal static Pick[] Decide(List<(int Ms,Readout Hit)>[] votes){
  var best=new Pick[4];
  for(int i=0;i<4;i++){
   var names=votes[i].GroupBy(a=>a.Hit.Name).Select(group=>new {
    Name=group.Key,Times=group.Select(g=>g.Ms).Distinct().Order().ToArray(),
    Party=group.Any(x=>!x.Hit.Meter),Meter=group.Any(x=>x.Hit.Meter)
   }).OrderByDescending(x=>x.Times.Length).ToArray();
   if(names.Length==0||names.Length>1&&names[1].Times.Length>=2)continue;
   var winner=names[0];
   if(winner.Times.Length<3||winner.Times[^1]-winner.Times[0]<250)continue;
   best[i]=new(winner.Name,winner.Times.Length,winner.Times[0],winner.Party,winner.Meter);
  }
  return best.Select(p=>p!=null&&best.Count(n=>n?.Name==p.Name)==1?p:null).ToArray();
 }
 internal Pick[] Read(string file,int start,int end,CancellationToken token){
  BattleVideoReader.Read(file,start,Math.Min(end,start+8000),204,Observe,token);
  return Result();
 }
}
