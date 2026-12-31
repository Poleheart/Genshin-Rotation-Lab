namespace Rotation;

// The central damage labels use a different typeface and animation from
// the four cumulative counters. Work in a height-normalized region with
// bounded scratch space, shared by all frames of ONE scan only.
internal sealed partial class BattleVideoNumbers {
 const int W=720,H=488;
 readonly byte[] rgb=new byte[W*H*3];
 readonly int[] xs=new int[W],ys=new int[H];
 int lastWidth,lastHeight;
 readonly record struct Mark(int Time,int Top,int Center,int Height,int Width,int Amount,int Error,int Margin,int Style=0);
 // Per-digit occupancy of six columns by eight rows. The narrow glyph
 // (one) is also checked by width. Only accept a separated runner-up.
 static readonly string[] Density=[
  "057761391085770068950059950069960077680194177860",
  "245788999997299996399995399994599993699992799730",
  "177782670078850078000394005830186000893223999996",
  "287882650087320077015781002495510079940187498971",
  "001950006850043950160950610950999999111951000920",
  "089996192220370001586871100188400079910197587861",
  "003620048100392000795882960088950069870087386781",
  "999999222276000591102940007900029600049400068100",
  "177683590077592086179981494695950069950068486782",
  "176681880077950069870078387696000392001840026300"
 ];
 static (int Digit,int Diff,int Margin) Match(Span<int> bins,int w,int h){
  int low=10000,other=10000,num=-1;
  for(int d=0;d<10;d++){
   int value=(w<h*.41)!=(d==1)?670:0;
   for(int i=0;i<48;i++){
    int delta=(Density[d][i]-'0')-bins[i];value+=delta*delta;
   }
   if(value<low){num=d;other=low;low=value;}
   else other=Math.Min(other,value);
  }
  return (num,low,other-low);
 }
 // A flat number can be from a teammate, an elemental reaction or a
 // separate opponent. The color is a clue, never the identity of the actor.
 static string Tint(int style)=>style switch{
  0=>"渐变冰色",1=>"冰色",2=>"雷色",3=>"白色",4=>"橙色",5=>"蓝色",6=>"绿色",7=>"黄色",8=>"翠绿色",_=>"彩色"};
 static byte Palette(int r,int g,int b){
  if(b>=238){
   if(g>=245&&r is >=136 and <=169)return 1;
   if(r is >=208 and <=238&&g is >=140 and <=169)return 2;
   if(r>=241&&g>=241&&b>=241)return 3;
   if(r<=90&&g is >=160 and <=220)return 5;
  }
  if(r>237&&b<127){
   if(g is >=121 and <=176)return 4;
   if(g is >=189 and <=229)return 7;
  }
  // Separate saturated green attacks from pale reaction labels. A color
  // alone never identifies an owner, even for a single enemy.
  if(r<=43&&g>=210&&b is >=43 and <=118)return 8;
  return (byte)(g>221&&r is >=84 and <=196&&(b<=97||b is >=177 and <=226)?6:0);
 }
 static bool Ink(byte[] a,int p,int style)=>style switch{
  1=>a[p] is >=135 and <=174&&a[p+1]>=241&&a[p+2]>=234,
  2=>a[p] is >=198 and <=243&&a[p+1] is >=132 and <=180&&a[p+2]>226,
  _=>Palette(a[p],a[p+1],a[p+2])==style
 };
 internal void Observe(BattleVideoReader.Frame frame){
  if(frame.Height<480||frame.Width/(double)frame.Height<1.44)return;
  if(frame.Width!=lastWidth||frame.Height!=lastHeight){
   lastWidth=frame.Width;lastHeight=frame.Height;
   for(int x=0;x<W;x++)xs[x]=frame.Width/2+(int)Math.Round((x-W/2)*frame.Height/720.0);
   for(int y=0;y<H;y++)ys[y]=(int)Math.Round((y+75)*frame.Height/720.0);
  }
  int p=0,limit=(int)(frame.Width*.8);
  for(int y=0;y<H;y++)for(int x=0;x<W;x++){
   // Keep to the left of the keyboard display even on a narrow capture.
   if(xs[x]>=limit&&ys[y]*100<frame.Height*29){rgb[p++]=0;rgb[p++]=0;rgb[p++]=0;continue;}
   var(r,g,b)=frame.Color(xs[x],ys[y]);
   rgb[p++]=(byte)r;rgb[p++]=(byte)g;rgb[p++]=(byte)b;
  }
  ReadLabels(rgb,frame.Ms);
 }
 internal void ReadLabels(byte[] a,int t){
  Gradient(a,t);
  Flat(a,t);
 }
}
