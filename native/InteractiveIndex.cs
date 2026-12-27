namespace Rotation;

// A recording appends turns and marker rows in bursts. Keep the original
// list order (also the z-order for clicks) even across a punch-in or two
// entries for the same frame. A new engine always owns new result lists.
sealed class TapeIndex {
 const int Block=48;
 readonly List<(int start,int end)> extent=new(),span=new();
 WeakReference<IList<J>> source=new(null);
 int version;
 public enum Kind { Gesture, Marker, Hit }
 public readonly record struct Entry(int Index,int Start,int End);
 public IEnumerable<Entry> Visible(IList<J> rows,Kind type,int lo,int hi,IReadOnlyDictionary<string,int> executed=null,int revision=0){
  if(!source.TryGetTarget(out var previous)||!ReferenceEquals(previous,rows)||revision!=version||rows.Count<span.Count){
   source.SetTarget(rows);version=revision;span.Clear();extent.Clear();
  }
  for(int i=span.Count;i<rows.Count;i++){
   J row=rows[i];
   int start=type switch{
    Kind.Marker=>row["frame"].I(),Kind.Hit=>row[0].I(),
    _=>row["bind"]==null&&row["at"].I()>0?row["at"].I():int.MinValue
   };
   // A bound turn can move once its action starts. Always evaluate that
   // row against the current receipts, even inside an otherwise old block.
   int end=type!=Kind.Gesture?start:start==int.MinValue?int.MaxValue:InputTape.End(row,start);
   span.Add((start,end));
   if(i%Block==0)extent.Add((start,end));
   else{
    var b=extent[^1];extent[^1]=(Math.Min(start,b.start),Math.Max(end,b.end));
   }
  }
  for(int n=0;n<extent.Count;n++){
   var b=extent[n];if(b.start>hi||b.end<lo)continue;
   int limit=Math.Min(span.Count,(n+1)*Block);
   for(int i=n*Block;i<limit;i++){
    var (start,end)=span[i];
    if(start==int.MinValue){
     start=InputTape.At(rows[i],executed);if(start<=0)continue;
     end=InputTape.End(rows[i],start);
    }
    if(start<=hi&&end>=lo)yield return new(i,start,end);
   }
  }
 }
}
