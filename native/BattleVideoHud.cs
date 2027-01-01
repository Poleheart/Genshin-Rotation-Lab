namespace Rotation;

// Desktop HUD observations. Regions are measured from the right edge using
// screen height; the streamer's keyboard overlay and damage text are excluded.
// All inferred skills are candidates. A frame with no team HUD is not a swap.
internal static class BattleVideoHud {
 internal readonly record struct Icon(int Center,int White,int Saturated){
  internal bool Digit=>White is >=3 and <=10&&Center>=9&&Center*2>=White*3;
  internal bool Lit=>White>=12&&Center>=12;
 }
 internal readonly record struct Sample(int Ms,int Slot,bool Hud,Icon E,Icon Q);
 internal sealed record Scan(Arr Events,int Count,int Visible,int FirstMs,int LastMs,int Inputs,int Omitted=0,Arr Clock=null,
  int ContentWidth=0,int ContentHeight=0,Arr Totals=null,string KeyboardLayout="",BattleVideoLog.Turn[] Log=null);
 internal static Sample Observe(BattleVideoReader.Frame f,int teamSize){
  int h=f.Height,w=f.Width;
  if(w/(double)h<1.44||h<360)return new(f.Ms,0,false,default,default);
  int X(double fraction)=>w-(int)Math.Round((1-fraction)*16*h/9);
  int Y(double fraction)=>(int)Math.Round(fraction*h);
  int stride=Math.Max(1,h/690);
  int White(double u,double v){
   int white=0,n=0;
   int cx=X(u),cy=Y(v),dx=Y(.010),dy=Y(.008);
   for(int y=cy-dy;y<=cy+dy;y+=stride)
    for(int x=cx-dx;x<=cx+dx;x+=stride){
     var (r,g,b)=f.Color(x,y);n++;
     if(r>=234&&g>=234&&b>=234)white++;
    }
   return 100*white/n;
  }
  // Both E and Q key caps must be visible; combat flashes can light up
  // arbitrary areas but rarely persist over two separate key legends.
  int skill=White(.8854,.961),burst=White(.949,.961);
  if(skill<49||burst<43||skill>96&&burst>96)return new(f.Ms,0,false,default,default);
  // Start at slot two. The state of slot one follows by elimination, even
  // when chat or a key display hides the top 28 percent of the frame.
  int Party(double second){
   int active=1;
   for(int i=2;i<=teamSize;i++){
    if(White(.975,second+(i-2)*.0845)>=52)continue;
    if(active!=1)return 0;
    active=i;
   }
   return active;
  }
  // A resource strip below the party can move the entire stack up by
  // 20 px at 1440p. Require a coherent stack; never mix two layouts.
  int slot=teamSize<1?0:Party(.340);
  if(slot==0&&teamSize>=3)slot=Party(.3264);
  Icon ReadIcon(double u,double v,double radius){
   int size=Y(radius),cx=X(u),cy=Y(v);
   int n=0,c=0,white=0,center=0,saturated=0;
   for(int y=-size;y<=size;y+=stride)
    for(int x=-size;x<=size;x+=stride){
     if(x*x+y*y>size*size*.7744)continue;
     var (r,g,b)=f.Color(cx+x,cy+y);n++;
     int lo=Math.Min(r,Math.Min(g,b)),hi=Math.Max(r,Math.Max(g,b));
     bool bright=lo>=194&&hi-lo<50;
     if(bright)white++;
     if(hi>=190&&hi-lo>66)saturated++;
     if(Math.Abs(x)<size*.62&&Math.Abs(y)<size*.3){c++;if(bright)center++;}
    }
   return new(100*center/c,100*white/n,100*saturated/n);
  }
  return new(f.Ms,slot,true,ReadIcon(.8854,.9194,.0335),ReadIcon(.949,.9074,.0555));
 }
 internal static Scan Read(string path,int start,int end,int teamSize,CancellationToken token,Action<int> progress,bool keys=false,string[] ids=null){
  if(teamSize<1||teamSize>4)throw new InvalidDataException("请先核对录像中的队伍位置。");
  var trace=new BattleVideoTrace(teamSize,start,keys,ids);int update=start;
  BattleVideoReader.Read(path,start,end,keys?12:16,f=>{
   trace.Read(f);
   if(f.Ms>=update){progress?.Invoke(f.Ms);update=f.Ms+400;}
  },token);
  token.ThrowIfCancellationRequested();
  return trace.Finish(ids);
 }
 internal static Arr Detect(IReadOnlyList<Sample> frames){
  var events=new List<Obj>();int actor=0,lastE=-10000,lastQ=-10000,lastSeen=-1;
  int entered=-1;
  void Add(int ms,string key,string kind,string level,string note){
   if(key=="burst"){if(ms-lastQ<1300)return;lastQ=ms;}
   if(key=="skill"&&kind!="ready"){if(ms-lastE<410)return;lastE=ms;}
   events.Add(new Obj{["ms"]=ms,["slot"]=actor,["key"]=key,["kind"]=kind,["confidence"]=level,["source"]="hud",["note"]=note});
  }
  int n=frames.Count;
  for(int i=0;i<n;i++){
   var f=frames[i];
   if(!f.Hud||f.Slot<1)continue;
   bool IsSame(int j)=>j>=0&&j<n&&frames[j].Slot==f.Slot&&frames[j].Hud&&Math.Abs(frames[j].Ms-f.Ms)<1800;
   bool Before(int distance)=>IsSame(i-distance);
   bool After(int distance)=>IsSame(i+distance);
   if(actor!=f.Slot){
    if(!After(1)||!After(2))continue;
    actor=f.Slot;lastE=lastQ=-10000;entered=i;
    Add(f.Ms,"swap","active","medium",lastSeen<0?"片段开始时的前台":"队伍栏前台标志连续出现");
   }
   if(lastSeen>=0&&f.Ms-lastSeen>700){
    var prior=frames[i-1].Ms;
    var before=i-1;
    while(before>=0&&frames[before].Ms>lastSeen)before--;
    bool same=before>=0&&frames[before].Slot==f.Slot;
    bool glow=false;
    for(int k=Math.Max(0,before-4);k<=before;k++)
     glow|=frames[k].Slot==f.Slot&&frames[k].Q.Saturated>=45&&frames[k].Q.Lit;
    if(same&&glow&&f.Ms-lastSeen<4500&&(f.Q.Digit||After(1)&&frames[i+1].Q.Digit||After(2)&&frames[i+2].Q.Digit))
     Add(frames[before+1].Ms,"burst","cast","medium","爆发图标高亮，特写后出现冷却。请校对出手时刻");
    else if(before>=0&&prior>lastSeen)
    {
     Add(frames[before+1].Ms,"unknown","gap","low","战斗界面遮挡，至 "+f.Ms+" ms");
     events[^1]["untilMs"]=f.Ms;
    }
   }
   lastSeen=f.Ms;
   if(!After(1))continue;
   var next=frames[i+1];
   if(Before(1)){
    var prev=frames[i-1];
    if(prev.E.Lit&&f.E.White<=2&&next.E.White<=2){
     bool cd=false;
     for(int k=2;k<=12&&After(k);k++)
      if(frames[i+k].E.Digit&&After(k+1)&&frames[i+k+1].E.Digit){cd=true;break;}
     if(cd)Add(f.Ms,"skill","cooldown","medium","战技图标变暗后连续出现倒计时");
     else if(prev.E.Saturated>40&&Before(2)&&frames[i-2].E.Lit&&After(2)&&frames[i+2].E.White<=3)
      Add(f.Ms,"skill","cast","medium","强化战技图标消失，请核对施放与状态结束");
    }
    if(f.E.Lit&&f.E.Saturated>45&&prev.E.White<=2&&Before(2)&&frames[i-2].E.White<=2&&next.E.Lit)
     Add(f.Ms,"skill","ready","medium","战技图标重新亮起，不能据此推定按键");
    if(i-entered is >=3 and <=16&&prev.E.Lit&&f.E.Lit&&f.E.White>=prev.E.White+8&&next.E.Lit&&
      After(2)&&frames[i+2].E.White>=prev.E.White+7)
     Add(f.Ms,"skill","cast","low","换人后技能图案发生变化，可能为姿态切换");
    if(f.Q.Digit&&next.Q.Digit&&After(2)&&frames[i+2].Q.Digit){
     bool flash=false;
     int existing=0,charged=0;
     for(int j=1;j<=12&&Before(j);j++){
      var seen=frames[i-j].Q;
      if(j<=5&&seen.Lit&&seen.Saturated>=25)flash=true;
      if(seen.White>=27&&seen.Saturated>=25)charged++;
      if(seen.Digit)existing++;
     }
     // Bright flashes over an already running countdown must not look like a new burst.
     if(flash&&(existing<2||charged>=4))Add(f.Ms,"burst","cooldown","medium","能量图标亮起后出现持续倒计时");
    }
   }
  }
  if(events.Count>512)throw new InvalidDataException("录像中的候选超过 512 条，请缩短战斗区间。");
  return new Arr(events.OrderBy(e=>e["ms"].GetValue<int>()).Cast<J>().ToArray());
 }
}
