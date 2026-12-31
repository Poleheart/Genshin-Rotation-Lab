namespace Rotation;
internal static class BattleVideoMotion {
 // A stamina dash is a brief appearance of a gold, bowed bar to the right
 // of the actor. The arc moves with the camera; a yellow box is not enough.
 internal static int Arc(BattleVideoReader.Frame f) {
  if(f.Height<360||f.Width/(double)f.Height<1.44)return 0;
  double s=f.Height/1440.0;
  int x0=f.Width/2-(int)Math.Round(16*s),y0=(int)Math.Round(660*s);
  int w=(int)Math.Round(288*s),h=(int)Math.Round(200*s);
  int count=0,firstX=f.Width,lastX=0;
  int stride=Math.Max(1,f.Height/680);
  for(int y=y0;y<y0+h;y+=stride)for(int x=x0;x<x0+w;x+=stride){
   var (r,g,b)=f.Color(x,y);
   if(r>185&&r-g is >=22 and <=103&&g-b>62&&b<133){
    count++;firstX=Math.Min(firstX,x);lastX=Math.Max(lastX,x);
   }
  }
  if(count*stride*stride<180*s*s)return 0;
  int best=0,span=0;
  static bool Gold(int r,int g,int b)=>r>184&&r-g is >=20 and <=100&&g-b>=68&&b<127;
  // The camera can bring the arc all the way to the centre. Keep the
  // search on the same three-pixel grid and prune empty columns.
  int left=(int)Math.Floor((firstX-f.Width/2)/s)-8;
  int right=(int)Math.Ceiling((lastX-f.Width/2)/s)+16;
  for(int dy=-40;dy<=52;dy+=4)for(int dx=-192;dx<=64;dx+=3) {
   if(192+dx<left||192+dx>right)continue;
   int score=0,n=0,first=100,last=-100;
   for(int i=-40;i<=40;i+=4){
    int x=f.Width/2+(int)Math.Round(s*(192+dx-i*i*.0057));
    int y=(int)Math.Round(s*(749+dy+i));
    var(r,g,b)=f.Color(x,y);
    if(!Gold(r,g,b))continue;
    var (r1,g1,b1)=f.Color(x-(int)Math.Round(7*s),y);
    var (r2,g2,b2)=f.Color(x+(int)Math.Round(7*s),y);
    if(Gold(r1,g1,b1)||Gold(r2,g2,b2))continue;
    score++;first=Math.Min(first,i);last=i;
    if(i<=-16)n|=1;if(i>=16)n|=2;
   }
   if(n==3&&score>best){best=score;span=last-first;}
   if(best>=20)return span;
  }
  return best>=10?span:0;
 }
 // The full arc detector intentionally ignores a partly spent bar.
 // A short curved segment is supporting evidence only. Never infer a
 // stand-alone dash from this measurement.
 internal static int Remaining(BattleVideoReader.Frame f){
  if(f.Height<540)return 0;
  double s=f.Height/1440d;
  int hop=Math.Max(1,(int)Math.Round(2*s));
  int x0=f.Width/2-(int)Math.Round(14*s),x1=f.Width/2+(int)Math.Round(255*s);
  // During a camera turn the whole curve can travel by more than its
  // length. Measure a continuous vertical span, not the screen height of
  // one endpoint. Ignore spans touching the search boundary.
  int top=(int)Math.Round(584*s),bottom=(int)Math.Round(988*s);
  int best=0,run=0,lastX=-1,lastY=0;
  for(int y=top;y<=bottom;y+=hop){
   if(y-lastY>hop*3){run=0;lastX=-1;}
   int n=0;
   for(int x=x0;x<=x1;x+=hop){
    var(r,g,b)=f.Color(x,y);
    if(r>=218&&g is >=137 and <=222&&b<73&&r-g>27){n++;continue;}
    if(n*hop>=3*s&&n*hop<=13*s&&(lastX<0||Math.Abs(x-lastX)<=5*s+(y-lastY))){
     lastY=y;lastX=x;run++;
     if(y-run*hop>top&&y+hop<bottom)best=Math.Max(best,run);
     break;
    }
    n=0;
   }
  }
  int span=(int)Math.Round(best*hop/s);
  return span<=132?span:0;
 }
 // A second sprint can consume an already visible arc. A single short
 // sample can also be a moving camera, an occlusion or a gold particle.
 // Require a gradual drop across six consecutive, well-observed windows.
 internal static bool? Spent(List<BattleVideoTrace.Point> frames,int start){
  const int period=210;
  if(start<0||start>=frames.Count||frames[start].Slot<=0)return null;
  var first=frames[start];
  Span<int> span=stackalloc int[6];
  var lengths=new List<int>(16);
  int i=start,last=first.Ms,falls=0;
  for(int k=0;k<span.Length;k++){
   lengths.Clear();
   int begin=i,until=first.Ms+(k+1)*period;
   while(i<frames.Count&&frames[i].Ms<until){
    var p=frames[i++];
    if(p.Slot!=first.Slot||p.Ms-last>90||p.Ms<last)return null;
    last=p.Ms;
    if(p.Gauge.Remaining is >=14 and <=132)lengths.Add(p.Gauge.Remaining);
   }
   if(lengths.Count<3||lengths.Count*2<=i-begin||until-last>90)return null;
   lengths.Sort();
   span[k]=lengths[lengths.Count*65/100];
   if(k==0)continue;
   int delta=span[k-1]-span[k];
   // The arc may first be partially hidden, then come fully into view.
   if(k==1&&delta<0)continue;
   if(delta is <-4 or >14)return false;
   if(delta>=2)falls++;
  }
  int early=Math.Max(span[0],span[1]);
  return falls>=2&&early-span[^1]>=8&&early-span[^2]>=6;
 }
 internal static int Pink(BattleVideoReader.Frame f) {
  double s=f.Height/1440.0;
  int count=0;
  for(int i=0;i<32;i++){
   var a=i*Math.PI/16;
   for(int radius=42;radius<=48;radius+=2){
    var(r,g,b)=f.Color(f.Width+(int)Math.Round((-294+Math.Sin(a)*radius)*s),(int)Math.Round((1324+Math.Cos(a)*radius)*s));
    if(r>140&&r-g>20&&b-g>12&&r>b-10){count++;break;}
   }
  }
  return count;
 }
 // Yellow stamina is delayed, sometimes interrupted by a burst cut-in.
 // Only emit a tentative move for a fresh sustained arc or a second drop.
 // Never backdate into a switch, another cut, or the preceding clip.
 internal static void Dashes(List<Obj> list,List<BattleVideoTrace.Point> points,bool buttons,Func<int,string> id){
  if(buttons||points.Count<6)return;
  int last=-10000;
  void Add(int index,bool dip,bool unsure=false){
   var p=points[index];
   int ms=p.Ms-(dip?360:420);
   if(ms<last+660||ms<points[0].Ms)return;
   int j=index;
   while(j>0&&points[j].Ms>ms)j--;
   if(p.Ms-points[j].Ms<260||points[j].Slot!=p.Slot)return;
   for(int k=j;k<=index;k++)if(points[k].Slot!=p.Slot)return;
   if(!dip&&(j<1||points[j].Arc>0))return;
   bool lance=id(p.Slot)=="anastasya"&&list.Any(e=>e["cue"]?.ToString()=="stance"&&
    ms-e["ms"].GetValue<int>() is >=0 and <15500&&e["slot"].GetValue<int>()==p.Slot);
   list.Add(new Obj{["ms"]=ms,["observedMs"]=p.Ms,["windowMs"]=170,["key"]="dash",["slot"]=p.Slot,
    ["kind"]="estimate",["confidence"]=lance&&!unsure?"medium":"low",["source"]="hud",["cue"]="stamina",
    ["note"]=(dip?"体力弧再次缩短":"体力弧持续出现")+"，时刻为估计。请排除重击、持续奔跑或其他体力消耗。"});
   last=ms;
  }
  int first=-1,end=-1;
  for(int i=0;i<points.Count;i++){
   var p=points[i];
   if(p.Slot==0||p.Arc<=0)continue;
   if(first<0||p.Ms-points[end].Ms>150||p.Slot!=points[end].Slot){
    first=i;
    // When the arc is already present at HUD reappearance the player
    // need not have spent stamina in this segment at all.
    int good=0,partial=0;
    for(int j=i;j<points.Count&&points[j].Ms-p.Ms<=185;j++){
     if(points[j].Slot!=p.Slot)break;
     if(points[j].Arc>=42&&points[j].Arc<=80){good++;if(points[j].Arc<80)partial++;}
    }
    bool cut=false;
    for(int j=i+1;j<points.Count&&points[j].Ms-p.Ms<=310;j++)
     if(points[j].Slot==0){cut=true;break;}
    if(good>=3&&partial>=1&&p.Ms-points[0].Ms>650&&(end<0||p.Ms-points[end].Ms>550))
     Add(i,false,!cut&&partial*3<=good);
   }else if(p.Ms-points[first].Ms>=720&&p.Ms-last>1010&&p.Arc<=68){
    int early=0,baseline=0,late=0,smaller=0,narrow=0,shorter=0;
    for(int j=i;j>=first&&p.Ms-points[j].Ms<=520;j--){
     if(points[j].Arc<=0||p.Ms-points[j].Ms<210)continue;
     early++;if(points[j].Arc>=74)baseline++;if(points[j].Arc>=68)narrow++;
    }
    for(int j=i;j<points.Count&&points[j].Ms-p.Ms<340;j++){
     if(points[j].Slot!=p.Slot)break;
     if(points[j].Arc<=0)continue;
     late++;if(points[j].Arc<=68)smaller++;if(points[j].Arc<=64)shorter++;
    }
    if(early>=4&&late>=5&&((baseline*3>=early*2&&smaller*4>=late*3)||
       (p.Arc<=64&&narrow*5>=early*4&&shorter*4>=late*3)))Add(i,true);
   }
   end=i;
  }
 }
}
