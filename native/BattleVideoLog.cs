using Frame=Rotation.BattleVideoReader.Frame;
namespace Rotation;

// Navigation only. The first entry of 近期出伤顺序 is painted independently
// of the cumulative counters. It can be a teammate, a reaction or two hits
// in one update. Nothing here emits an action, an amount or a calibration.
internal sealed class BattleVideoLog {
 internal readonly record struct Turn(int Ms,int PreviousMs,int Width,int Height);
 readonly List<Turn> turns=new();
 // Contrast of short horizontal strokes, sampled on the 1080p reference
 // grid. A global change of brightness is not a new timestamp. No glyph
 // templates, player names or original pixels are retained.
 sealed class Shape(int samples){
  readonly sbyte[] edges=new sbyte[8*samples];
  int norm;
  internal bool Strong(int rms)=>norm>=rms*rms*edges.Length;
  internal double Match(Shape other){
   if(norm==0||other.norm==0)return 0;
   int sum=0;
   for(int i=0;i<edges.Length;i++)sum+=edges[i]*other.edges[i];
   return sum/Math.Sqrt((double)norm*other.norm);
  }
  internal void Read(Frame f,int[] columns,int start,int top){
   int j=0;norm=0;
   for(int row=0;row<8;row++){
    int y=(2*(top+2*row)+1)*f.Height/2160;
    int line=f.Planar?f.LumaRow(y):0;
    for(int i=start;i<start+samples*3;i+=3){
     int x=columns[i],left=columns[i+1],right=columns[i+2];
     int d=f.Planar?2*f.Pixels[line+x]-f.Pixels[line+left]-f.Pixels[line+right]:
      2*Luma(f,x,y)-Luma(f,left,y)-Luma(f,right,y);
     d=Math.Clamp(d,-70,70);
     edges[j++]=(sbyte)d;norm+=d*d;
    }
   }
  }
  static int Luma(Frame f,int x,int y){
   var (r,g,b)=f.Color(x,y);
   return (47*r+157*g+16*b)>>8;
  }
 }
 const int Digits=39,Body=36;
 sealed class Line {
  internal readonly Shape Time=new(Digits),Below=new(Digits),Third=new(Digits),Text=new(Body);
  internal int Ms;
  internal bool Header;
  internal void Read(Frame f,int[] columns,bool header){
   Ms=f.Ms;Header=header;
   Time.Read(f,columns,0,497);
   Below.Read(f,columns,0,520);
   Third.Read(f,columns,0,543);
   Text.Read(f,columns,Digits*3,497);
  }
 }
 readonly int[] columns=new int[(Digits+Body)*3];
 Line a=new(),b=new(),c=new(),d=new(),next=new();
 int count,width,height,last;
 internal void Observe(Frame f){
  if(f.Height<620||Math.Abs(f.Width*9-f.Height*16)>18){count=0;return;}
  if(width!=f.Width||height!=f.Height){
   count=0;width=f.Width;height=f.Height;
   int Col(int x)=>(2*x+1)*height/2160;
   for(int i=0;i<Digits+Body;i++){
    int x=i<Digits?18+2*i:102+3*(i-Digits);
    columns[3*i]=Col(x);columns[3*i+1]=Col(x-2);columns[3*i+2]=Col(x+2);
   }
  }
  if(f.Ms-last is <=0 or >85)count=0;
  last=f.Ms;
  bool header=BattleVideoMeter.LogHeading(f);
  if(!header&&count==0)return;
  next.Read(f,columns,header);
  if(++count>=5){
   if(IsTurn())turns.Add(new(d.Ms,c.Ms,width,height));
   if(!b.Header&&!c.Header&&!d.Header&&!next.Header)count=0;
  }
  (a,b,c,d,next)=(b,c,d,next,a);
 }
 bool IsTurn(){
  // The candidate is d. One more frame verifies that its time has settled.
  if((a.Header?1:0)+(b.Header?1:0)+(c.Header?1:0)+(d.Header?1:0)+(next.Header?1:0)<2||
     !d.Time.Strong(24)||!d.Text.Strong(22))return false;
  double previous=d.Time.Match(c.Time);
  if(previous>=.83){
   // Consecutive hits sometimes share the displayed time. The body
   // must change AND the previous second line must move to third.
   return turns.Count>0&&turns[^1].Ms==c.Ms&&d.Text.Match(c.Text)<.78&&
    c.Time.Match(c.Below)<.78&&d.Below.Match(c.Time)>.90&&d.Third.Match(c.Below)>.86&&
    d.Time.Match(next.Time)>.90&&d.Text.Match(next.Text)>.85;
  }
  double stable=d.Time.Match(next.Time);
  bool blank=!b.Time.Strong(15)&&!c.Time.Strong(15)&&a.Header&&b.Header;
  if(stable<.76||d.Text.Match(next.Text)<.58){
   // A first entry may last just one frame. Verify it independently
   // in the second line of the next picture.
   if(!next.Time.Strong(26)||d.Time.Match(next.Below)<=.92)return false;
   return blank&&!d.Below.Strong(18)||
    d.Below.Match(c.Time)>.88&&d.Below.Match(next.Third)>.88;
  }
  // The previous text returned after a flash.
  if(stable<.90&&c.Time.Match(next.Time)>.90)return false;
  // The very first row has nothing to shift. Do not mistake a title
  // fading back in (with several rows) for the first hit.
  if(!d.Below.Strong(18))return d.Time.Strong(27)&&d.Text.Strong(24)&&stable>.81&&
   previous<.82&&!b.Time.Strong(15)&&a.Header&&b.Header;
  // Two rows can arrive in one refresh. Only one frame can be
  // navigated. Never infer two individual damage or input events.
  if(d.Time.Match(d.Below)>=.88)
   return previous<.80&&d.Third.Match(c.Time)>.80&&stable>.86;
  if(d.Third.Match(c.Time)>.90&&previous<.72&&d.Below.Match(c.Below)<.72)return true;
  double moved=d.Below.Match(c.Time);
  if(moved>.83)return true;
  if(moved>.50&&previous<.68&&stable>.87&&d.Below.Match(next.Below)>.76)return true;
  // Sometimes the amount is drawn first and the timestamp follows.
  return d.Below.Match(b.Time)>.80&&d.Time.Match(b.Time)<.78&&
   (b.Time.Match(a.Time)>.72||d.Third.Match(c.Below)>.85);
 }
 internal Turn[] Finish()=>turns.ToArray();
}
