namespace Rotation;

// All visible rows must agree twice. Never combine the foreground pulses
// with this table to generate more actions. In particular, damage dealt by
// off-field characters stays in the comparison only.
internal sealed class BattleVideoTotals {
 readonly Arr rows=new();
 int first,last;
 int[] current;
 internal void Observe(BattleVideoReader.Frame f,int size,int slot,int foreground){
  if(slot<1||slot>size||foreground<0||size!=4)return;
  Span<int> totals=stackalloc int[4];
  for(int i=0;i<size;i++){
   int n=i+1==slot?foreground:BattleVideoMeter.Visible(f,i+1)?BattleVideoMeter.Damage(f,i+1):-1;
   if(n<0)return;
   totals[i]=n;
  }
  Accept(f.Ms,totals);
 }
 internal void Accept(int ms,ReadOnlySpan<int> values){
  if(current==null||ms-last>190||!values.SequenceEqual(current)){
   Flush();first=ms;current=values.ToArray();
  }
  last=ms;
 }
 void Flush(){
  if(current!=null&&last-first>=50&&rows.Count<1600)
   rows.Add(new Obj{["firstMs"]=first,["lastMs"]=last,["values"]=new Arr(current.Select(n=>(J)n).ToArray())});
  current=null;
 }
 internal Arr Finish(){
  Flush();
  return rows.Count>=2?rows:null;
 }
}
