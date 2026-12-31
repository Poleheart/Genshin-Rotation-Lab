namespace Rotation;

// Independent check on the video's time scale. Match four digits, the
// separator and the stopwatch icon as a unit. Do not turn the scoreboard
// into an action signal, rescale the recording, or retain any image.
internal sealed class BattleVideoClock {
 const int Width=384,Height=36;
 readonly Arr rows=new();
 int first=-1,last=-1,current=-1;
 readonly record struct Glyph(int Left,int Top,int W,int H,int Ink);
 static int Read(ReadOnlySpan<byte> mask,int threshold){
  Span<Glyph> glyphs=stackalloc Glyph[6];
  int seen=0,left=-1,top=Height,end=0,ink=0;
  for(int x=0;x<Width;x++){
   int count=0,low=Height,high=0;
   for(int y=0;y<Height;y++)if(mask[y*Width+x]>=threshold){low=Math.Min(low,y);high=y;count++;}
   if(count>=2){
    if(left<0)left=x;
    top=Math.Min(low,top);end=Math.Max(high,end);ink+=count;continue;
   }
   if(left<0)continue;
   var g=new Glyph(left,top,x-left,end-top+1,ink);
   left=-1;top=Height;end=ink=0;
   if(g.W<4)continue;
   glyphs[seen++%6]=g;
   if(seen<6)continue;
   var watch=glyphs[seen%6];
   var colon=glyphs[(seen+3)%6];
   if(watch.W is <24 or >32||watch.H<29||watch.Ink is <130 or >380||
      colon.W is <4 or >9||colon.H is <16 or >23||colon.Top<8||colon.Ink>100||
      colon.Left-watch.Left is <90 or >114)continue;
   int value=0;
   for(int j=1;j<6;j++){
    if(j==3)continue;
    var digit=glyphs[(seen+j)%6];
    if(digit.W is <6 or >26||digit.H is <26 or >32||digit.Top>6){value=-1;break;}
    int n=BattleVideoMeter.Recognize(mask,digit.Left+digit.Top*Width,digit.W,threshold,Width,digit.H);
    if(n<0||j==4&&n>=6){value=-1;break;}
    value=value*(j==4?6:10)+n;
   }
   if(value>=0)return value;
  }
  return -1;
 }
 internal static int Seconds(BattleVideoReader.Frame frame){
  if(frame.Height<620||frame.Width/(double)frame.Height<1.44)return -1;
  double scale=frame.Height/1440d;
  Span<byte> mask=stackalloc byte[Width*Height];
  Span<byte> warning=stackalloc byte[Width*Height];
  int red=0;
  Span<int> xs=stackalloc int[Width];
  for(int x=0;x<Width;x++)xs[x]=(int)Math.Round(frame.Width*.5+(x-295+.5)*scale-.5);
  for(int y=0;y<Height;y++){
   int row=(int)Math.Round((y+93+.5)*scale-.5);
   for(int x=0;x<Width;x++){
    var (r,g,b)=frame.Color(xs[x],row);
    mask[y*Width+x]=(byte)Math.Min(r,Math.Min(g,b));
    warning[y*Width+x]=(byte)r;
    if(r>=190&&r-g>=42&&r-b>=38)red++;
   }
  }
  int hi=Read(mask,221),lo=Read(mask,198);
  // The last five seconds pulse red. Require the complete watch,
  // separator and four digits, with a value in the warning range.
  if(hi<0&&lo<0&&red>=280){
   hi=Read(warning,221);lo=Read(warning,198);
   if(hi>5||lo>5)return -1;
  }
  return hi>=0&&lo>=0&&hi!=lo?-1:hi>=0?hi:lo;
 }
 internal void Observe(BattleVideoReader.Frame f)=>Accept(f.Ms,Seconds(f));
 internal void Accept(int ms,int remaining){
  if(remaining<0)return;
  if(remaining!=current||ms-last>325){
   Flush();first=ms;current=remaining;
  }
  last=ms;
 }
 void Flush(){
  if(current>=0&&last-first>=50&&rows.Count<1600)
   rows.Add(new Obj{["firstMs"]=first,["lastMs"]=last,["remaining"]=current});
  current=-1;
 }
 internal Arr Finish(){
  Flush();
  return rows.Count>0?rows:null;
 }
}
