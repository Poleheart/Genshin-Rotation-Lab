namespace Rotation;
// Read the four right-aligned cumulative damage counters in the Chinese
// training-room overlay. 4 x 6 ink densities (0..9), no text or screenshots
// retained. Reject incomplete runs and ambiguous digits rather than treating
// a lighting change as a hit. Not required for normal HUD analysis.
internal static class BattleVideoMeter {
 static readonly string[] Density=[
  "355271289019801971272662","357828990699069906990684","445470190055064064008887",
  "546340270473003760285673","028003802180639334940060","466350005463002850295573",
  "042044008463801880194564","556710441171055106400710","445471363982724780194553",
  "545480198129245700620420"
 ];
 const int Width=223,Height=25;
 internal static int Recognize(ReadOnlySpan<byte> mask,int left,int width,int threshold,
  int stride=Width,int height=Height) {
  Span<int> points=stackalloc int[24],area=stackalloc int[24];
  points.Clear();area.Clear();
  for(int y=0;y<height;y++)for(int x=0;x<width;x++){
   int bin=y*6/height*4+x*4/width;
   area[bin]++;
   if(mask[y*stride+left+x]>=threshold)points[bin]++;
  }
  for(int k=0;k<24;k++)points[k]=(9*points[k]+area[k]/2)/Math.Max(area[k],1);
  int best=int.MaxValue,second=int.MaxValue,found=-1;
  for(int n=0;n<10;n++){
   if((n==1)!=(width<=11))continue;
   int sum=0;
   for(int k=0;k<24;k++){
    int delta=points[k]-(Density[n][k]-'0');
    sum+=delta*delta;
   }
   if(sum<best){found=n;second=best;best=sum;}
   else if(sum<second)second=sum;
  }
  return best<=92&&second-best>=19?found:-1;
 }
 static int Count(ReadOnlySpan<byte> mask,int threshold,int rightEdge=Width-1){
  int previous=Width,count=0,amount=0,factor=1;
  int right=-1;
  for(int x=rightEdge;x>=0;x--){
   int height=0;
   for(int y=0;y<Height;y++)if(mask[y*Width+x]>=threshold)height++;
   if(height>=2){
    if(right<0)right=x;
    continue;
   }
   if(right<0){
    if(previous-x>16)break;
    continue;
   }
   int width=right-x;
   int stop=right;right=-1;
   if(width<=3)continue;
   if(width>23||width<4||previous-stop>(count==0?15:10)||count>=9)return -1;
   int digit=Recognize(mask,x+1,width,threshold);
   if(digit<0)return -1;
   amount+=factor*digit;factor*=10;previous=x+1;count++;
  }
  if(right>=0||count==0||count>1&&amount<factor/10)return -1;
  return amount;
 }
 // Gate on the left-hand table, not floating numbers. The row name and
 // header stay white even though the cumulative figures move independently.
 static int White(BattleVideoReader.Frame f,int x0,int y0,int width,int height){
  double scale=f.Height/1440d;
  int white=0,all=0;
  for(int y=y0;y<y0+height;y+=2)for(int x=x0;x<x0+width;x+=2){
   var(r,g,b)=f.Color((int)Math.Round((x+.5)*scale-.5),(int)Math.Round((y+.5)*scale-.5));
   if(Math.Min(r,Math.Min(g,b))>=204)white++;
   all++;
  }
  return 100*white/all;
 }
 internal static bool LogHeading(BattleVideoReader.Frame f)=>
  f.Height>=620&&White(f,24,633,151,20) is >=19 and <=67;
 internal static bool Visible(BattleVideoReader.Frame f,int slot) {
  return slot is >=1 and <=4&&LogHeading(f)&&
   White(f,107,361+(int)Math.Round(38.4*(slot-1)),84,25) is >=15 and <=68;
 }
 // At small sizes the caption may be just twelve pixels high. Reconstruct
 // the ink on the reference grid and require agreement across contrast
 // levels. Stop before the percentage column's left parenthesis.
 static void Fill(BattleVideoReader.Frame f,int slot,Span<byte> mask){
  const int x0=193;
  double scale=f.Height/1440d;
  int y0=361+(int)Math.Round(38.4*(slot-1));
  static int Ink(BattleVideoReader.Frame f,int x,int y){var(r,g,b)=f.Color(x,y);return Math.Min(r,Math.Min(g,b));}
  for(int y=0;y<Height;y++){
   double v=(y0+y+.5)*scale-.5;
   int yi=(int)v; double dy=v-yi;
   for(int x=0;x<Width;x++){
    double u=(x0+x+.5)*scale-.5;
    int xi=(int)u;double dx=u-xi;
    double a=Ink(f,xi,yi)*(1-dx)+Ink(f,xi+1,yi)*dx;
    double b=Ink(f,xi,yi+1)*(1-dx)+Ink(f,xi+1,yi+1)*dx;
    mask[y*Width+x]=(byte)Math.Round(a*(1-dy)+b*dy);
   }
  }
 }
 static int Small(BattleVideoReader.Frame f,int slot,Span<byte> mask){
  Fill(f,slot,mask);
  int decision=-1,n=0,first=f.Height<=800?174:186;
  for(int i=first;i<=first+24;i+=6){
   int value=Count(mask,i,215);
   if(value<0)continue;
   if(decision>=0&&value!=decision)return -1;
   decision=value;n++;
  }
  return n>=2?decision:-1;
 }
 internal static int Damage(BattleVideoReader.Frame f,int slot){
  const int x0=193;
  if(f.Height<620||slot<1||slot>4)return -1;
  double scale=f.Height/1440d;
  int y0=361+(int)Math.Round(38.4*(slot-1));
  Span<byte> mask=stackalloc byte[Width*Height];
  for(int y=0;y<Height;y++){
   int v=(int)Math.Round((y0+y+.5)*scale-.5);
   for(int x=0;x<Width;x++){
    var(r,g,b)=f.Color((int)Math.Round((x0+x+.5)*scale-.5),v);
    mask[y*Width+x]=(byte)Math.Min(r,Math.Min(g,b));
   }
  }
  int value=Count(mask,222);
  if(value<0)value=Count(mask,238);
  if(f.Height>=1300)return value;
  int small=Small(f,slot,mask);
  return value>=0&&small>=0&&small!=value?-1:small>=0?small:value;
 }
}
