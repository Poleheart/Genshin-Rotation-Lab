namespace Rotation;

// Find intact connected strokes first. Project nearby pixels onto the
// baseline again to include narrow ones that touch a bright attack effect.
internal sealed partial class BattleVideoNumbers {
 readonly int[] queue=new int[W*H];
 readonly byte[] pixels=new byte[W*H];
 readonly int[] id=new int[W*H];
 internal record struct Letter(int Top,int Left,int Height,int Width,int C,int Digit,int Diff,int Margin);
 readonly List<Letter> found=new List<Letter>(128);
 readonly List<Mark> labels=new(64);
 void Flat(byte[] a,int t) {
  found.Clear();labels.Clear();
  for(int i=0,p=0;i<W*H;i++,p+=3){
   int r=a[p],g=a[p+1],b=a[p+2];
   pixels[i]=Palette(r,g,b);
  }
  int unique=0;
  Array.Clear(id);
  for(int i=0;i<W*H;i++){
   byte c=pixels[i];if(c==0)continue;
   int top=i/W,l=W,right=0,bottom=top,pos=0,tail=0;
   int group=++unique;
   pixels[i]=0;queue[tail++]=i;
   void Visit(int j){if(pixels[j]!=c)return;pixels[j]=0;queue[tail++]=j;}
   while(pos<tail){
    int j=queue[pos++],y=j/W,x=j%W;id[j]=group;
    l=Math.Min(l,x);right=Math.Max(right,x);bottom=Math.Max(bottom,y);
    if(x>0)Visit(j-1);
    if(x+1<W)Visit(j+1);
    if(y>0){Visit(j-W);if(x>0)Visit(j-W-1);if(x+1<W)Visit(j-W+1);}
    if(y+1<H){Visit(j+W);if(x>0)Visit(j+W-1);if(x+1<W)Visit(j+W+1);}
   }
   int h=bottom-top+1;
   if(top==0||l<1||right>=W-1||bottom>=H-1||h<14||h>126||right-l<h*.10||right-l>h*1.14||tail<h*h*.072||tail>h*h*.67)continue;
   // fit skew from shape
   Letter best=default;
   int quality=9999;
   for(int slope=0;slope<3;slope++){
    double tilt=slope switch{0=>.21,1=>0,_=>.29};
    int x0=W,x1=0;
    for(int k=0;k<tail;k++){
     int j=queue[k],y=j/W,x=j%W;
     int u=x-(int)Math.Round((top+h*.5-y)*tilt);
     x0=Math.Min(x0,u);x1=Math.Max(x1,u);
    }
    int w=x1-x0+1;
    if(w>h*.97||w<h*.125)continue;
    var (digit,diff,margin)=ReadFlat(top,h,x0,w,tilt,group);
    if(diff>=quality)continue;
    quality=diff;
    best=new(top,x0,h,w,c,digit,diff,margin);
   }
   if(quality<570)found.Add(best);
   if(found.Count>192)return;
  }
  found.Sort((a,b)=>a.Diff.CompareTo(b.Diff));
  int budget=0;
  foreach(var d in found){
   if(d.Diff>405||budget>=36)break;
   if(labels.Any(m=>m.Style==d.C&&Math.Abs(d.Top-m.Top)<d.Height*.15&&Math.Abs(d.Left+d.Width*.5-m.Center)<m.Width*.6))continue;
   budget++;
   Project(a,d,t,0);
  }
  foreach(var m in labels)Add(m);
 }
 void Project(byte[] a,Letter u,int t,double tilt){
  int h=u.Height,top=u.Top,baseX=u.Left,n=0,x0=-1,right=0,v=0,error=0,margin=9000,begin=-1;
  int brush=u.C;
  bool masked(int p)=>Ink(a,p,brush);
  int beginX=Math.Max(0,baseX-h*6),endX=Math.Min(W-1,baseX+h*7);
  for(int x=beginX;x<=endX+1;x++){
   int ink=0;
   if(x<=endX)for(int i=0,p=(top*W+x)*3;i<h;i++,p+=W*3)if(masked(p))ink++;
   if(ink>=Math.Max(2,h*.138)){
    if(begin<0)begin=x;
    continue;
   }
   if(begin<0)continue;
   int w=x-begin,l=begin;begin=-1;
   if(w<h*.105)continue;
   if(n>0&&l-right>h*.37){
    if(right>=baseX+h*.1)break;
    n=0;v=error=0;margin=9000;
   }
   if(w>h*.985||w<.128*h||n>=8){
    if(right>=baseX+h*.1)break;
    n=0;v=error=0;margin=9000;continue;
   }
   var (num,diff,gap)=ReadFlat(top,h,l,w,tilt,0,a,brush);
   if(n==0)x0=l;
   n++;v=v*10+num;error=Math.Max(diff,error);margin=Math.Min(margin,gap);
   right=l+w;
  }
  if(n>=3&&right>baseX+h*.1&&x0<=baseX+h*.29&&error<490&&v>=100&&margin>10)
   labels.Add(new(t,top,(x0+right)/2,h,right-x0,v,error,margin,u.C));
 }
 (int Digit,int Diff,int Margin) ReadFlat(int top,int h,int left,int w,double tilt,int group,byte[] a=null,int brush=0){
  Span<int> bins=stackalloc int[48];
  for(int i=0;i<8;i++)for(int j=0;j<6;j++){
   int count=0;
   for(int dy=0;dy<4;dy++){
    int y=h*(i*8+dy*2+1)/64;
    for(int dx=0;dx<4;dx++){
     int x=left+(w*(j*8+dx*2+1)+24)/48+(int)Math.Round((h*.5-y)*tilt);if(x<0||x>=W)continue;
     int i0=(top+y)*W+x,p=3*i0;
     if(group>0?id[i0]==group:Ink(a,p,brush))count++;
    }
   }
   bins[i*6+j]=(count*9+8)/16;
  }
  return Match(bins,w,h);
 }
}
