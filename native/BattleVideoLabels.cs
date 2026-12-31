namespace Rotation;

// Count one moving number once, not once per decoded frame. A floating
// label has no reliable owner. Only combination patterns can propose a
// removable action, and these are never accepted as measured hit times.
internal sealed partial class BattleVideoNumbers {
 internal sealed record Label(int Ms,int Value,int Style,int Size,int Frames);
 sealed class Track(Mark m) {
  internal readonly Mark First=m;
  internal int End=m.Time,Count=1,MinHeight=m.Height,LastHeight=m.Height,Best=m.Error;
  internal bool Good=m.Error<295&&m.Margin>73;
  internal void Add(Mark item){
   if(item.Time==End)return;
   Good|=item.Error<295&&item.Margin>73;
   Count++;End=item.Time;LastHeight=item.Height;
   MinHeight=Math.Min(item.Height,MinHeight);Best=Math.Min(Best,item.Error);
  }
 }
 readonly List<Track> tracks=new();
 readonly Dictionary<(int,int),Track> recent=new();
 void Add(Mark a){
  if(a.Error>485&&!(a.Style==0&&a.Error<655&&a.Margin>=210)||a.Margin<20||a.Amount<(a.Style==8?100:1000)||tracks.Count>=8192)return;
  var k=(a.Amount,a.Style);
  if(recent.TryGetValue(k,out var last)&&a.Time-last.First.Time<934&&a.Time-last.End<545&&
     !(a.Height>last.LastHeight*1.45&&a.Height>39&&a.Time-last.End>=46))last.Add(a);
  else{
   var track=new Track(a);tracks.Add(track);recent[k]=track;
  }
 }
 internal List<Label> Labels(){
  var accepted=tracks.Where(x=>x.Count>=2&&(x.Good||x.First.Style==0&&x.Best<=485&&x.First.Margin>190&&x.Count>=2&&x.First.Height>=25)
   &&x.End-x.First.Time>=14&&
   x.First.Height>=(x.First.Style switch{0=>25,1 or 2=>19,_=>25})&&
   (x.MinHeight<x.First.Height*.93||x.First.Height>=48&&x.First.Style<=2||x.First.Style==0&&x.Count>=4)).ToList();
  var output=new List<Label>();
  for(int i=0;i<accepted.Count;i++){
   var track=accepted[i];var a=track.First;
   int ms=a.Time;
   // Truncation near a flash can first reveal just part of the number.
   // Choose the whole reading while keeping the earliest supporting frame.
   bool partial=false;
   int j=i;while(j>0&&a.Time-accepted[j-1].First.Time<230)j--;
   for(;j<accepted.Count&&accepted[j].First.Time-a.Time<230;j++){
    var b=accepted[j].First;
    if(a.Style!=b.Style||Math.Abs(a.Center-b.Center)>Math.Max(a.Width,b.Width))continue;
    if(b.Amount>a.Amount&&b.Amount.ToString().Contains(a.Amount.ToString())){partial=true;break;}
    if(b.Time<ms&&a.Amount>b.Amount&&a.Amount.ToString().Contains(b.Amount.ToString()))ms=b.Time;
   }
   if(!partial)output.Add(new(ms,a.Amount,a.Style,a.Height,track.Count));
  }
  return output.OrderBy(m=>m.Ms).ToList();
 }
 internal bool RecastNumbers(int start,int second,int end){
  var a=Labels().Where(x=>x.Style==1&&x.Ms>=start+180&&x.Ms<end).ToArray();
  bool After(Label x,int ms,int value)=>ms<end&&ms-second is >=135 and <=590&&ms-x.Ms is >=243 and <=790&&x.Value!=value;
  // A large shrinking number can fragment on downsampling. Accept a
  // persistent second track only as corroboration of the HUD transition.
  return a.Any(x=>x.Ms<second+40&&x.Ms>=second-395&&(a.Any(y=>After(x,y.Ms,y.Value))||
   x.Frames>=3&&x.Size>=48&&tracks.Any(t=>t.First.Style==1&&t.Count>=5&&t.First.Height>=48&&
   t.MinHeight<t.First.Height*.85&&t.First.Margin>=200&&t.Best<=345&&After(x,t.First.Time,t.First.Amount))));
 }
 // A short-lived or small track may disappear after a 60 -> 30 Hz capture.
 // These tracks are never returned as readings. The attack recognizer must
 // check a second, independent feature before using one in a combo.
 internal List<Label> Support(List<Label> stable){
  var nearby=stable.GroupBy(m=>(m.Style,m.Value)).ToDictionary(g=>g.Key,g=>g.ToArray());
  var extra=new List<Label>();
  foreach(var t in tracks){
   var a=t.First;
   if(a.Style>1||a.Height<20||a.Width<a.Height*1.6||a.Margin<62)continue;
   if(t.Count==1&&!(a.Style==0&&a.Margin>=200&&t.Best<=610||a.Style==1&&t.Best<125&&a.Margin>195))continue;
   if(t.Count>=2&&!(t.Best<=375||a.Margin>=200&&t.Best<=610&&a.Style==0))continue;
   if(nearby.TryGetValue((a.Style,a.Amount),out var existing)&&existing.Any(m=>Math.Abs(m.Ms-a.Time)<360))continue;
   extra.Add(new(a.Time,a.Amount,a.Style,a.Height,t.Count));
  }
  return extra;
 }
}
