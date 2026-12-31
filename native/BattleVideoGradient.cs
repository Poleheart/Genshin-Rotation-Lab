namespace Rotation;

// Bright reaction labels fade, shrink and move while still legible.
// Find rows with a shared vertical color change across several strokes,
// then rectify their slant and test the digit widths and ink densities.
internal sealed partial class BattleVideoNumbers {
 internal record struct Line(int Y,int X0,int X1,int N,int Pixels,int Color);
 internal record struct Candidate(int Y,int Left,int Right,int H,int Score,int Runs,int Fit);
 readonly List<Line> marks=new(128);
 readonly List<Candidate> groups=new(16);
 readonly int[] offsets=new int[500];
 readonly List<Line> temp=new(40);
 void Gradient(byte[] frame,int t){
  marks.Clear();groups.Clear();
  for(int y=0;y<H;y++){
   offsets[y]=marks.Count;
   int index=y*W*3,x0=-1,sum=0;
   temp.Clear();
   for(int x=0;x<W;x++){
    int r=frame[index],g=frame[index+1],b=frame[index+2];index+=3;
    bool target=r>=141&&r<=220&&g>=233&&b>=239&&b-g is >=-8 and <=20;
    if(target){if(x0<0){x0=x;sum=0;}sum+=r;}
    else if(x0>=0){
     if(x-x0>=3&&x-x0<86)temp.Add(new(y,x0,x-1,1,x-x0,sum/(x-x0)));
     x0=-1;
    }
   }
   for(int i=0;i+2<temp.Count;i++){
    var a=temp[i];int right=a.X1,n=1,col=a.Color,pix=a.Pixels,j=i+1;
    for(;j<temp.Count;j++){
     var b=temp[j];
     if(b.X0-right>94)break;
     if(Math.Abs(b.Color-col/n)>10)continue;
     n++;col+=b.Color;right=b.X1;pix+=b.Pixels;
    }
    int w=right-a.X0;
    if(n<3||pix<15||w<53||pix<w*.19||pix>w*.86)continue;
    marks.Add(new(y,a.X0,right,n,pix,col/n));
    i+=n-1;
   }
  }
  offsets[H]=marks.Count;
  if(marks.Count>1800)return;
  int checkedLines=0;
  foreach(var line in marks){
   if(line.Color<171||line.Color>195)continue;
   if(++checkedLines>210)break;
   int w=line.X1-line.X0;
   int h0=Math.Max(26,w/6),h1=Math.Min(131,(int)(w*.48));
   int rowBest=0;
   Candidate best=default;
   for(int h=h0;h<=h1;h+=2){
    // Red varies from 218 at 30% to 151 at 98%.
    int top=line.Y-(int)(h*(.32+(218-line.Color)*.009));
    int fit=0,lo=100,hi=-1,x0=0,x1=0,maxRuns=0,score=0;
    if(top<-8||top+h>=H+1||top+h*32/100<0)continue;
    for(int pct=32;pct<=98;pct+=5){
     int y=top+h*pct/100;
     int color=pct switch{<40=>218-(pct-32)*16/10,<56=>206-(pct-40)*13/10,_=>185-(pct-56)*79/100};
     for(int i=offsets[y];i<offsets[y+1];i++){
      var c=marks[i];
      if(Math.Abs(c.Color-color)>10||Math.Abs(c.X0+c.X1-line.X0-line.X1)>w*.46||c.X1-c.X0<w*.62||c.X1-c.X0>w*1.6)continue;
      score+=Math.Min(8,c.N)*2-Math.Abs(c.Color-color)/2;fit++;lo=Math.Min(lo,pct);hi=pct;
      x0+=c.X0;x1+=c.X1;maxRuns=Math.Max(maxRuns,c.N);break;
     }
    }
    if(fit<8||lo>47||hi<82||score<rowBest)continue;
    rowBest=score;best=new(top,x0/fit,x1/fit,h,score,maxRuns,fit);
   }
   if(rowBest<63)continue;
   var curr=best;
   int old=groups.FindIndex(a=>Math.Abs(a.Y+a.H-curr.Y-curr.H)<curr.H*.5);
   if(old<0)groups.Add(best);else if(groups[old].Score<rowBest)groups[old]=best;
  }
  foreach(var b in groups.Take(12))if(Decode(frame,t,b) is {} m)Add(m);
 }
 static int Red(double t)=>(int)Math.Round(t<.13?243:t<.52?243-(t-.13)*137:190-(t-.52)*82);
 // In small slanted text the top and bottom of a zero may both fall
 // below the column threshold. Only reconsider two *poor* narrow ones
 // spanning one glyph. Never replace two legible ones by their value.
 internal static bool SplitZero(int height,int width,int gap,int leftError,int rightError)=>
  height<=46&&width>=height*.61&&width<=height*.89&&gap<=height*.18&&
  Math.Min(leftError,rightError)>485&&Math.Max(leftError,rightError)>780;
 readonly int[] frequencies=new int[270*H];
 static readonly int[] reference=Enumerable.Range(0,26).Select(i=>Red((i+.5)/26)).ToArray();
 Mark? Decode(byte[] a,int t,Candidate s) {
  int left=Math.Max(0,s.Left-(int)Math.Round(.18*s.H)),right=Math.Min(W-1,s.Right+(int)Math.Round(.22*s.H));
  int w=s.Right-s.Left;
  int lo=Math.Max(0,s.Y-s.H),hi=Math.Min(H,s.Y+s.H+(int)Math.Round(.23*s.H)+1);
  Array.Clear(frequencies,lo*270,(hi-lo)*270);
  for(int y=lo;y<hi;y++){
   int st=270*y;
   for(int p=(y*W+left)*3,end=(y*W+right)*3;p<=end;p+=3){
    if(a[p]>=132&&a[p+1]>=227&&a[p+2]>=233&&a[p+2]-a[p+1] is >=-7 and <27)frequencies[st+a[p]]++;
   }
   for(int i=125;i<270;i++)frequencies[st+i]+=frequencies[st+i-1];
  }
  int h=0,top=0;double best=0;
  for(int size=(int)(s.H*.61);size<=s.H*1.48;size+=s.H<38?1:2){
   for(int bot=s.Y+s.H-(int)Math.Round(.19*s.H);bot<=s.Y+s.H*1.19;bot++){
    if(bot-size<lo||bot>hi)continue;
    double score=0;
    for(int n=0;n<26;n++){
     int row=bot-size+(2*n+1)*size/52,z=270*row+reference[n];
     score+=Math.Min(w*.66,frequencies[z+7]-frequencies[z-8]+.32*(frequencies[z+16]-frequencies[z-17]));
    }
    score*=Math.Pow(size,.33);
    if(score>best){best=score;top=bot-size;h=size;}
   }
  }
  if(h<15||h>140)return null;
  // Horizontal projection in a slant-corrected coordinate system
  Span<int> skew=stackalloc int[144],red=stackalloc int[144];
  for(int y=0;y<h;y++){skew[y]=(int)Math.Round((.5*h-y)*.21);red[y]=Red((y+.5)/h);}
  int from=Math.Max(0,left-(int)Math.Round(.13*h)),to=Math.Min(W-1,right+(int)Math.Round(.1*h));
  int begin=-1,total=0,minM=999,err=0,nDigits=0,lastLeft=0,lastEnd=0;
  Span<(int Digit,int Diff,int Margin)> digits=stackalloc (int,int,int)[8];
  for(int x=from;x<=to+1;x++){
   int n=0;
   if(x<=to)for(int y=0;y<h;y++){
    int u=x+skew[y];if(u<0||u>=W)continue;
    int p=3*((top+y)*W+u);
    if(a[p+1]>=222&&a[p+2]>=228&&Math.Abs(a[p+2]-a[p+1])<=33&&Math.Abs(a[p]-red[y])<21)n++;
   }
   if(n>=Math.Max(.13*h,2)){
    if(begin<0)begin=x;
    continue;
   }
   if(begin<0)continue;
   int l=begin,width=x-l;begin=-1;
   if(width<h*.13)continue;
   if(width<h*.17||width>h*.94)return null;
   var read=ReadSlanted(a,top,h,l,width,skew,red);
   if(nDigits>0&&read.Digit==1&&digits[nDigits-1].Digit==1&&
     SplitZero(h,x-lastLeft,l-lastEnd,digits[nDigits-1].Diff,read.Diff)){
    var joined=ReadSlanted(a,top,h,lastLeft,x-lastLeft,skew,red);
    if(joined is {Digit:0,Diff:<=435,Margin:>=110}){
     digits[nDigits-1]=joined;lastEnd=x;continue;
    }
   }
   if(nDigits>=digits.Length)return null;
   digits[nDigits++]=read;lastLeft=l;lastEnd=x;
  }
  foreach(var (digit,diff,margin) in digits[..nDigits]){
   total=10*total+digit;minM=Math.Min(minM,margin);err=Math.Max(err,diff);
  }
  if(nDigits<3||total<=0)return null;
  return new Mark(t,top,(left+right)/2,h,w,total,err,minM);
 }
 static (int Digit,int Diff,int Margin) ReadSlanted(byte[] a,int top,int h,int left,int w,Span<int> skew,Span<int> red){
  Span<int> bins=stackalloc int[48];
  for(int i=0;i<8;i++)for(int j=0;j<6;j++){
   int count=0;
   for(int dy=0;dy<4;dy++){
    int y=h*(i*8+dy*2+1)/64;
    for(int dx=0;dx<4;dx++){
     int x=left+(w*(j*8+dx*2+1)+24)/48+skew[y];if(x<0||x>=W)continue;
     int p=3*((top+y)*W+x);
     if(a[p+1]>=222&&a[p+2]>=228&&Math.Abs(a[p+2]-a[p+1])<=33&&Math.Abs(a[p]-red[y])<21)count++;
    }
   }
   bins[i*6+j]=(count*9+8)/16;
  }
  return Match(bins,w,h);
 }
}
