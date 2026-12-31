using Frame=Rotation.BattleVideoReader.Frame;

namespace Rotation;

// The three Chinese settings in the upper left are independent of the damage
// counters. Only trust a complete block, with the expected words and units.
// These readings belong to the temporary lineup, never to an inventory.
internal sealed partial class BattleVideoRoster {
 const string DummyLetters="木桩等级全抗防御%自定义词条已开启";
 internal readonly record struct Conditions(int Level,int Resistance,int Defense);
 internal sealed record TargetReadout(Conditions Values,int Samples,int FirstMs,bool Custom);
 readonly List<(int Ms,Conditions Values,bool Custom)> targets=[];
 internal TargetReadout Dummy=>DecideTarget(targets);
 internal static TargetReadout DecideTarget(IEnumerable<(int Ms,Conditions Values,bool Custom)> source){
  var groups=source.GroupBy(x=>x.Values).ToArray();
  if(groups.Length!=1)return null;
  var readings=groups[0];
  var times=readings.Select(x=>x.Ms).Distinct().Order().ToArray();
  if(times.Length<4||times[^1]-times[0]<500)return null;
  bool custom=readings.Where(r=>r.Custom).Select(r=>r.Ms).Distinct().Count()>=3;
  return new(readings.Key,times.Length,times[0],custom);
 }
 static int TextInk(Frame f,int x,int y,bool gold=false){
  double scale=f.Height/1440d;
  var(r,g,b)=f.Color((int)((x+.5)*scale),(int)((y+.5)*scale));
  if(gold)return r>155&&g>125&&r-b>82&&g-b>58?Math.Min(r,g+40):0;
  int lo=Math.Min(r,Math.Min(g,b));
  return Math.Max(r,Math.Max(g,b))-lo>66?0:lo;
 }
 double WordScore(Frame f,string text,int x,int y,bool gold=false){
  const int side=28;
  Span<byte> ink=stackalloc byte[side*side];
  double score=0;
  foreach(char c in text){
   if(!glyphs.TryGetValue(c,out var basis))return -1;
   for(int dy=0;dy<side;dy++)for(int dx=0;dx<side;dx++)
    ink[dy*side+dx]=(byte)Math.Clamp((TextInk(f,x+dx,y+dy,gold)-129)*2,0,255);
   if(Describe(ink,side) is not {} sample)return -1;
   score+=Dot(basis,sample);x+=side;
  }
  return score/text.Length;
 }
 const int Begin=246,W=121,H=30;
 int? Field(Frame f,int row,string label){
  int y0=8+(int)Math.Round(row*34.4);
  if(WordScore(f,label,119,y0+1)<.54)return null;
  Span<byte> mask=stackalloc byte[W*H];
  for(int y=0;y<H;y++)for(int x=0;x<W;x++)mask[y*W+x]=(byte)TextInk(f,Begin+x,y0+y);
  int? answer=null;
  foreach(int threshold in new[]{185,165,202}){
   if(Number(mask,threshold,row,out int unit) is not int value)continue;
   // At 720p the final 级 occupies just 13 columns. Keep stronger gates
   // on the complete four-character labels and the two percent signs.
   double minimum=row==0?(f.Height<900?.24:.42):.50;
   if(WordScore(f,row==0?"级":"%",Begin+unit-2,y0+1)<minimum)continue;
   if(answer!=null&&answer!=value)return null;
   answer=value;
  }
  return answer;
 }
 // Resolve complete, separated runs from left to right. A separator or
 // clipped sign must not turn a fractional or negative value into a new one.
 static int? Number(ReadOnlySpan<byte> mask,int threshold,int row,out int unit){
  unit=-1;
  int value=0,digits=0,left=-1,prev=0,top=H,bottom=-1;
  bool negative=false;
  for(int x=0;x<W;x++){
   int pixels=0,first=H,last=-1;
   for(int y=0;y<H;y++)if(mask[y*W+x]>=threshold){
    pixels++;first=Math.Min(first,y);last=y;
   }
   if(pixels>=2){
    if(left<0)left=x;
    top=Math.Min(top,first);bottom=Math.Max(bottom,last);
    continue;
   }
   if(left<0)continue;
   int width=x-left,h=bottom-top+1;
   if(left-prev>11)return null;
   if(width>=21&&width<=29&&h>=18&&digits>0){
    unit=left;return negative?-value:value;
   }
   if(digits==0&&!negative&&row==1&&width is >=5 and <=15&&h<=6&&top>=9&&bottom<=22)negative=true;
   else{
    if(width<5||width>20||h<18||h>27||top>8||bottom<22||digits>=3||digits>0&&value==0)return null;
    int d=BattleVideoMeter.Recognize(mask[(top*W)..],left,width,threshold,W,h);
    if(d<0&&width<=10){
     // A thin 1 loses its angled top on resampling. Require a long stem.
     for(int i=left;i<x;i++){
      int n=0;for(int y=top;y<=bottom;y++)if(mask[y*W+i]>=threshold)n++;
      if(n>=h-2){d=1;break;}
     }
    }
    if(d<0)return null;
    value=value*10+d;digits++;
   }
   prev=x;left=-1;top=H;bottom=-1;
  }
  return null;
 }
 void ObserveDummy(Frame f){
  if(Field(f,0,"木桩等级") is not int level||level is <1 or >200||
     Field(f,1,"木桩全抗") is not int resistance||resistance is <-200 or >500||
     Field(f,2,"木桩防御") is not int defense||defense>500)return;
  bool custom=WordScore(f,"自定义词条",410,26,true)>.4&&WordScore(f,"已开启",438,61,true)>.4;
  targets.Add((f.Ms,new(level,resistance,defense),custom));
 }
}
